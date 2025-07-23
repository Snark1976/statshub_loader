using Xunit;
using Testcontainers.ClickHouse;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;
using DotNet.Testcontainers.Containers;
using StatsHubLoader.Tests.Infrastructure;
using Xunit.Abstractions;

namespace StatsHubLoader.Tests.IntegrationTests;

/// <summary>
/// Tests the setup of Testcontainers for DataBase, MessagingQueue, and DistributedCache.
/// </summary>
public class ContainerSetupTests(RedisFixture redis, RabbitMqFixture rabbitMq, ClickHouseFixture clickHouse):
    IClassFixture<RedisFixture>, 
    IClassFixture<RabbitMqFixture>,
    IClassFixture<ClickHouseFixture>
{
    [Fact]
    public void Containers_ShouldStartSuccessfully()
    {
        // Arrange

        // Act
        bool clickHouseRunning = clickHouse.Container.State == TestcontainersStates.Running;
        bool rabbitMqRunning = rabbitMq.Container.State == TestcontainersStates.Running;
        bool redisRunning = redis.Container.State == TestcontainersStates.Running;

        // Assert
        Assert.True(clickHouseRunning, "DataBase container should be running.");
        Assert.True(rabbitMqRunning, "MessagingQueue container should be running.");
        Assert.True(redisRunning, "DistributedCache container should be running.");
    }
}