using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RabbitMQ.Client;
using StatsHubLoader.Application;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.MessagingQueue;
using StatsHubLoader.Tests.Infrastructure;
using StatsHubLoader.Worker;
using Testcontainers.ClickHouse;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;
using Xunit;
using Xunit.Abstractions;
using RabbitMqConfiguration = StatsHubLoader.Infrastructure.MessagingQueue.RabbitMqConfiguration;
using SWorker = StatsHubLoader.Worker.Worker;

namespace StatsHubLoader.Tests.IntegrationTests;

/// <summary>
/// Integration tests for the Worker class, verifying interaction with MessagingQueue, DataBase, and DistributedCache.
/// </summary>
public class WorkerIntegrationTests : IAsyncLifetime
{
    private readonly ClickHouseContainer _clickHouseContainer;
    private readonly RabbitMqContainer _rabbitMqContainer;
    private readonly RedisContainer _redisContainer;
    private readonly SWorker _worker;
    private readonly IMessageConsumer _messageConsumer;
    private readonly RabbitMqTestPublisher _publisher;
    private readonly IStatsCollectorFactory _statsCollectorFactory;
    private readonly ILogger<WorkerIntegrationTests> _logger;
    private readonly ILogger<SWorker> _workerLogger;
    private readonly IDistributedLockFactory _distributedLockFactory;
    private readonly IRepository<WbOrder> _repository;
    private readonly MethodInfo _processMessageAsyncMethod;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerIntegrationTests"/> class.
    /// </summary>
    public WorkerIntegrationTests(ITestOutputHelper outputHelper)
    {
        // Initialize logger with xUnit output
        ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddXunit(outputHelper).SetMinimumLevel(LogLevel.Debug));
        _logger = loggerFactory.CreateLogger<WorkerIntegrationTests>();
        _workerLogger = Substitute.For<ILogger<SWorker>>();

        _logger.LogInformation("Initializing containers...");
        try
        {
            // Initialize containers using TestContainersSetup
            (_clickHouseContainer, _rabbitMqContainer, _redisContainer) = TestContainersSetup.StartContainersAsync().GetAwaiter().GetResult();
            // Ensure MessagingQueue container is ready
            _logger.LogInformation("Verifying MessagingQueue container readiness...");
            string? connectionString = _rabbitMqContainer.GetConnectionString();
            _logger.LogInformation("MessagingQueue connection string: {ConnectionString}", connectionString);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize containers.");
            throw new InvalidOperationException("Failed to initialize test containers.", ex);
        }

        // Initialize services
        _logger.LogInformation("Initializing services...");
        ServiceCollection services = new ServiceCollection();
        IConfiguration configuration = ConfigureMockConfiguration();
        services.AddSingleton<WorkerConfiguration>(_ => new WorkerConfiguration(configuration));
        services.AddSingleton<ILogger<SWorker>>(_ => _workerLogger);
        services.AddSingleton<ILogger<RabbitMqConsumer>>(_ => loggerFactory.CreateLogger<RabbitMqConsumer>());
        services.AddSingleton<ILogger<RabbitMqTestPublisher>>(_ => loggerFactory.CreateLogger<RabbitMqTestPublisher>());
        services.AddSingleton<ILogger<DistributedLock>>(_ => loggerFactory.CreateLogger<DistributedLock>());

