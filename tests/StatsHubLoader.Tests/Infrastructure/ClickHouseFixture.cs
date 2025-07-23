using DotNet.Testcontainers.Builders;
using Testcontainers.ClickHouse;
using Xunit;

namespace StatsHubLoader.Tests.Infrastructure;

public class ClickHouseFixture : IAsyncLifetime
{
    public ClickHouseContainer Container { get; private set; } = new ClickHouseBuilder()
        .WithImage("clickhouse/clickhouse-server:latest-alpine")
        .WithPortBinding(8123, true)
        .WithPortBinding(9000, true)
        .WithEnvironment("CLICKHOUSE_USER", "default")
        .WithEnvironment("CLICKHOUSE_PASSWORD", "default")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(8123))
        .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(9000))
        .Build();

    public Task InitializeAsync() => Container.StartAsync();

    public Task DisposeAsync() => Container.DisposeAsync().AsTask();
}