// src/StatsHubLoader.Infrastructure/Http/RateLimiterProvider.cs
using System.Collections.Concurrent;
using System.Threading.RateLimiting;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Manages a pool of rate limiters for HTTP requests, keyed by an external key.
/// Limiters are created dynamically using provided options.
/// </summary>
public sealed class RateLimiterProvider : IRateLimiterProvider
{
    private readonly ConcurrentDictionary<string, TokenBucketRateLimiter> _limiterPool = [];

    /// <summary>
    /// Gets or creates a rate limiter for the specified key with provided options.
    /// </summary>
    /// <param name="key">The key for the rate limiter (e.g., "Wildberries:sellerId:orders").</param>
    /// <param name="options">The rate limiter options.</param>
    /// <returns>A token bucket rate limiter for the request.</returns>
    public TokenBucketRateLimiter GetOrCreateLimiter(string key, LimiterOptions options)
    {
        return _limiterPool.GetOrAdd(key, _ => CreateLimiter(options));
    }

    private static TokenBucketRateLimiter CreateLimiter(LimiterOptions options)
    {
        return new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = options.TokenLimit,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 1000,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(options.PeriodInMilliseconds),
            TokensPerPeriod = options.TokensPerPeriod,
            AutoReplenishment = true
        });
    }
}