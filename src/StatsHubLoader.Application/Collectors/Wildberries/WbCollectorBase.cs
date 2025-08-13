using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application.Collectors.Wildberries;

/// <summary>
///     Abstract base class for Wildberries data collectors, providing a common structure for data collection, processing, and storage.
/// </summary>
/// <param name="logger">The logger instance for logging collector operations.</param>
public abstract class WbCollectorBase(ILogger<WbCollectorBase> logger) : IStatsCollector
{
    /// <summary>
    ///     Initiates the data collection process for a given seller task, including data fetching, processing, and storage.
    /// </summary>
    /// <param name="sellerTask">The task containing marketplace and seller information.</param>
    /// <param name="limiterProvider">The rate limiter provider to control API request frequency.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task CollectAsync(SellerTask sellerTask, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        logger.LogInformation("Collecting started");
        WbAuthTokenInfo authToken = WbAuthTokenInfo.GetInfo(sellerTask);
        await CollectDataAsync(authToken, limiterProvider, cancellationToken);
        await ProcessDataAsync(authToken, cancellationToken);
        await SaveToDatabaseAsync(authToken, cancellationToken);
        logger.LogInformation("Collecting finished");
    }

    /// <summary>
    ///     Fetches data from the Wildberries API for the specified seller.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="limiterProvider">The rate limiter provider to control API request frequency.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected virtual async Task CollectDataAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Placeholder: fetching data");
        await Task.CompletedTask;
    }

    /// <summary>
    ///     Processes the fetched data into a format suitable for storage.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected virtual async Task ProcessDataAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        logger.LogInformation("Placeholder: processing data");
        await Task.CompletedTask;
    }

    /// <summary>
    ///     Saves the processed data to the database.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected virtual async Task SaveToDatabaseAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        logger.LogInformation("Placeholder: saving to database");
        await Task.CompletedTask;
    }
}