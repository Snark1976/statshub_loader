using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using System;
using System.Collections;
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
        public async Task<List<SalesReportDTO>> FetchSalesReportAsync(
            DateTime from,
            WbAuthTokenInfo authToken,
            IRateLimiterProvider limiterProvider,
            CancellationToken cancellationToken)
        {
            TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("reports");
            string dateFrom = from.ToString("yyyy-MM-dd");
            List<SalesReportDTO> sales = [];

            while(true)
            {
                HttpRequestMessage request = new(
                HttpMethod.Get, $"https://statistics-api.wildberries.ru/api/v1/supplier/sales?dateFrom={dateFrom}");
                request.Headers.Add("Authorization", authToken.Token);
                request.AddOptions(rateLimiter);

                HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
                List<SalesReportDTO> pageWithSales = await response.Content.ReadFromJsonAsync<List<SalesReportDTO>>(cancellationToken)
                    ?? throw new InvalidOperationException("Failed to deserialize response into SalesReportDTO list");

                if (pageWithSales.Count == 0)
                    return sales;

                sales.AddRange(pageWithSales);
                dateFrom = pageWithSales.Last().LastChangeDate.ToString("yyyy-MM-ddTHH:mm:ss");
            }

        }
    }
}
