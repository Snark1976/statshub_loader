// src/StatsHubLoader.Infrastructure/Http/RateLimiterProvider.cs

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Threading.RateLimiting;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
///     Manages a pool of rate limiters for HTTP requests, keyed by an external key.
///     Limiters are created dynamically using provided options.
/// </summary>
public sealed class RateLimiterProvider : IRateLimiterProvider
{
    private readonly LimiterOptions _defaultOptions = new(1, 1, 1000); // 1 запрос в секунду

    private readonly FrozenDictionary<string, LimiterOptions> _limiterOptionsMap = new Dictionary<string, LimiterOptions>
    {
        { "content", new LimiterOptions(5, 1, 650) },
        { "statistics_stocks", new LimiterOptions(1, 1, 61 * 1000) },
        { "feedbacks", new LimiterOptions(6, 1, 400) },
        { "analytics", new LimiterOptions(5, 1, 1100) },
        { "reports", new LimiterOptions(1, 1, 61 * 1000) },
        { "promotion_company", new LimiterOptions(5, 1, 250) },
        { "promotion_count", new LimiterOptions(5, 1, 250) },
        { "promotion_adverts", new LimiterOptions(5, 1, 250) },
        { "promotion_config", new LimiterOptions(1, 1, 61 * 1000) },
        { "promotion_fullstats", new LimiterOptions(5, 1, 61 * 1000) },
        { "acceptance_report_create", new LimiterOptions(1, 1, 61 * 1000) },
        { "acceptance_report_check", new LimiterOptions(1, 1, 10 * 1000) },
        { "acceptance_report_download", new LimiterOptions(1, 1, 70 * 1000) }
    }.ToFrozenDictionary();

    private readonly ConcurrentDictionary<string, TokenBucketRateLimiter> _limiterPool = [];

    /// <summary>
    ///     Gets or creates a rate limiter for the specified key with provided options.
    /// </summary>
    /// <param name="key">The key for the rate limiter.</param>
    /// <returns>A token bucket rate limiter for the request.</returns>
    public TokenBucketRateLimiter GetOrCreateLimiter(string key)
    {
        return _limiterPool.GetOrAdd(key, _ => CreateLimiter(key));
    }

    private TokenBucketRateLimiter CreateLimiter(string key)
    {
        LimiterOptions options = _limiterOptionsMap.GetValueOrDefault(key, _defaultOptions);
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