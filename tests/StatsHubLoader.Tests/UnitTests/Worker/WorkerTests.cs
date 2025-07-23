using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Tests.Infrastructure;
using StatsHubLoader.Worker;
using Xunit;
using SWorker = StatsHubLoader.Worker.Worker;

namespace StatsHubLoader.Tests.UnitTests.Worker;

/// <summary>
/// Unit tests for the Worker class, verifying message processing through ProcessMessageAsync using reflection.
/// </summary>
public class WorkerTests
{
    private readonly IStatsCollectorFactory _statsCollectorFactory;
    private readonly IDistributedLockFactory _distributedLockFactory;
    private readonly ILogger<SWorker> _logger;
    private readonly SWorker _worker;
    private readonly MethodInfo _processMessageAsyncMethod;

    public WorkerTests()
    {
        _statsCollectorFactory = Substitute.For<IStatsCollectorFactory>();
        _distributedLockFactory = Substitute.For<IDistributedLockFactory>();
        _logger = Substitute.For<ILogger<SWorker>>();
        IRateLimiterProvider rateLimiterProvider = Substitute.For<IRateLimiterProvider>();
        IRateLimiterProviderFactory rateLimiterProviderFactory = Substitute.For<IRateLimiterProviderFactory>();
        rateLimiterProviderFactory.CreateProvider().Returns(rateLimiterProvider);

        _worker = new SWorker(
            CreateMockConfiguration(),
            Substitute.For<IMessageConsumer>(),
            _statsCollectorFactory,
            _distributedLockFactory,
            rateLimiterProviderFactory,
            _logger);

        _processMessageAsyncMethod = typeof(SWorker).GetMethod("ProcessMessageAsync", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("Method ProcessMessageAsync not found.");
    }

    private static WorkerConfiguration CreateMockConfiguration()
    {
        Dictionary<string, string?> settings = new()
        {
            ["Worker:MaxConcurrentWorkers"] = "2",
            ["Worker:SellerProcessingTimeoutSeconds"] = "1800",
            ["Worker:BasicLockIntervalInSecond"] = "60",
            ["Worker:LockExtensionIntervalInSeconds"] = "30"
        };

        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        return new WorkerConfiguration(config);
    }

    private async Task InvokeProcessMessageAsync(string message)
    {
        await (Task)_processMessageAsyncMethod.Invoke(_worker, [message])!;
    }

    [Fact]
    public async Task ProcessMessageAsync_AllCollectorsSucceed_LogsSuccess()
    {
        // Arrange
        SellerTask task = new("Wildberries", "Orders", Guid.NewGuid(), "key", null);
        string message = JsonSerializer.Serialize(task);
        IDistributedLock distributedLock = Substitute.For<IDistributedLock>();
        IStatsCollector collector1 = new TestCollector1();
        IStatsCollector collector2 = new TestCollector2();

        _distributedLockFactory
            .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60))
            .Returns(distributedLock);

        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendAsync().Returns(Task.CompletedTask);
        distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);

        _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType).Returns([collector1, collector2]);

        // Act
        await InvokeProcessMessageAsync(message);

        // Assert
        await distributedLock.Received(1).DisposeAsync();

        _logger.Received(1).Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Successfully processed collector TestCollector1")),
            null,
            Arg.Any<Func<object, Exception?, string>>());

        _logger.Received(1).Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Successfully processed collector TestCollector2")),
            null,
            Arg.Any<Func<object, Exception?, string>>());

        _logger.Received(1).Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Task processing completed") 
                                && o.ToString()!.Contains("2 of 2 collectors succeeded")),
            null,
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ProcessMessageAsync_SomeCollectorsFail_LogsErrorsAndContinues()
    {
        // Arrange
        SellerTask task = new("Wildberries", "Orders", Guid.NewGuid(), "key", null);
        string message = JsonSerializer.Serialize(task);
        IDistributedLock distributedLock = Substitute.For<IDistributedLock>();
        IStatsCollector collector1 = new TestCollector1();
        IStatsCollector collector2 = new TestCollector2(shouldFail: true, new InvalidOperationException("TestCollector2 failed"));

        _distributedLockFactory
            .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60))
            .Returns(distributedLock);

        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendAsync().Returns(Task.CompletedTask);
        distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);

        _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType).Returns([collector1, collector2]);

        // Act
        await InvokeProcessMessageAsync(message);

        // Assert
        await distributedLock.Received(1).DisposeAsync();

        _logger.Received(1).Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Successfully processed collector TestCollector1")),
            null,
            Arg.Any<Func<object, Exception?, string>>());

        _logger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Error processing collector TestCollector2")),
            Arg.Is<InvalidOperationException>(e => e.Message == "TestCollector2 failed"),
            Arg.Any<Func<object, Exception?, string>>());

        _logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Task processing completed") 
                                && o.ToString()!.Contains("1 of 2 collectors succeeded") 
                                && o.ToString()!.Contains("TestCollector2 (TestCollector2 failed)")),
            null,
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ProcessMessageAsync_AllCollectorsFail_LogsAllErrors()
    {
        // Arrange
        SellerTask task = new("Wildberries", "Orders", Guid.NewGuid(), "key", null);
        string message = JsonSerializer.Serialize(task);
        IDistributedLock distributedLock = Substitute.For<IDistributedLock>();
        IStatsCollector collector1 = new TestCollector1(shouldFail: true, new InvalidOperationException("TestCollector1 failed"));
        IStatsCollector collector2 = new TestCollector2(shouldFail: true, new InvalidOperationException("TestCollector2 failed"));

        _distributedLockFactory
            .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60))
            .Returns(distributedLock);

        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendAsync().Returns(Task.CompletedTask);
        distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);

        _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType).Returns([collector1, collector2]);

        // Act
        await InvokeProcessMessageAsync(message);

        // Assert
        await distributedLock.Received(1).DisposeAsync();

        _logger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Error processing collector TestCollector1")),
            Arg.Is<InvalidOperationException>(e => e.Message == "TestCollector1 failed"),
            Arg.Any<Func<object, Exception?, string>>());

        _logger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Error processing collector TestCollector2")),
            Arg.Is<InvalidOperationException>(e => e.Message == "TestCollector2 failed"),
            Arg.Any<Func<object, Exception?, string>>());

        _logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Task processing completed") 
                                && o.ToString()!.Contains("0 of 2 collectors succeeded") 
                                && o.ToString()!.Contains("TestCollector1 (TestCollector1 failed)") 
                                && o.ToString()!.Contains("TestCollector2 (TestCollector2 failed)")),
            null,
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ProcessMessageAsync_NoCollectors_ThrowsAndLogsError()
    {
        // Arrange
        SellerTask task = new("Wildberries", "Orders", Guid.NewGuid(), "key", null);
        string message = JsonSerializer.Serialize(task);
        IDistributedLock distributedLock = Substitute.For<IDistributedLock>();

        _distributedLockFactory
            .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60))
            .Returns(distributedLock);

        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendAsync().Returns(Task.CompletedTask);
        distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);

        _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType).Returns([]);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => InvokeProcessMessageAsync(message));

        _logger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("No collectors found for Marketplace")),
            null,
            Arg.Any<Func<object, Exception?, string>>());
    }
}