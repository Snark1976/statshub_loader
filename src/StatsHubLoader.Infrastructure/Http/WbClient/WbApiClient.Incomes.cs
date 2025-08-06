using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Json;
using System.Text;
using System.Threading.RateLimiting;
using System.Threading.Tasks;

namespace StatsHubLoader.Infrastructure.Http.WbClient
{
    public partial class WbApiClient
    {
        public async Task<List<IncomeDTO>> FetchSupplyReportAsync(
            DateTime from,
            WbAuthTokenInfo authToken,
            IRateLimiterProvider limiterProvider,
            CancellationToken cancellationToken)
        {
            TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("reports");
            string dateFrom = from.ToString("yyyy-MM-ddTHH:mm:ss");
            List<IncomeDTO> orders = [];
            while (true)
            {
                HttpRequestMessage request = new(
                HttpMethod.Get, $"https://statistics-api.wildberries.ru/api/v1/supplier/incomes?dateFrom={dateFrom}");
                request.Headers.Add("Authorization", authToken.Token);
                request.AddOptions(rateLimiter);
                HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
                List<IncomeDTO> pageWithOrders = await response.Content.ReadFromJsonAsync<List<IncomeDTO>>(cancellationToken)
                    ?? throw new InvalidOperationException("Failed to deserialize response into IncomeDTO list");

                if (pageWithOrders.Count == 0)
                    return orders;
                orders.AddRange(pageWithOrders);

                dateFrom = pageWithOrders.Last().LastChangeDate.ToString("yyyy-MM-ddTHH:mm:ss");
            }
        }
    }
}
