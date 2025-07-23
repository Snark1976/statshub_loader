using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Tests.Infrastructure;

/// <summary>
/// A test implementation of <see cref="IStatsCollector"/> that can be configured to succeed or fail for simulating collector behavior in unit tests.
/// </summary>
public class TestCollector1(bool shouldFail = false, Exception? failureException = null) : IStatsCollector
{
    /// <summary>
    /// Simulates data collection for a seller task, either succeeding or throwing an exception based on configuration.
    /// </summary>
    /// <param name="sellerTask">The seller task to process.</param>
    /// <param name="rateLimiterProvider">The rate limiter provider for API requests.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="Exception">Thrown if configured to fail, using the specified exception or a default one.</exception>
    public async Task CollectAsync(SellerTask sellerTask, IRateLimiterProvider rateLimiterProvider, CancellationToken cancellationToken = default)
    {
        // Simulate some work with a short delay
        await Task.Delay(5, cancellationToken);

        if (shouldFail)
        {
            throw failureException ?? new InvalidOperationException($"{nameof(TestCollector1)} failed intentionally.");
        }
    }
}