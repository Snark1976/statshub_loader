using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.MessagingQueue;

/// <summary>
///     Consumes messages from a MessagingQueue queue asynchronously.
/// </summary>
public class RabbitMqConsumer(RabbitMqConfiguration config, ILogger<RabbitMqConsumer> logger) : IMessageConsumer
{
    private readonly IConnectionFactory _connectionFactory =
        config.CreateConnectionFactory() ?? throw new ArgumentNullException(nameof(config.CreateConnectionFactory));

    private readonly string _queueName = config.QueueName ?? throw new ArgumentNullException(nameof(config.QueueName));
    private IChannel? _channel;
    private IConnection? _connection;
    private bool _disposed;

    /// <summary>
    ///     Starts consuming messages from the configured MessagingQueue queue.
    /// </summary>
    /// <param name="messageHandler">The handler to process incoming messages.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Thrown when connection or channel cannot be created.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the consumer is disposed.</exception>
    public async Task StartConsumingAsync(Func<string, Task> messageHandler, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(RabbitMqConsumer));
        ArgumentNullException.ThrowIfNull(messageHandler);

        try
        {
            // Initialize connection and channel
            (_connection, _channel) = await WaitForConnectionWithRetryAsync(cancellationToken);

            await _channel.QueueDeclareAsync(
                _queueName,
                true,
                false,
                false,
                cancellationToken: cancellationToken
            );

            // Set QoS to limit prefetch to 1 message per consumer
            await _channel.BasicQosAsync(0, 1, false, cancellationToken);

            // Configure async consumer
            AsyncEventingBasicConsumer consumer = new(_channel);
            consumer.ReceivedAsync += async (_, ea) =>
            {
                try
                {
                    byte[] body = ea.Body.ToArray();
                    string message = Encoding.UTF8.GetString(body);
                    logger.LogInformation("Received message from queue {QueueName}: {Message}", _queueName, message);
                    await messageHandler(message);
                    await _channel.BasicAckAsync(ea.DeliveryTag, false, cancellationToken);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error processing message from queue: {QueueName}", _queueName);
                    await _channel.BasicNackAsync(ea.DeliveryTag, false, true, cancellationToken);
                }
            };

            // Start consuming
            await _channel.BasicConsumeAsync(_queueName, false, consumer, cancellationToken);
            logger.LogInformation("Started consuming messages from queue: {QueueName}", _queueName);

            // Keep consumer running until cancellation
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("RabbitMQ consumer stopped due to cancellation for queue: {QueueName}", _queueName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error starting RabbitMQ consumer for queue: {QueueName}", _queueName);
            throw;
        }
    }

    /// <summary>
    ///     Disposes of MessagingQueue connection and channel resources asynchronously.
    /// </summary>
    /// <returns>A ValueTask representing the asynchronous operation.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            if (_channel is { IsOpen: true })
            {
                await _channel.CloseAsync();
                _channel.Dispose();
            }

            if (_connection is { IsOpen: true })
            {
                await _connection.CloseAsync();
                _connection.Dispose();
            }

            logger.LogInformation("RabbitMQ consumer disposed for queue: {QueueName}", _queueName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during RabbitMQ consumer disposal for queue: {QueueName}", _queueName);
        }
        finally
        {
            _channel = null;
            _connection = null;
        }
    }

    /// <summary>
    ///     Disposes of MessagingQueue connection and channel resources synchronously.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        try
        {
            Task.Run(async () => await DisposeAsync()).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during synchronous disposal for queue: {QueueName}", _queueName);
        }
    }

    private async Task<(IConnection connection, IChannel channel)> WaitForConnectionWithRetryAsync(CancellationToken cancellationToken = default)
    {
        const int maxRetries = 5;
        const int baseDelaySeconds = 2;
        for (int attempt = 1; attempt <= maxRetries; attempt++)
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                double delay = Math.Pow(baseDelaySeconds, attempt);
                await Task.Delay(TimeSpan.FromSeconds(delay), cancellationToken);
                IConnection connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
                IChannel channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
                if (attempt > 1)
                    logger.LogInformation("Connected to RabbitMQ on attempt {Attempt}", attempt);
                return (connection, channel);
            }
            catch (Exception ex) when (attempt < maxRetries)
            {
                logger.LogWarning(ex, "Attempt {Attempt}/{MaxAttempts} to connect to RabbitMQ failed. Retrying in {Delay}s...",
                    attempt, maxRetries, baseDelaySeconds);
            }

        throw new InvalidOperationException($"Unable to connect to RabbitMQ after {maxRetries} attempts.");
    }
}