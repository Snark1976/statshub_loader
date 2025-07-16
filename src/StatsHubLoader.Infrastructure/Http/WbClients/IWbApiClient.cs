namespace StatsHubLoader.Infrastructure.Http.WbClients;

/// <summary>
/// HTTP client for interacting with the Wildberries API.
/// </summary>
public interface IWbApiClient
{
    /// <summary>
    /// Retrieves orders for a specified seller from the Wildberries API.
    /// </summary>
    /// <param name="sellerId">The ID of the seller.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP response message.</returns>
    Task<HttpResponseMessage> GetOrdersAsync(string sellerId, CancellationToken cancellationToken);
}