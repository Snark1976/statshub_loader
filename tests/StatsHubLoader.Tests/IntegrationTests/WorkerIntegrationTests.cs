using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.MessagingQueue;
using StatsHubLoader.Tests.Infrastructure;
using StatsHubLoader.Worker;
using Testcontainers.RabbitMq;
using Xunit;
using Xunit.Abstractions;
using RabbitMqConfiguration = StatsHubLoader.Infrastructure.MessagingQueue.RabbitMqConfiguration;
using SWorker = StatsHubLoader.Worker.Worker;

namespace StatsHubLoader.Tests.IntegrationTests;

/// <summary>
///     Integration tests for the Worker class, verifying interaction with RabbitMQ queue and handling of valid/invalid tasks.
/// </summary>
public class WorkerIntegrationTests : IAsyncLifetime, IClassFixture<RabbitMqFixture>
{
    private readonly IDistributedLockFactory _distributedLockFactory;
    private readonly ILogger<WorkerIntegrationTests> _logger;
    private readonly IMessageConsumer _messageConsumer;
    private readonly MethodInfo _processMessageAsyncMethod;
    private readonly RabbitMqTestPublisher _publisher;
    private readonly RabbitMqContainer _rabbitMqContainer;
    private readonly IRateLimiterProviderFactory _rateLimiterProviderFactory;
    private readonly IStatsCollectorFactory _statsCollectorFactory;
    private readonly SWorker _worker;
    private readonly ILogger<SWorker> _workerLogger;

    /// <summary>
    ///     Initializes a new instance of the <see cref="WorkerIntegrationTests" /> class.
    /// </summary>
    public WorkerIntegrationTests(ITestOutputHelper outputHelper, RabbitMqFixture rabbitMqFixture)
    {
        ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddXunit(outputHelper).SetMinimumLevel(LogLevel.Debug));
        _logger = loggerFactory.CreateLogger<WorkerIntegrationTests>();
        _workerLogger = Substitute.For<ILogger<SWorker>>();
        _rabbitMqContainer = rabbitMqFixture.Container;

        ServiceCollection services = [];
        IConfiguration configuration = ConfigureMockConfiguration();
        services.AddSingleton<WorkerConfiguration>(_ => new WorkerConfiguration(configuration));
        services.AddSingleton<ILogger<SWorker>>(_ => _workerLogger);
        services.AddSingleton<ILogger<RabbitMqConsumer>>(_ => loggerFactory.CreateLogger<RabbitMqConsumer>());
        services.AddSingleton<ILogger<RabbitMqTestPublisher>>(_ => loggerFactory.CreateLogger<RabbitMqTestPublisher>());

        _statsCollectorFactory = Substitute.For<IStatsCollectorFactory>();
        services.AddSingleton<IStatsCollectorFactory>(_ => _statsCollectorFactory);

        _distributedLockFactory = Substitute.For<IDistributedLockFactory>();
        services.AddSingleton<IDistributedLockFactory>(_ => _distributedLockFactory);

        _rateLimiterProviderFactory = Substitute.For<IRateLimiterProviderFactory>();
        services.AddSingleton<IRateLimiterProviderFactory>(_ => _rateLimiterProviderFactory);

        services.AddSingleton<RabbitMqConfiguration>(_ => new RabbitMqConfiguration(configuration));
        services.AddSingleton<IMessageConsumer, RabbitMqConsumer>();
        services.AddSingleton<RabbitMqTestPublisher>(_ => new RabbitMqTestPublisher(
            _rabbitMqContainer.GetConnectionString(),
            "test-queue",
            loggerFactory.CreateLogger<RabbitMqTestPublisher>()));
        services.AddSingleton<SWorker>();

        IServiceProvider serviceProvider = services.BuildServiceProvider();

