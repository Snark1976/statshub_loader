using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application.Collectors.Wildberries;

public abstract class WbCollectorBase(ILogger<WbCollectorBase> logger) : IStatsCollector
{
    public async Task CollectAsync(SellerTask sellerTask, IRateLimiterProvider limiterProvider , CancellationToken cancellationToken)
    {
        logger.LogInformation("Collecting started");
        WbAuthTokenInfo authToken = WbAuthTokenInfo.GetInfo(sellerTask);
        await CollectDataAsync(authToken, limiterProvider, cancellationToken);
        await ProcessDataAsync(authToken, cancellationToken);
        await SaveToDatabaseAsync(authToken ,cancellationToken);
        logger.LogInformation("Collecting finished");
    }

    protected virtual async Task CollectDataAsync(
        WbAuthTokenInfo authToken, 
        IRateLimiterProvider limiterProvider, 
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Заглушка: загрузка данных");
        await Task.CompletedTask;
    }

    protected virtual async Task ProcessDataAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        logger.LogInformation("Заглушка: обработка данных");
        await Task.CompletedTask;
    }

    protected virtual async Task SaveToDatabaseAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        logger.LogInformation("Заглушка: сохранение в DataBase");
        await Task.CompletedTask;
    }
}