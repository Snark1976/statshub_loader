namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
///     Factory for creating new <see cref="IRateLimiterProvider" /> instances.
/// </summary>
public interface IRateLimiterProviderFactory
{
    /// <summary>
    ///     Creates a new instance of <see cref="IRateLimiterProvider" />.
    /// </summary>
    IRateLimiterProvider CreateProvider();
}