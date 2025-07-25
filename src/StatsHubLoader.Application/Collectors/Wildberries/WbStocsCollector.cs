using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClients;

namespace StatsHubLoader.Application.Collectors.Wildberries;

public class WbStocksCollector(IWbApiClient wbApiClient,  ILogger<WbStocksCollector> logger)
    : WbCollectorBase(logger)
{
    private List<CardDto> _cards = null!;
    private List<BalanceInStockDto> _stocks = null!;
    
    protected override async Task CollectDataAsync(
        WbAuthTokenInfo authToken, 
        IRateLimiterProvider limiterProvider , 
        CancellationToken cancellationToken)
    {
        Task<List<CardDto>> cardsTask = wbApiClient.FetchCardsAsync(
            authToken: authToken,
            limiterProvider:  limiterProvider,
            cancellationToken: cancellationToken
            );
        Task<List<BalanceInStockDto>> stocksTask = wbApiClient.FetchBalancesInStocksAsync(
            authToken: authToken,
            limiterProvider:  limiterProvider,
            cancellationToken: cancellationToken
            );
        await Task.WhenAll(cardsTask, stocksTask);
        _cards = cardsTask.Result;
        _stocks = stocksTask.Result;
    }
    
    protected override async Task ProcessDataAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Collected {Count} cards.", _cards.Count);
        logger.LogInformation("Collected {Count} stocks.", _stocks.Count);
        await Task.CompletedTask;
    }
}