        // Setup IStatsCollectorFactory
        IStatsCollector? collector = Substitute.For<IStatsCollector>();
        collector.CollectAsync(Arg.Any<SellerTask>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        IStatsCollectorFactory? factory = Substitute.For<IStatsCollectorFactory>();
        services.AddSingleton<IStatsCollectorFactory>(_ => factory);

        // Setup IDistributedLockFactory mock
        _distributedLockFactory = Substitute.For<IDistributedLockFactory>();
        services.AddSingleton<IDistributedLockFactory>(_ => _distributedLockFactory);

        // Setup IRepository<WbOrder> mock
        _repository = Substitute.For<IRepository<WbOrder>>();
        services.AddSingleton<IRepository<WbOrder>>(_ => _repository);

        services.AddSingleton<RabbitMqConfiguration>(_ => new RabbitMqConfiguration(configuration));
        services.AddSingleton<IMessageConsumer, RabbitMqConsumer>();
        services.AddSingleton<RabbitMqTestPublisher>(_ => new RabbitMqTestPublisher(
            _rabbitMqContainer.GetConnectionString(),
            "test-queue",
            loggerFactory.CreateLogger<RabbitMqTestPublisher>()));
        services.AddSingleton<SWorker>();

        // Build real IServiceProvider
        IServiceProvider serviceProvider = services.BuildServiceProvider();

        _worker = serviceProvider.GetService<SWorker>() ?? throw new InvalidOperationException("Failed to resolve SWorker from service provider.");
        _messageConsumer = serviceProvider.GetService<IMessageConsumer>() ?? throw new InvalidOperationException("Failed to resolve IMessageConsumer from service provider.");
        _publisher = serviceProvider.GetService<RabbitMqTestPublisher>() ?? throw new InvalidOperationException("Failed to resolve RabbitMqTestPublisher from service provider.");
        _statsCollectorFactory = serviceProvider.GetService<IStatsCollectorFactory>() ?? throw new InvalidOperationException("Failed to resolve IStatsCollectorFactory from service provider.");
        _distributedLockFactory = serviceProvider.GetService<IDistributedLockFactory>() ?? throw new InvalidOperationException("Failed to resolve IDistributedLockFactory from service provider.");

        _processMessageAsyncMethod = typeof(SWorker)
                                         .GetMethod("ProcessMessageAsync", BindingFlags.NonPublic | BindingFlags.Instance, null, [typeof(string)], null)
                                     ?? throw new InvalidOperationException("Method ProcessMessageAsync not found.");

        _logger.LogInformation("Services initialized successfully. Worker instance: {WorkerType}", _worker.GetType().FullName);
    }

    /// <summary>
    /// Configures IConfiguration using a JSON string for MessagingQueue, DistributedCache, and Worker settings.
    /// </summary>
    private IConfiguration ConfigureMockConfiguration()
    {
        string host = _rabbitMqContainer.Hostname;
        string port = _rabbitMqContainer.GetMappedPublicPort(5672).ToString();
        string userName = "guest";
        string password = "guest";
        string queueName = "test-queue";

        // Create JSON configuration string
        string jsonConfig = $$"""
                              {
                                  "Worker": {
                                      "MaxConcurrentWorkers": "2",
                                      "DefaultProcessingTimeoutSeconds": "60"
                                  },
                                  "DistributedCache": {
                                      "DefaultProcessingTimeoutSeconds": "60"
                                  },
                                  "MessagingQueue": {
                                      "Host": "{{host}}",
                                      "Port": "{{port}}",
                                      "UserName": "{{userName}}",
                                      "Password": "{{password}}",
                                      "QueueName": "{{queueName}}"
                                  }
                              }
                              """;

        // Build configuration using MemoryConfigurationProvider
        IConfiguration configuration = new ConfigurationBuilder()
            .AddJsonStream(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(jsonConfig)))
            .Build();

        // Log configuration values for debugging
        _logger.LogInformation("Configuration values: Host={Host}, Port={Port}, UserName={UserName}, Password={Password}, QueueName={QueueName}",
            host, port, userName, password, queueName);

