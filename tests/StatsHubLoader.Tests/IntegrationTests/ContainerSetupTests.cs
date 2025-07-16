using Xunit;
using Testcontainers.ClickHouse;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;
using DotNet.Testcontainers.Containers;
using StatsHubLoader.Tests.Infrastructure;

namespace StatsHubLoader.Tests.IntegrationTests;

/// <summary>
/// Tests the setup of Testcontainers for DataBase, MessagingQueue, and DistributedCache.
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
        Assert.True(clickHouseRunning, "DataBase container should be running.");
        Assert.True(rabbitMqRunning, "MessagingQueue container should be running.");
        Assert.True(redisRunning, "DistributedCache container should be running.");

        // Cleanup
        await TestContainersSetup.DisposeContainersAsync((clickHouse, rabbitMq, redis));
    }
}