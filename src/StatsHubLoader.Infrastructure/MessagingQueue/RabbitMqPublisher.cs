using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace StatsHubLoader.Infrastructure.MessagingQueue;

public interface IRabbitMqPublisher
{
    /// <summary>
    ///     Publishes a message to the specified MessagingQueue queue asynchronously.
    /// </summary>
    /// <param name="message">The message to publish.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Thrown when connection or channel cannot be created.</exception>
    Task PublishAsync(string message, CancellationToken cancellationToken = default);
}

/// <summary>
///     A test utility for publishing messages to a MessagingQueue queue.
/// </summary>
public class RabbitMqPublisher(RabbitMqConfiguration config, ILogger<RabbitMqPublisher> logger) : IRabbitMqPublisher
{
    private readonly IConnectionFactory _connectionFactory =
        config.CreateConnectionFactory() ?? throw new ArgumentNullException(nameof(config.CreateConnectionFactory));

    /// <summary>
    ///     Publishes a message to the specified MessagingQueue queue asynchronously.
    /// </summary>
    /// <param name="message">The message to publish.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Thrown when connection or channel cannot be created.</exception>
    public async Task PublishAsync(string message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        try
        {
            await using IConnection connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            await using IChannel channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

            await channel.QueueDeclareAsync(
                config.QueueName,
                true,
                false,
                false,
                cancellationToken: cancellationToken
            );

            byte[] body = Encoding.UTF8.GetBytes(message);
            BasicProperties properties = new()
            {
                Persistent = true
            };

            await channel.BasicPublishAsync(
                "",
                config.QueueName,
                false,
                properties,
                body,
                cancellationToken
            );

            logger.LogInformation("Published message to queue {QueueName}: {Message}", config.QueueName, message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error publishing message to queue: {QueueName}", config.QueueName);
            throw;
        }
    }
}