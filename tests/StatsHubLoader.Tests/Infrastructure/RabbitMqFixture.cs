using DotNet.Testcontainers.Builders;
using Testcontainers.RabbitMq;
using Xunit;

namespace StatsHubLoader.Tests.Infrastructure;

public class RabbitMqFixture : IAsyncLifetime
{
    public RabbitMqContainer Container { get; } = new RabbitMqBuilder()
        .WithImage("rabbitmq:alpine")
        .WithPortBinding(5672, true)
        .WithPortBinding(15672, true)
        .WithUsername("guest")
        .WithPassword("guest")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(5672))
        .Build();

    public Task InitializeAsync()
    {
        return Container.StartAsync();
    }

    public Task DisposeAsync()
    {
        return Container.DisposeAsync().AsTask();
    }
}