using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.MessagingQueue;

/// <summary>
/// Consumes messages from a MessagingQueue queue asynchronously.
/// </summary>
public class RabbitMqConsumer(RabbitMqConfiguration config, ILogger<RabbitMqConsumer> logger) : IMessageConsumer
{
    private IConnection? _connection;
    private IChannel? _channel;
    private readonly string _queueName = config.QueueName ?? throw new ArgumentNullException(nameof(config.QueueName));
    private readonly IConnectionFactory _connectionFactory = 
        config.CreateConnectionFactory() ?? throw new ArgumentNullException(nameof(config.CreateConnectionFactory));
    private bool _disposed;

    /// <summary>
    /// Starts consuming messages from the configured MessagingQueue queue.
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
            _connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            if (_connection == null)
                throw new InvalidOperationException("Failed to create MessagingQueue connection.");

            _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
            if (_channel == null)
                throw new InvalidOperationException("Failed to create MessagingQueue channel.");

            await _channel.QueueDeclareAsync(
                queue: _queueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken
            );

            // Set QoS to limit prefetch to 1 message per consumer
            await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: cancellationToken);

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
                    await _channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false, cancellationToken: cancellationToken);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error processing message from queue: {QueueName}", _queueName);
                    await _channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: cancellationToken);
                }
            };

            // Start consuming
            await _channel.BasicConsumeAsync(queue: _queueName, autoAck: false, consumer: consumer, cancellationToken: cancellationToken);
            logger.LogInformation("Started consuming messages from queue: {QueueName}", _queueName);

            // Keep consumer running until cancellation
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("MessagingQueue consumer stopped due to cancellation for queue: {QueueName}", _queueName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error starting MessagingQueue consumer for queue: {QueueName}", _queueName);
            throw;
        }
    }

    /// <summary>
    /// Disposes of MessagingQueue connection and channel resources asynchronously.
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

            logger.LogInformation("MessagingQueue consumer disposed for queue: {QueueName}", _queueName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during MessagingQueue consumer disposal for queue: {QueueName}", _queueName);
        }
        finally
        {
            _channel = null;
            _connection = null;
        }
    }

    /// <summary>
    /// Disposes of MessagingQueue connection and channel resources synchronously.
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
}