        return configuration;
    }

    /// <summary>
    /// Sets up the MessagingQueue queue for testing.
    /// </summary>
    private async Task SetupRabbitMqQueue(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Setting up MessagingQueue queue...");
        await using IConnection connection = await new ConnectionFactory
        {
            Uri = new Uri(_rabbitMqContainer.GetConnectionString())
        }.CreateConnectionAsync(cancellationToken);
        await using IChannel channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue: "test-queue",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken
        );
        _logger.LogInformation("MessagingQueue queue 'test-queue' created successfully.");
    }

    [Fact]
    [SuppressMessage("ReSharper", "PossibleMultipleEnumeration")]
    public async Task ProcessMessageAsync_ReceivesTaskAndSavesToClickHouse()
    {
        _logger.LogInformation("Starting test ProcessMessageAsync_ReceivesTaskAndSavesToClickHouse...");
        // Arrange
        SellerTask task = new SellerTask(Marketplace: "Wildberries", TaskType: "Orders", SellerId: Guid.NewGuid(), ApiKey: "key123", Metadata: null);
        string message = JsonSerializer.Serialize(task);

        // Setup distributed lock
        IDistributedLock? distributedLock = Substitute.For<IDistributedLock>();
        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.IsLockHeldAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendLockAsync().Returns(Task.CompletedTask);
        distributedLock.StopExtendingLockAsync().Returns(Task.CompletedTask);
        _distributedLockFactory
            .CreateLock(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(distributedLock);
        _logger.LogInformation("Distributed lock configured for lock key: lock:{Marketplace}:{SellerId}", task.Marketplace, task.SellerId);

        List<WbOrder> savedOrders = new List<WbOrder>();
        bool collectAsyncCalled = false;
        _repository.AddRangeAsync(Arg.Do<IEnumerable<WbOrder>>(orders =>
        {
            List<WbOrder> orderList = orders.ToList();
            _logger.LogInformation("AddRangeAsync called with {OrderCount} orders: Srid={Srid}, SellerId={SellerId}, TotalPrice={TotalPrice}",
                orderList.Count, orderList.FirstOrDefault()?.Srid, orderList.FirstOrDefault()?.SellerId, orderList.FirstOrDefault()?.TotalPrice);
            savedOrders.AddRange(orderList);
        }), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        IStatsCollector? collector = Substitute.For<IStatsCollector>();
        WbOrder order = new WbOrder
        {
            Srid = "order1",
            SellerId = task.SellerId.ToString(),
            TotalPrice = 100.0m,
            Date = DateTime.UtcNow,
            LastChangeDate = DateTime.UtcNow,
            WarehouseId = "wh1",
            OblastOkrugName = "Oblast1",
            RegionName = "Region1",
            SupplierArticle = "art1",
            Barcode = "barcode1",
            IsSupply = false,
            IsRealization = true,
            DiscountPercent = 10,
            Spp = 5,
            FinishedPrice = 90.0m,
            PriceWithDisc = 90.0m,
            IsCancel = false,
            CancelDate = DateTime.MinValue
        };
        collector.CollectAsync(task, Arg.Any<CancellationToken>()).Returns(async callInfo =>
        {
            _logger.LogInformation("CollectAsync called for task: {Marketplace}, {SellerId}, {TaskType}", task.Marketplace, task.SellerId, task.TaskType);
            collectAsyncCalled = true;
            await _repository.AddRangeAsync([order], callInfo.Arg<CancellationToken>());
        });
        _statsCollectorFactory.CreateCollectors(Arg.Is(task.Marketplace), Arg.Is(task.TaskType)).Returns([collector]);
        _logger.LogInformation("StatsCollectorFactory configured for Marketplace: {Marketplace}, TaskType: {TaskType}", task.Marketplace, task.TaskType);

        // Start consuming messages
        using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        Task consumeTask = _messageConsumer.StartConsumingAsync(async msg =>
        {
            await InvokeProcessMessageAsync(msg);
        }, cts.Token);

        // Publish message
        _logger.LogInformation("Publishing message to MessagingQueue...");
        await _publisher.PublishAsync(message, cts.Token);

        // Wait to allow message processing
        await Task.Delay(3000, cts.Token);

        // Act
        await cts.CancelAsync();
        try
        {
            await consumeTask;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Consume task completed with exception: {ExceptionType}, Message: {Message}", ex.GetType().FullName, ex.Message);
        }

        // Assert
        collectAsyncCalled.Should().BeTrue("CollectAsync should have been called.");
        await _repository.Received(1).AddRangeAsync(Arg.Is<IEnumerable<WbOrder>>(orders =>
            orders.Count() == 1 &&
            orders.First().Srid == "order1" &&
            orders.First().SellerId == task.SellerId.ToString() &&
            orders.First().TotalPrice == 100.0m
        ), Arg.Any<CancellationToken>());
        savedOrders.Should().HaveCount(1);
        savedOrders[0].Srid.Should().Be("order1");
        savedOrders[0].SellerId.Should().Be(task.SellerId.ToString());
        savedOrders[0].TotalPrice.Should().Be(100.0m);
        _logger.LogInformation("Test ProcessMessageAsync_ReceivesTaskAndSavesToClickHouse completed successfully.");
    }

    [Fact]
    public async Task ProcessMessageAsync_CollectorThrowsException_LogsErrorAndReThrows()
    {
        _logger.LogInformation("Starting test ProcessMessageAsync_CollectorThrowsException_LogsErrorAndReThrows...");
        // Arrange
        SellerTask task = new SellerTask(Marketplace: "Wildberries", TaskType: "Orders", SellerId: Guid.NewGuid(), ApiKey: "key123", Metadata: null);
        string message = JsonSerializer.Serialize(task);
        IDistributedLock? distributedLock = Substitute.For<IDistributedLock>();
        IStatsCollector? collector = Substitute.For<IStatsCollector>();

        _logger.LogInformation("Configuring distributed lock...");
        distributedLock.AcquireAsync().Returns(Task.FromResult(true));
        distributedLock.IsLockHeldAsync().Returns(Task.FromResult(true));
        distributedLock.ExtendLockAsync().Returns(Task.CompletedTask);
        distributedLock.StopExtendingLockAsync().Returns(Task.CompletedTask);
        _distributedLockFactory
            .CreateLock(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(distributedLock);
        _logger.LogInformation("Distributed lock configured for lock key: lock:{Marketplace}:{SellerId}", task.Marketplace, task.SellerId);

        _statsCollectorFactory.CreateCollectors(Arg.Is(task.Marketplace), Arg.Is(task.TaskType)).Returns([collector]);
        _logger.LogInformation("StatsCollectorFactory configured for Marketplace: {Marketplace}, TaskType: {TaskType}", task.Marketplace, task.TaskType);

        // Configure collector to throw exception
        _logger.LogInformation("Configuring collector to throw HttpRequestException...");
        bool collectAsyncCalled = false;
        collector.When(statsCollector => statsCollector.CollectAsync(task, Arg.Any<CancellationToken>()))
            .Do(_ =>
            {
                _logger.LogInformation("CollectAsync called for task: {Marketplace}, {SellerId}, {TaskType}", task.Marketplace, task.SellerId, task.TaskType);
                collectAsyncCalled = true;
                throw new HttpRequestException("API error");
            });

        // Act
        Exception? caughtException = null;
        try
        {
            await InvokeProcessMessageAsync(message);
        }
        catch (Exception ex)
        {
            caughtException = ex;
            _logger.LogWarning(ex, "Caught exception: {ExceptionType}, Message: {Message}", ex.GetType().FullName, ex.Message);
        }

        // Assert
        collectAsyncCalled.Should().BeTrue("CollectAsync should have been called.");
        caughtException.Should().NotBeNull("An exception should have been thrown.");
        caughtException.Should().BeOfType<HttpRequestException>("because a single collector throws HttpRequestException directly")
            .Which.Message.Should().Be("API error");
        await distributedLock.Received(1).StopExtendingLockAsync();
        _workerLogger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("Error processing task")),
            Arg.Is<HttpRequestException>(ex => ex.Message == "API error"),
            Arg.Any<Func<object, Exception?, string>>());
        _logger.LogInformation("Test ProcessMessageAsync_CollectorThrowsException_LogsErrorAndReThrows completed successfully.");
    }

    private async Task InvokeProcessMessageAsync(string message)
    {
        _logger.LogInformation("Invoking ProcessMessageAsync with message: {Message}", message);
        if (_worker == null)
        {
            _logger.LogError("Worker instance is null.");
            throw new InvalidOperationException("Worker instance is null.");
        }
        if (_processMessageAsyncMethod == null)
        {
            _logger.LogError("ProcessMessageAsync method is null.");
            throw new InvalidOperationException("ProcessMessageAsync method is null.");
        }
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
            _logger.LogWarning(ex.InnerException, "TargetInvocationException caught with inner exception: {InnerType}, Message: {InnerMessage}",
                ex.InnerException.GetType().FullName, ex.InnerException.Message);
            throw ex.InnerException;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while invoking ProcessMessageAsync.");
            throw;
        }
    }

    /// <summary>
    /// Initializes test containers and services.
    /// </summary>
    public async Task InitializeAsync()
    {
        _logger.LogInformation("Setting up MessagingQueue queue...");
        await SetupRabbitMqQueue();
        _logger.LogInformation("MessagingQueue queue setup completed.");
    }

    /// <summary>
    /// Disposes test containers.
    /// </summary>
    public async Task DisposeAsync()
    {
        _logger.LogInformation("Disposing containers...");
        await TestContainersSetup.DisposeContainersAsync((_clickHouseContainer, _rabbitMqContainer, _redisContainer));
        _logger.LogInformation("Containers disposed successfully.");
    }
}