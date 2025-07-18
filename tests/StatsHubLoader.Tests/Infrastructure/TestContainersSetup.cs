using DotNet.Testcontainers.Builders;
using Testcontainers.ClickHouse;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;

namespace StatsHubLoader.Tests.Infrastructure;

/// <summary>
/// Provides setup for Testcontainers to initialize DataBase, MessagingQueue, and DistributedCache containers for integration tests.
/// </summary>
public static class TestContainersSetup
{
    /// <summary>
    /// Starts DataBase, MessagingQueue, and DistributedCache containers and returns them for use in integration tests.
    /// </summary>
    /// <returns>A tuple containing the initialized DataBase, MessagingQueue, and DistributedCache containers.</returns>
    public static async Task<(ClickHouseContainer, RabbitMqContainer, RedisContainer)> StartContainersAsync()
    {
        // Initialize DataBase container
        ClickHouseContainer clickHouseContainer = new ClickHouseBuilder()
            .WithImage("clickhouse/clickhouse-server:latest-alpine")
            .WithPortBinding(8123, true)
            .WithPortBinding(9000, true)
            .WithEnvironment("CLICKHOUSE_USER", "default")
            .WithEnvironment("CLICKHOUSE_PASSWORD", "default")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(8123))
            .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(9000))
            .Build();

        // Initialize MessagingQueue container
        RabbitMqContainer rabbitMqContainer = new RabbitMqBuilder()
            .WithImage("rabbitmq:alpine")
            .WithPortBinding(5672, true)
            .WithPortBinding(15672, true)
            .WithUsername("guest")
            .WithPassword("guest")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(5672))
            .Build();

        // Initialize DistributedCache container
        RedisContainer redisContainer = new RedisBuilder()
            .WithImage("redis:alpine")
            .WithPortBinding(6379, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(6379))
            .Build();

        // Start all containers concurrently
        await Task.WhenAll(
            clickHouseContainer.StartAsync(),
            rabbitMqContainer.StartAsync(),
            redisContainer.StartAsync());

        return (clickHouseContainer, rabbitMqContainer, redisContainer);
    }

    /// <summary>
    /// Disposes of the containers to clean up resources after tests.
    /// </summary>
    /// <param name="containers">The tuple of containers to dispose.</param>
    public static async Task DisposeContainersAsync((ClickHouseContainer, RabbitMqContainer, RedisContainer) containers)
    {
        await Task.WhenAll(
            containers.Item1.DisposeAsync().AsTask(),
            containers.Item2.DisposeAsync().AsTask(),
            containers.Item3.DisposeAsync().AsTask());
    }
}