using System.Threading.RateLimiting;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Extension methods for managing HTTP request options for caching, status codes, and rate limiting.
/// </summary>
public static class HttpRequestOptionsExtensions
{
    private const string CacheKeyOption = "CacheKey";
    private const string CacheTtlOption = "CacheTtlSeconds";
    private const string SuccessStatusCodesKey = "SuccessStatusCodes";
    private const string RateLimiterOption = "RateLimiter";

    /// <summary>
    /// Adds options to the HTTP request message for caching, status codes, and rate limiting.
    /// </summary>
    /// <param name="request">The HTTP request message.</param>
    /// <param name="rateLimiter">The rate limiter for the request (required).</param>
    /// <param name="cacheKey">The cache key for the request, if any.</param>
    /// <param name="cacheTtlSeconds">The cache TTL in seconds, if any.</param>
    /// <param name="successStatusCodes">The success status codes for the request, if any.</param>
    /// <returns>The HTTP request message with added options.</returns>
    public static HttpRequestMessage AddOptions(
        this HttpRequestMessage request,
        TokenBucketRateLimiter rateLimiter,
        string? cacheKey = null,
        int? cacheTtlSeconds = null,
        int[]? successStatusCodes = null)
    {
        ArgumentNullException.ThrowIfNull(rateLimiter, nameof(rateLimiter));

        request.Options.Set(new HttpRequestOptionsKey<TokenBucketRateLimiter>(RateLimiterOption), rateLimiter);
        if (cacheKey != null)
        {
            request.Options.Set(new HttpRequestOptionsKey<string>(CacheKeyOption), cacheKey);
        }
        if (cacheTtlSeconds.HasValue)
        {
            request.Options.Set(new HttpRequestOptionsKey<int>(CacheTtlOption), cacheTtlSeconds.Value);
        }
        if (successStatusCodes != null)
        {
            request.Options.Set(new HttpRequestOptionsKey<int[]>(SuccessStatusCodesKey), successStatusCodes);
        }
        return request;
    }

    public static string? GetCacheKey(this HttpRequestMessage request)
    {
        return request.Options.TryGetValue(new HttpRequestOptionsKey<string>(CacheKeyOption), out string? cacheKey)
            ? cacheKey
            : null;
    }

    public static int GetCacheTtl(this HttpRequestMessage request, CustomHttpHandlerConfiguration configuration)
    {
        return request.Options.TryGetValue(new HttpRequestOptionsKey<int>(CacheTtlOption), out int ttlSeconds)
            ? ttlSeconds
            : configuration.DefaultCacheTtlSeconds;
    }

    public static int[] GetSuccessStatusCodes(this HttpRequestMessage request, CustomHttpHandlerConfiguration configuration)
    {
        return request.Options.TryGetValue(new HttpRequestOptionsKey<int[]>(SuccessStatusCodesKey), out int[]? statusCodes)
            ? statusCodes
            : configuration.DefaultSuccessStatusCodes;
    }

    public static TokenBucketRateLimiter GetRateLimiter(this HttpRequestMessage request)
    {
        if (!request.Options.TryGetValue(new HttpRequestOptionsKey<TokenBucketRateLimiter>(RateLimiterOption), out TokenBucketRateLimiter? rateLimiter))
        {
            throw new InvalidOperationException("Rate limiter must be set for the request.");
        }
        return rateLimiter;
    }
    
    
    public static string GetRequestKey(this HttpRequestMessage request)
    {
        return $"{request.Method}:{request.RequestUri?.AbsolutePath ?? "null"}";
    }
}