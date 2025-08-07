using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using System.Net.Http.Json;
using System.Threading.RateLimiting;

namespace StatsHubLoader.Infrastructure.Http.WbClient
{
    public partial class WbApiClient
    {
        public async Task<List<OrderDto>> FetchOrdersAsync(
            DateTime from,
            WbAuthTokenInfo authToken,
            IRateLimiterProvider limiterProvider,
            CancellationToken cancellationToken)
        {
            TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("reports");
            string dateFrom = from.ToString("yyyy-MM-ddTHH:mm:ss");
            List<OrderDto> orders = [];
            while (true)
            {
                HttpRequestMessage request = new(
                HttpMethod.Get, $"https://statistics-api.wildberries.ru/api/v1/supplier/orders?dateFrom={dateFrom}");
                request.Headers.Add("Authorization", authToken.Token);
                request.AddOptions(rateLimiter);
                HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
                List<OrderDto> pageWithOrders = await response.Content.ReadFromJsonAsync<List<OrderDto>>(cancellationToken)
                    ?? throw new InvalidOperationException("Failed to deserialize response into OrderDto list");

                if (pageWithOrders.Count == 0)
                    return orders;
                orders.AddRange(pageWithOrders);

                dateFrom = pageWithOrders.Last().LastChangeDate.ToString("yyyy-MM-ddTHH:mm:ss");
            }
        }
    }
}
