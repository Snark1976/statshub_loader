using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application.Collectors.Wildberries;

public class WbOrdersCollector(IRepository<WbOrder> repository, HttpClient httpClient, ILogger<WbOrdersCollector> logger)
    : IStatsCollector
{
    private SellerTask _sellerTask = null!;
    public async Task CollectAsync(SellerTask sellerTask, IRateLimiterProvider limiterProvider , CancellationToken cancellationToken)
    {
        _sellerTask = sellerTask;
        await CollectDataAsync(cancellationToken);
        await ProcessDataAsync(cancellationToken);
        await SaveToDatabaseAsync(cancellationToken);
    }

    public async Task CollectDataAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Collecting orders from Wildberries...");
        // Заглушка: использовать ApiKey из MarketplaceTask
        await Task.CompletedTask;
    }

    public async Task ProcessDataAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Processing orders...");
        // Заглушка: обработка данных
        await Task.CompletedTask;
    }

    public async Task SaveToDatabaseAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Saving orders to DataBase...");
        // Заглушка: сохранение в DataBase
        await Task.CompletedTask;
    }
}