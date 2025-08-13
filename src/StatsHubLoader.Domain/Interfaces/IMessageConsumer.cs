namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
///     Defines a consumer for processing messages from a message queue.
/// </summary>
public interface IMessageConsumer : IAsyncDisposable
{
    /// <summary>
    ///     Starts consuming messages from the configured queue.
    /// </summary>
    /// <param name="messageHandler">The handler to process incoming messages.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task StartConsumingAsync(Func<string, Task> messageHandler, CancellationToken cancellationToken = default);
}