        _worker = serviceProvider.GetService<SWorker>() ?? throw new InvalidOperationException("Failed to resolve SWorker from service provider.");
        _messageConsumer = serviceProvider.GetService<IMessageConsumer>() ??
                           throw new InvalidOperationException("Failed to resolve IMessageConsumer from service provider.");
        _publisher = serviceProvider.GetService<RabbitMqTestPublisher>() ??
                     throw new InvalidOperationException("Failed to resolve RabbitMqTestPublisher from service provider.");
        _statsCollectorFactory = serviceProvider.GetService<IStatsCollectorFactory>() ??
                                 throw new InvalidOperationException("Failed to resolve IStatsCollectorFactory from service provider.");
        _distributedLockFactory = serviceProvider.GetService<IDistributedLockFactory>() ??
                                  throw new InvalidOperationException("Failed to resolve IDistributedLockFactory from service provider.");
        _rateLimiterProviderFactory = serviceProvider.GetService<IRateLimiterProviderFactory>() ??
                                      throw new InvalidOperationException("Failed to resolve IRateLimiterProviderFactory from service provider.");

        _processMessageAsyncMethod = typeof(SWorker)
                                         .GetMethod("ProcessMessageAsync", BindingFlags.NonPublic | BindingFlags.Instance, null, [typeof(string)],
                                             null)
                                     ?? throw new InvalidOperationException("Method ProcessMessageAsync not found.");
    }

    public async Task InitializeAsync()
    {
        try
        {
            await SetupRabbitMqQueue();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to setup RabbitMQ queue 'test-queue'.");
            throw;
        }
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask; // RabbitMqFixture manages container disposal
    }

    private IConfiguration ConfigureMockConfiguration()
    {
        string host = _rabbitMqContainer.Hostname;
        string port = _rabbitMqContainer.GetMappedPublicPort(5672).ToString();
        string userName = "guest";
        string password = "guest";
        string queueName = "test-queue";

        string jsonConfig = $$"""
                              {
                                  "Worker": {
                                      "MaxConcurrentWorkers": "5",
                                      "SellerProcessingTimeoutSeconds": "1800",
                                      "BasicLockIntervalInSecond": "60",
                                      "LockExtensionIntervalInSeconds": "30"
                                  },
                                  "RabbitMQ": {
                                      "Host": "{{host}}",
                                      "Port": "{{port}}",
                                      "UserName": "{{userName}}",
                                      "Password": "{{password}}",
                                      "QueueName": "{{queueName}}"
                                  }
                              }
                              """;

        return new ConfigurationBuilder()
            .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(jsonConfig)))
            .Build();
    }

    private async Task SetupRabbitMqQueue(CancellationToken cancellationToken = default)
    {
        try
        {
            await using IConnection connection = await new ConnectionFactory
            {
                Uri = new Uri(_rabbitMqContainer.GetConnectionString())
            }.CreateConnectionAsync(cancellationToken);
            await using IChannel channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            await channel.QueueDeclareAsync(
                "test-queue",
                true,
                false,
                false,
                cancellationToken: cancellationToken
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to setup RabbitMQ queue 'test-queue'.");
            throw;
        }
    }

    [Fact]
    public async Task ProcessMessageAsync_ReceivesValidTaskAndProcessesSuccessfully()
    {
        // Arrange
        SellerTask task = new("Wildberries", "Orders", Guid.NewGuid(), "key123", null);
        string message = JsonSerializer.Serialize(task);

        IDistributedLock distributedLock = Substitute.For<IDistributedLock>();
        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendAsync().Returns(Task.CompletedTask);
        distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);
        _distributedLockFactory
            .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", Arg.Any<TimeSpan>())
            .Returns(distributedLock);

        IRateLimiterProvider rateLimiterProvider = Substitute.For<IRateLimiterProvider>();
        _rateLimiterProviderFactory.CreateProvider().Returns(rateLimiterProvider);

        IStatsCollector collector = new TestCollector1();
        _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType).Returns([collector]);

        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(30));
        TaskCompletionSource<bool> messageProcessed = new();
        Task consumeTask = _messageConsumer.StartConsumingAsync(async msg =>
        {
            await InvokeProcessMessageAsync(msg);
            messageProcessed.SetResult(true);
        }, cts.Token);

        // Act
        await _publisher.PublishAsync(message, cts.Token);
        await Task.WhenAny(messageProcessed.Task, Task.Delay(TimeSpan.FromSeconds(10), cts.Token));

        // Assert
        await cts.CancelAsync();
        try
        {
            await consumeTask;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Consume task completed with exception: {ExceptionType}, Message: {Message}", ex.GetType().Name, ex.Message);
        }

        await distributedLock.Received(1).DisposeAsync();
        _workerLogger.Received(1).Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Successfully processed collector TestCollector1")),
            null,
            Arg.Any<Func<object, Exception?, string>>());
        _workerLogger.Received(1).Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Task processing completed") &&
                                o.ToString()!.Contains("1 of 1 collectors succeeded")),
            null,
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ProcessMessageAsync_InvalidTask_LogsError()
    {
        // Arrange
        string invalidMessage = "{}"; // Некорректный JSON (пустой объект)

        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(30));
        TaskCompletionSource<bool> messageProcessed = new();
        Task consumeTask = _messageConsumer.StartConsumingAsync(async msg =>
        {
            await InvokeProcessMessageAsync(msg);
            messageProcessed.SetResult(true);
        }, cts.Token);

        // Act
        await _publisher.PublishAsync(invalidMessage, cts.Token);
        await Task.WhenAny(messageProcessed.Task, Task.Delay(TimeSpan.FromSeconds(10), cts.Token));

        // Assert
        await cts.CancelAsync();
        try
        {
            await consumeTask;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Consume task completed with exception: {ExceptionType}, Message: {Message}", ex.GetType().Name, ex.Message);
        }

        _distributedLockFactory.DidNotReceive().CreateLock(Arg.Any<string>(), Arg.Any<TimeSpan>());
        _rateLimiterProviderFactory.DidNotReceive().CreateProvider();
        _workerLogger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Invalid JSON format in message")),
            Arg.Is<JsonException>(e => e.Message.Contains("JSON deserialization for type 'StatsHubLoader.Domain.Entities.SellerTask' was missing")),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ProcessMessageAsync_RabbitMqConnectionFails_LogsError()
    {
        // Arrange
        SellerTask task = new("Wildberries", "Orders", Guid.NewGuid(), "key123", null);
        string message = JsonSerializer.Serialize(task);

        ILogger<RabbitMqTestPublisher> publisherLogger = Substitute.For<ILogger<RabbitMqTestPublisher>>();
        RabbitMqTestPublisher invalidPublisher = new(
            "amqp://guest:guest@localhost:9999/", // Неверный порт
            "test-queue",
            publisherLogger);

        // Act
        await Assert.ThrowsAsync<BrokerUnreachableException>(() => invalidPublisher.PublishAsync(message));

        // Assert
        publisherLogger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Error publishing message to queue: test-queue")),
            Arg.Is<BrokerUnreachableException>(ex => ex.Message.Contains("None of the specified endpoints were reachable")),
            Arg.Any<Func<object, Exception?, string>>());
        _workerLogger.DidNotReceive().Log(
            Arg.Any<LogLevel>(),
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Any<Exception>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    private async Task InvokeProcessMessageAsync(string message)
    {
        try
        {
            object? result = _processMessageAsyncMethod.Invoke(_worker, [message]);
            if (result is Task task)
            {
                await task;
            }
            else
            {
                _logger.LogError("ProcessMessageAsync did not return a Task.");
                throw new InvalidOperationException("ProcessMessageAsync did not return a Task.");
            }
        }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            _logger.LogError(ex.InnerException, "TargetInvocationException caught with inner exception: {InnerType}, Message: {InnerMessage}",
                ex.InnerException.GetType().Name, ex.InnerException.Message);
            throw ex.InnerException;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while invoking ProcessMessageAsync.");
            throw;
        }
    }
}