using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace StatsHubLoader.Tests.Infrastructure;

/// <summary>
/// A test utility for publishing messages to a MessagingQueue queue.
/// </summary>
public class RabbitMqTestPublisher(string connectionString, string queueName, ILogger<RabbitMqTestPublisher> logger)
{
    private readonly IConnectionFactory _connectionFactory = new ConnectionFactory
    {
        Uri = new Uri(connectionString)
    };

    /// <summary>
    /// Publishes a message to the specified MessagingQueue queue asynchronously.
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
                queue: queueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken
            );

            byte[] body = Encoding.UTF8.GetBytes(message);
            BasicProperties properties = new()
            {
                Persistent = true
            };

            await channel.BasicPublishAsync(
                exchange: "",
                routingKey: queueName,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken
            );

            logger.LogInformation("Published message to queue {QueueName}: {Message}", queueName, message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error publishing message to queue: {QueueName}", queueName);
            throw;
        }
    }
}