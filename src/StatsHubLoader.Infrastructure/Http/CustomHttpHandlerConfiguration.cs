using Microsoft.Extensions.Configuration;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
///     Configuration settings for the CustomHttpHandler.
/// </summary>
public sealed class CustomHttpHandlerConfiguration(IConfiguration configuration)
{
    /// <summary>
    ///     Gets the default cache time-to-live in seconds.
    /// </summary>
    public int DefaultCacheTtlSeconds { get; } = configuration.GetValue("HttpClient:DefaultCacheTtlSeconds", 600);

    /// <summary>
    ///     Gets the array of HTTP status codes considered successful.
    /// </summary>
    public int[] DefaultSuccessStatusCodes { get; } = configuration.GetSection("HttpClient:DefaultSuccessStatusCodes").Get<int[]>() ?? [200];

    /// <summary>
    ///     Gets the maximum number of retry attempts for a single request.
    /// </summary>
    public int MaxRetryAttemptsForRequest { get; } = configuration.GetValue("HttpClient:MaxRetryAttemptsForRequest", 5);

    /// <summary>
    ///     Gets the maximum number of retry attempts for rate limiter.
    /// </summary>
    public int MaxRetryAttemptsForLimiter { get; } = configuration.GetValue("HttpClient:MaxRetryAttemptsForLimiter", 10);

    /// <summary>
    ///     Gets the retry delay in seconds.
    /// </summary>
    public double RetryDelaySeconds { get; } = configuration.GetValue("HttpClient:RetryDelaySeconds", 2.0);

    /// <summary>
    ///     Gets a value indicating whether to use exponential backoff for retries.
    /// </summary>
    public bool UseExponentialBackoff { get; } = configuration.GetValue("HttpClient:UseExponentialBackoff", true);
}