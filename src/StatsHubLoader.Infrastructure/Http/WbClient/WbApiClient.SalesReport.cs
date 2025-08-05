using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using System.Web;

namespace StatsHubLoader.Infrastructure.Http.WbClient
{
    public partial class WbApiClient
    {
        private const string SalesReportUri = "https://statistics-api.wildberries.ru/api/v1/supplier/sales";

        public async Task<List<SalesReportDTO>> FetchSalesReportAsync(
            DateTime from,
            WbAuthTokenInfo authToken,
            IRateLimiterProvider limiterProvider,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
            ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

            TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("reports");

            HttpRequestMessage request = MakeSalesReportRequest(
                authToken: authToken,
                rateLimiter: rateLimiter,
                dateFrom: from);


            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);


            string rawResponse = await response.Content.ReadAsStringAsync(cancellationToken);

            List<SalesReportDTO> reportData = await response.Content.ReadFromJsonAsync<List<SalesReportDTO>>(cancellationToken)
                ?? throw new InvalidOperationException("Failed to deserialize sales report response");

            return reportData;
        }
        private static HttpRequestMessage MakeSalesReportRequest(
           WbAuthTokenInfo authToken,
           TokenBucketRateLimiter rateLimiter,
           DateTime dateFrom,
           bool? flag = null)
        {

            UriBuilder uriBuilder = new(SalesReportUri);
            var query = HttpUtility.ParseQueryString(string.Empty);

            query["dateFrom"] = dateFrom.ToString("yyyy-MM-ddTHH:mm:ssZ");

            if (flag.HasValue)
            {
                query["flag"] = flag.Value.ToString();
            }

            uriBuilder.Query = query.ToString();

            HttpRequestMessage request = new(HttpMethod.Get, uriBuilder.Uri);
            request.Headers.Add("Authorization", authToken.Token);
            request.AddOptions(rateLimiter);

            return request;
        }
    }
}
