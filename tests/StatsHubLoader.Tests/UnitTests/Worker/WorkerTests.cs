using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Tests.Infrastructure;
using StatsHubLoader.Worker;
using Xunit;
using SWorker = StatsHubLoader.Worker.Worker;

namespace StatsHubLoader.Tests.UnitTests.Worker
{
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
            IRateLimiterProvider? rateLimiterProvider = Substitute.For<IRateLimiterProvider>();
            IRateLimiterProviderFactory rateLimiterProviderFactory = Substitute.For<IRateLimiterProviderFactory>();
            rateLimiterProviderFactory.CreateProvider().Returns(rateLimiterProvider);

            // Scoped provider внутри CreateScope()
            IServiceProvider? scopedProvider = Substitute.For<IServiceProvider>();
            scopedProvider.GetService(typeof(IStatsCollectorFactory)).Returns(_statsCollectorFactory);

            // Scope, тоже реализует IAsyncDisposable
            IServiceScope? scope = Substitute.For<IServiceScope, IAsyncDisposable>();
            scope.ServiceProvider.Returns(scopedProvider);
            ((IAsyncDisposable)scope).DisposeAsync().Returns(ValueTask.CompletedTask);

            // Подменяем фабрику scope’ов
            IServiceScopeFactory? scopeFactory = Substitute.For<IServiceScopeFactory>();
            scopeFactory.CreateScope().Returns(scope);

            // Основной provider
            IServiceProvider serviceProvider = Substitute.For<IServiceProvider>();
            serviceProvider.GetService(typeof(IServiceScopeFactory)).Returns(scopeFactory);
            serviceProvider.GetService(typeof(IStatsCollectorFactory)).Returns(_statsCollectorFactory);
            serviceProvider.GetRequiredService<IServiceScopeFactory>().Returns(scopeFactory);
            serviceProvider.GetRequiredService<IStatsCollectorFactory>().Returns(_statsCollectorFactory);

            _worker = new SWorker(
                CreateMockConfiguration(),
                serviceProvider,
                Substitute.For<IMessageConsumer>(),
                _distributedLockFactory,
                rateLimiterProviderFactory,
                _logger
            );

