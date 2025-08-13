using System.Threading.RateLimiting;

namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
///     Interface for accessing rate limiters.
/// </summary>
public interface IRateLimiterProvider
{
    TokenBucketRateLimiter GetOrCreateLimiter(string key);
}