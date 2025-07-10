using StatsHubLoader.Domain.Entities;

namespace StatsHubLoader.Domain.Interfaces;

public interface IStatsCollector
{
    Task CollectAsync(SellerTask sellerTask, CancellationToken cancellationToken = default);
    protected Task CollectDataAsync(CancellationToken cancellationToken = default);
    protected Task ProcessDataAsync(CancellationToken cancellationToken = default);
    protected Task SaveToDatabaseAsync(CancellationToken cancellationToken = default);
}