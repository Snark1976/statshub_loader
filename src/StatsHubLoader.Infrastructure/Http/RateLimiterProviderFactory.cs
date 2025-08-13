using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
///     Factory implementation for creating <see cref="RateLimiterProvider" /> instances.
/// </summary>
public sealed class RateLimiterProviderFactory : IRateLimiterProviderFactory
{
    /// <inheritdoc />
    public IRateLimiterProvider CreateProvider()
    {
        return new RateLimiterProvider();
    }
}