            _processMessageAsyncMethod = typeof(SWorker)
                .GetMethod("ProcessMessageAsync", BindingFlags.NonPublic | BindingFlags.Instance)
                ?? throw new InvalidOperationException("Method ProcessMessageAsync not found.");
        }

        private static WorkerConfiguration CreateMockConfiguration()
        {
            Dictionary<string, string?> settings = new Dictionary<string, string?>
            {
                ["Worker:MaxConcurrentWorkers"] = "2",
                ["Worker:SellerProcessingTimeoutSeconds"] = "1800",
                ["Worker:BasicLockIntervalInSecond"] = "60",
                ["Worker:LockExtensionIntervalInSeconds"] = "30"
            };
            return new WorkerConfiguration(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        }

        private Task InvokeProcessMessageAsync(string messageJson)
            => (Task)_processMessageAsyncMethod.Invoke(_worker, [messageJson])!;

        [Fact]
        public async Task ProcessMessageAsync_AllCollectorsSucceed_LogsSuccess()
        {
            SellerTask task = new SellerTask("Wildberries", "Orders", Guid.NewGuid(), "key", null);
            string json = JsonSerializer.Serialize(task);
            IDistributedLock? distributedLock = Substitute.For<IDistributedLock>();
            TestCollector1 c1 = new TestCollector1();
            TestCollector2 c2 = new TestCollector2();

            _distributedLockFactory
                .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60))
                .Returns(distributedLock);
            distributedLock.AcquireAsync().Returns(true);
            distributedLock.ExtendAsync().Returns(Task.CompletedTask);
            distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);

            _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType)
                .Returns([c1, c2]);

            await InvokeProcessMessageAsync(json);

            await distributedLock.Received().DisposeAsync();

            _logger.Received(1).Log(LogLevel.Information, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("Successfully processed collector TestCollector1") == true),
                null, Arg.Any<Func<object, Exception?, string>>());

            _logger.Received(1).Log(LogLevel.Information, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("Successfully processed collector TestCollector2") == true),
                null, Arg.Any<Func<object, Exception?, string>>());

            _logger.Received(1).Log(LogLevel.Information, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("2 of 2 collectors succeeded") == true),
                null, Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task ProcessMessageAsync_SomeCollectorsFail_LogsErrorsAndContinues()
        {
            SellerTask task = new SellerTask("Wildberries", "Orders", Guid.NewGuid(), "key", null);
            string json = JsonSerializer.Serialize(task);
            IDistributedLock? distributedLock = Substitute.For<IDistributedLock>();
            TestCollector1 c1 = new TestCollector1();
            TestCollector2 c2 = new TestCollector2(true, new InvalidOperationException("TestCollector2 failed"));

            _distributedLockFactory
                .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60))
                .Returns(distributedLock);
            distributedLock.AcquireAsync().Returns(true);
            distributedLock.ExtendAsync().Returns(Task.CompletedTask);
            distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);

            _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType)
                .Returns([c1, c2]);

            await InvokeProcessMessageAsync(json);

            await distributedLock.Received().DisposeAsync();

            _logger.Received(1).Log(LogLevel.Information, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("Successfully processed collector TestCollector1") == true),
                null, Arg.Any<Func<object, Exception?, string>>());

            _logger.Received(1).Log(LogLevel.Error, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("Error processing collector TestCollector2") == true),
                Arg.Is<InvalidOperationException>(e => e.Message == "TestCollector2 failed"),
                Arg.Any<Func<object, Exception?, string>>());

            _logger.Received(1).Log(LogLevel.Warning, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("1 of 2 collectors succeeded") == true
                                    && o.ToString()!.Contains("TestCollector2 (TestCollector2 failed)") == true),
                null, Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task ProcessMessageAsync_AllCollectorsFail_LogsAllErrors()
        {
            SellerTask task = new SellerTask("Wildberries", "Orders", Guid.NewGuid(), "key", null);
            string json = JsonSerializer.Serialize(task);
            IDistributedLock? distributedLock = Substitute.For<IDistributedLock>();
            TestCollector1 c1 = new TestCollector1(true, new InvalidOperationException("TestCollector1 failed"));
            TestCollector2 c2 = new TestCollector2(true, new InvalidOperationException("TestCollector2 failed"));

            _distributedLockFactory
                .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60))
                .Returns(distributedLock);
            distributedLock.AcquireAsync().Returns(true);
            distributedLock.ExtendAsync().Returns(Task.CompletedTask);
            distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);

            _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType)
                .Returns([c1, c2]);

            await InvokeProcessMessageAsync(json);

            await distributedLock.Received().DisposeAsync();

            _logger.Received(1).Log(LogLevel.Error, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("Error processing collector TestCollector1") == true),
                Arg.Is<InvalidOperationException>(e => e.Message == "TestCollector1 failed"),
                Arg.Any<Func<object, Exception?, string>>());

            _logger.Received(1).Log(LogLevel.Error, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("Error processing collector TestCollector2") == true),
                Arg.Is<InvalidOperationException>(e => e.Message == "TestCollector2 failed"),
                Arg.Any<Func<object, Exception?, string>>());

            _logger.Received(1).Log(LogLevel.Warning, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("0 of 2 collectors succeeded") == true
                                    && o.ToString()!.Contains("TestCollector1 (TestCollector1 failed)") == true
                                    && o.ToString()!.Contains("TestCollector2 (TestCollector2 failed)") == true),
                null, Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task ProcessMessageAsync_NoCollectors_ThrowsAndLogsError()
        {
            SellerTask task = new SellerTask("Wildberries", "Orders", Guid.NewGuid(), "key", null);
            string json = JsonSerializer.Serialize(task);
            IDistributedLock? distributedLock = Substitute.For<IDistributedLock>();

            _distributedLockFactory
                .CreateLock($"lock:{task.Marketplace}:{task.SellerId}", TimeSpan.FromSeconds(60))
                .Returns(distributedLock);
            distributedLock.AcquireAsync().Returns(true);
            distributedLock.ExtendAsync().Returns(Task.CompletedTask);
            distributedLock.DisposeAsync().Returns(ValueTask.CompletedTask);

            _statsCollectorFactory.CreateCollectors(task.Marketplace, task.TaskType)
                .Returns([]);

            await Assert.ThrowsAsync<InvalidOperationException>(() => InvokeProcessMessageAsync(json));

            _logger.Received(1).Log(LogLevel.Error, Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("No collectors found for Marketplace") == true),
                null, Arg.Any<Func<object, Exception?, string>>());
        }
    }
}
