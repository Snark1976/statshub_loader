using System.Threading.RateLimiting;

namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
/// Interface for accessing rate limiters.
/// </summary>
public interface IRateLimiterProvider
{
    TokenBucketRateLimiter GetOrCreateLimiter(string key, LimiterOptions options);
}

/// <summary>
/// Configuration for rate limiter options.
/// </summary>
public record LimiterOptions(int TokenLimit, int TokensPerPeriod, int PeriodInMilliseconds);