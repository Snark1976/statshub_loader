using Xunit;
using Testcontainers.ClickHouse;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;
using DotNet.Testcontainers.Containers;
using StatsHubLoader.Tests.Infrastructure;

namespace StatsHubLoader.Tests.IntegrationTests;

/// <summary>
/// Tests the setup of Testcontainers for ClickHouse, RabbitMQ, and Redis.
/// </summary>
public class ContainerSetupTests
{
    [Fact]
    public async Task Containers_ShouldStartSuccessfully()
    {
        // Arrange
        (ClickHouseContainer clickHouse, RabbitMqContainer rabbitMq, RedisContainer redis) = await TestContainersSetup.StartContainersAsync();

        // Act
        bool clickHouseRunning = clickHouse.State == TestcontainersStates.Running;
        bool rabbitMqRunning = rabbitMq.State == TestcontainersStates.Running;
        bool redisRunning = redis.State == TestcontainersStates.Running;

        // Assert
        Assert.True(clickHouseRunning, "ClickHouse container should be running.");
        Assert.True(rabbitMqRunning, "RabbitMQ container should be running.");
        Assert.True(redisRunning, "Redis container should be running.");

        // Cleanup
        await TestContainersSetup.DisposeContainersAsync((clickHouse, rabbitMq, redis));
    }
}