using StatsHubLoader.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Entities;

namespace StatsHubLoader.Application.Subtasks.Wildberries;

public class WbOrdersCollector(IRepository<WbOrder> repository, HttpClient httpClient, ILogger<WbOrdersCollector> logger)
    : IStatsCollector
{
    private SellerTask _sellerTask = null!;
    public async Task CollectAsync(SellerTask sellerTask, CancellationToken cancellationToken)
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
        logger.LogInformation("Saving orders to ClickHouse...");
        // Заглушка: сохранение в ClickHouse
        await Task.CompletedTask;
    }
}