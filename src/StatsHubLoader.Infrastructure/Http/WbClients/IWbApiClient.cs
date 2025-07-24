using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClients;

/// <summary>
/// HTTP client for interacting with the Wildberries API.
/// </summary>
public interface IWbApiClient
{
    /// <summary>
    /// Retrieves cards for a specified seller from the Wildberries API.
    /// </summary>
    /// <param name="authToken">The authorization token of the seller.</param>
    /// <param name="limiterProvider">The rate limiter provider of the seller</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP response message.</returns>
    Task<List<CardDto>> FetchCardsAsync(string authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken);
}