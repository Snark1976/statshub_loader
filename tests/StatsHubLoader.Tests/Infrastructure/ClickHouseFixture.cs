using DotNet.Testcontainers.Builders;
using Testcontainers.ClickHouse;
using Xunit;

namespace StatsHubLoader.Tests.Infrastructure;

public class ClickHouseFixture : IAsyncLifetime
{
    public ClickHouseFixture()
    {
        Container = new ClickHouseBuilder()
            .WithImage("clickhouse/clickhouse-server:latest")
            .WithPortBinding(8123, true)
            .WithEnvironment("CLICKHOUSE_USER", "default")
            .WithEnvironment("CLICKHOUSE_PASSWORD", "default")
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilPortIsAvailable(8123)
                .UntilHttpRequestIsSucceeded(req =>
                    req.ForPath("/ping")
                        .ForPort(8123)
                        .ForResponseMessageMatching(async resp =>
                        {
                            string content = await resp.Content.ReadAsStringAsync();
                            bool isReady = resp.IsSuccessStatusCode && content.Equals("Ok.\n");
                            return isReady;
                        })))
            .Build();
    }

    public ClickHouseContainer Container { get; }

    public Task InitializeAsync()
    {
        return Container.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await Container.DisposeAsync();
    }
}