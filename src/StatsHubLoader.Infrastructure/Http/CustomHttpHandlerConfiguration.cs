using Microsoft.Extensions.Configuration;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Configuration settings for the CustomHttpHandler.
/// </summary>
public sealed class CustomHttpHandlerConfiguration(IConfiguration configuration)
{
    public int DefaultCacheTtlSeconds { get; } = configuration.GetValue("HttpClient:DefaultCacheTtlSeconds", 600);
    public int[] DefaultSuccessStatusCodes { get; } = configuration.GetSection("HttpClient:DefaultSuccessStatusCodes").Get<int[]>() ?? [200];
    public int MaxRetryAttemptsForRequest { get; } = configuration.GetValue("HttpClient:MaxRetryAttemptsForRequest", 5);
    public int MaxRetryAttemptsForLimiter { get; } = configuration.GetValue("HttpClient:MaxRetryAttemptsForLimiter", 10);
    public double RetryDelaySeconds { get; } = configuration.GetValue("HttpClient:RetryDelaySeconds", 2.0);
    public bool UseExponentialBackoff { get; } = configuration.GetValue("HttpClient:UseExponentialBackoff", true);
}