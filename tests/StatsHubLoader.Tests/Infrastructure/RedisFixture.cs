using DotNet.Testcontainers.Builders;
using Testcontainers.Redis;
using Xunit;

namespace StatsHubLoader.Tests.Infrastructure;

public class RedisFixture : IAsyncLifetime
{
    public RedisContainer Container { get; private set; } = new RedisBuilder()
        .WithImage("redis:alpine")
        .WithPortBinding(6379, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(6379))
        .Build();

    public Task InitializeAsync() => Container.StartAsync();

    public Task DisposeAsync() => Container.DisposeAsync().AsTask();
}