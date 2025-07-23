using StatsHubLoader.Domain.Entities;

namespace StatsHubLoader.Domain.Interfaces;

public interface IStatsCollector
{
    Task CollectAsync(SellerTask sellerTask, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken = default);
}