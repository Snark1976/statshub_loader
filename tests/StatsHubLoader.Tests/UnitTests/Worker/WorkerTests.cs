using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using StatsHubLoader.Application;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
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
        _worker = new SWorker(
            MockWorkerConfiguration(), 
            Substitute.For<IMessageConsumer>(), 
            _statsCollectorFactory, 
            _distributedLockFactory, 
            _logger);
        _processMessageAsyncMethod = typeof(SWorker).GetMethod("ProcessMessageAsync", BindingFlags.NonPublic | BindingFlags.Instance)
                                     ?? throw new InvalidOperationException("Method ProcessMessageAsync not found.");
    }

    private static WorkerConfiguration MockWorkerConfiguration()
    {
        IConfiguration configuration = Substitute.For<IConfiguration>();
        IConfigurationSection workerSection = Substitute.For<IConfigurationSection>();
        workerSection.Value.Returns("2"); // MaxConcurrentWorkers
        configuration.GetSection("Worker:MaxConcurrentWorkers").Returns(workerSection);
        IConfigurationSection redisSection = Substitute.For<IConfigurationSection>();
        redisSection.Value.Returns("60"); // DefaultProcessingTimeoutSeconds
        configuration.GetSection("DistributedCache:DefaultProcessingTimeoutSeconds").Returns(redisSection);
        WorkerConfiguration workerConfiguration = new(configuration);
        return workerConfiguration;
    }

    private async Task InvokeProcessMessageAsync(string message)
    {
        await (Task)_processMessageAsyncMethod.Invoke(_worker, [message])!;
    }

    [Fact]
    public async Task ProcessMessageAsync_ValidMessage_DeserializesAndProcessesTask()
    {
        // Arrange
        SellerTask task = new( Marketplace: "Wildberries", TaskType: "Base", SellerId: Guid.NewGuid(), ApiKey: "key123", Metadata: null);
        string message = JsonSerializer.Serialize(task);
        IDistributedLock distributedLock = Substitute.For<IDistributedLock>();
        IStatsCollector collector = Substitute.For<IStatsCollector>();

        _distributedLockFactory
            .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(30))
            .Returns(distributedLock);
        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.IsLockHeldAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendLockAsync().Returns(Task.CompletedTask);
        _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType).Returns([collector]);
        collector.CollectAsync(task).Returns(Task.CompletedTask);

        // Act
        await InvokeProcessMessageAsync(message);

        // Assert
        _statsCollectorFactory.Received(1).CreateCollectors(task.Marketplace, task.TaskType);
        await collector.Received(1).CollectAsync(task);
        await distributedLock.Received(1).AcquireAsync();
        await distributedLock.Received(1).ExtendLockAsync();
        await distributedLock.Received(1).StopExtendingLockAsync();
    }

    [Fact]
    public async Task ProcessMessageAsync_InvalidMessage_LogsErrorAndReturns()
    {
        // Arrange
        const string invalidMessage = "invalid json";
        _logger.ClearReceivedCalls();

        // Act
        await InvokeProcessMessageAsync(invalidMessage);

        // Assert
        _logger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Invalid JSON format")),
            Arg.Any<JsonException>(),
            Arg.Any<Func<object, Exception, string>>()!);
        _statsCollectorFactory.DidNotReceive().CreateCollectors(Arg.Any<string>(), Arg.Any<string>());
        _distributedLockFactory.DidNotReceive().CreateLock(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>());
    }

    [Fact]
    public async Task ProcessMessageAsync_LockNotAcquired_LogsWarningAndReturns()
    {
        // Arrange
        SellerTask task = new( Marketplace: "Wildberries", TaskType: "Orders", SellerId: Guid.NewGuid(), ApiKey: "key123", Metadata: null );
        string message = JsonSerializer.Serialize(task);
        IDistributedLock distributedLock = Substitute.For<IDistributedLock>();
        distributedLock.AcquireAsync().Returns(Task.FromResult(false));

        _distributedLockFactory
            .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(30))
            .Returns(distributedLock);
        _logger.ClearReceivedCalls();

        // Act
        await InvokeProcessMessageAsync(message);

        // Assert
        _logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Task already being processed")),
            Arg.Any<Exception>(),
            Arg.Any<Func<object, Exception, string>>()!);
        _statsCollectorFactory.DidNotReceive().CreateCollectors(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ProcessMessageAsync_CollectorThrowsException_LogsErrorAndReThrows()
    {
        // Arrange
        SellerTask task = new( Marketplace: "Wildberries", TaskType: "Orders", SellerId: Guid.NewGuid(), ApiKey: "key123", Metadata: null );
        string message = JsonSerializer.Serialize(task);
        IDistributedLock distributedLock = Substitute.For<IDistributedLock>();
        IStatsCollector collector = Substitute.For<IStatsCollector>();

        _distributedLockFactory
            .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(30))
            .Returns(distributedLock);
        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.IsLockHeldAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendLockAsync().Returns(Task.CompletedTask);
        _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType).Returns([collector]);
        collector.CollectAsync(task).ThrowsAsync(new HttpRequestException("API error"));
        _logger.ClearReceivedCalls();

        // Act
        Func<Task> act = async () => await InvokeProcessMessageAsync(message);

        // Assert
        await act.Should().ThrowAsync<HttpRequestException>()
            .WithMessage("API error");
        _logger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Error processing collectors")),
            Arg.Is<HttpRequestException>(ex => ex.Message == "API error"),
            Arg.Any<Func<object, Exception, string>>()!);
        await distributedLock.Received(1).StopExtendingLockAsync();
    }
}