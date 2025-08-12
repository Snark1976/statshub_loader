using System.Net.Http.Json;
using System.Threading.RateLimiting;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

public partial class WbApiClient
{
    public async Task<List<BalanceInStockDto>> FetchBalancesInStocksAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("statistics_stocks");
        string dateFrom = "2019-06-20";
        List<BalanceInStockDto> stocks = [];
        while (true)
        {
            HttpRequestMessage request = new(
                HttpMethod.Get, $"https://statistics-api.wildberries.ru/api/v1/supplier/stocks?dateFrom={dateFrom}");
            request.Headers.Add("Authorization", authToken.Token);
            request.AddOptions(rateLimiter);

            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            List<BalanceInStockDto> pageWithStocks = await response.Content.ReadFromJsonAsync<List<BalanceInStockDto>>(cancellationToken)
                                                     ?? throw new InvalidOperationException(
                                                         "Failed to deserialize response into BalanceInStockDto list");

            if (pageWithStocks.Count == 0)
                return stocks;

            stocks.AddRange(pageWithStocks);
            dateFrom = pageWithStocks.Last().LastChangeDate;
        }
    }
}