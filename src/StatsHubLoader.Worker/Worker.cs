using System.Text.Json;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Worker;

/// <summary>
/// Background service that consumes seller processing tasks from a message queue
/// and executes them in parallel with distributed locking and rate limiting.
/// </summary>
public class Worker(
    WorkerConfiguration configuration,
    IServiceProvider serviceProvider,
    IMessageConsumer messageConsumer,
    IDistributedLockFactory distributedLockFactory,
    IRateLimiterProviderFactory rateLimiterProviderFactory,
    ILogger<Worker> logger
) : BackgroundService
{
    private readonly SemaphoreSlim _semaphore = new(configuration.MaxConcurrentWorkers);

    /// <summary>
    /// Executes the background service, consuming messages from the queue with concurrency limits.
    /// </summary>
    /// <param name="stoppingToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Worker started.");

        await messageConsumer.StartConsumingAsync(async message =>
        {
            await _semaphore.WaitAsync(stoppingToken);
            try
            {
                await ProcessMessageAsync(message);
            }
            finally
            {
                _semaphore.Release();
            }
        }, stoppingToken);

        logger.LogInformation("Worker stopped.");
    }

    /// <summary>
    /// Stops the worker service gracefully.
    /// </summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Worker stopping...");
        await base.StopAsync(cancellationToken);
    }

    /// <summary>
    /// Disposes of the worker resources.
    /// </summary>
    public override void Dispose()
    {
        _semaphore.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Processes a single message from the message queue.
    /// </summary>
    /// <param name="message">The message to process.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async Task ProcessMessageAsync(string message)
    {
        logger.LogInformation("Processing message: {Message}", message);

        SellerTask? sellerTask = DeserializeMessage(message);
        if (sellerTask == null)
            return;

        await ProcessSellerTaskAsync(sellerTask);
    }

    /// <summary>
    /// Deserializes a message into a <see cref="SellerTask" /> object.
    /// </summary>
    /// <param name="message">The message to deserialize.</param>
    /// <returns>The deserialized <see cref="SellerTask" />, or null if deserialization fails.</returns>
    private SellerTask? DeserializeMessage(string message)
    {
        try
        {
            SellerTask? sellerTask = JsonSerializer.Deserialize<SellerTask>(message);
            if (sellerTask == null) logger.LogError("Deserialized SellerTask is null. Message: {Message}", message);
            return sellerTask;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Invalid JSON format in message: {Message}", message);
            return null;
        }
    }

    /// <summary>
    /// Processes a <see cref="SellerTask" /> with distributed locking and collector execution.
    /// </summary>
    /// <param name="sellerTask">The task to process.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async Task ProcessSellerTaskAsync(SellerTask sellerTask)
    {
        await using AsyncServiceScope scope = serviceProvider.CreateAsyncScope();
        using CancellationTokenSource cts = new(configuration.SellerProcessingTimeout);
        await using IDistributedLock distributedLock = distributedLockFactory.CreateLock(
            $"lock:{sellerTask.Marketplace}:{sellerTask.SellerId}",
            configuration.BasicLockInterval
        );

        try
        {
            if (!await distributedLock.AcquireAsync())
            {
                logger.LogWarning("Task already in progress: {Marketplace}, {SellerId}, {TaskType}",
                    sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType);
                return;
            }

            Task extendTask = ExtendLockPeriodicallyAsync(distributedLock, cts.Token);

            IRateLimiterProvider limiterProvider = rateLimiterProviderFactory.CreateProvider();

            IStatsCollector[] collectors = GetCollectors(sellerTask, scope);

            Task<CollectorTaskResult>[] tasks = collectors
                .Select(collector => ExecuteCollectorAsync(sellerTask, collector, limiterProvider, cts.Token)).ToArray();

            CollectorTaskResult[] results = await Task.WhenAll(tasks);

            LogCollectorResults(sellerTask, collectors.Length, results);

            await cts.CancelAsync();
            await extendTask;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing seller task for {Marketplace}, {SellerId}, {TaskType}",
                sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType);
            throw; // Re-throw to trigger nack in RabbitMQ
        }
    }

    /// <summary>
    /// Executes a single collector and returns its result.
    /// </summary>
    /// <param name="sellerTask">The task containing marketplace and task type information.</param>
    /// <param name="collector">The collector to execute.</param>
    /// <param name="limiterProvider">The rate limiter provider for API requests.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that returns the execution result for the collector.</returns>
    private async Task<CollectorTaskResult> ExecuteCollectorAsync(
        SellerTask sellerTask,
        IStatsCollector collector,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        string collectorName = collector.GetType().Name;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await collector.CollectAsync(sellerTask, limiterProvider, cancellationToken);
            logger.LogInformation("Successfully processed collector {CollectorName} for task: {Marketplace}, {SellerId}, {TaskType}",
                collectorName, sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType);
            return new CollectorTaskResult(collectorName, true, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing collector {CollectorName} for task: {Marketplace}, {SellerId}, {TaskType}",
                collectorName, sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType);
            return new CollectorTaskResult(collectorName, false, ex);
        }
    }

    /// <summary>
    /// Logs the overall results of collector execution for a task.
    /// </summary>
    /// <param name="sellerTask">The task containing marketplace and task type information.</param>
    /// <param name="totalCount">The total number of collectors executed.</param>
    /// <param name="results">The array of execution results for each collector.</param>
    private void LogCollectorResults(
        SellerTask sellerTask,
        int totalCount,
        CollectorTaskResult[] results)
    {
        int successfulCount = results.Count(r => r.Success);
        string[] failedCollectors = results
            .Where(r => !r.Success)
            .Select(r => $"{r.CollectorName} ({r.Exception?.Message ?? "Unknown error"})")
            .ToArray();

        if (failedCollectors.Length != 0)
            logger.LogWarning("Task processing completed for {Marketplace}, {SellerId}, {TaskType}. " +
                              "{SuccessfulCount} of {TotalCount} collectors succeeded. Failed collectors: {FailedCollectors}",
                sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType,
                successfulCount, totalCount,
                string.Join(", ", failedCollectors));
        else
            logger.LogInformation("Task processing completed for {Marketplace}, {SellerId}, {TaskType}. " +
                                  "{SuccessfulCount} of {TotalCount} collectors succeeded.",
                sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType,
                successfulCount, totalCount);
    }

    /// <summary>
    /// Retrieves collectors for a given task from the factory.
    /// </summary>
    /// <param name="sellerTask">The task containing marketplace and task type information.</param>
    /// <param name="scope"></param>
    /// <returns>An array of collectors.</returns>
    /// <exception cref="NotSupportedException">Thrown when the task type is not supported.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no collectors are found.</exception>
    private IStatsCollector[] GetCollectors(SellerTask sellerTask, IServiceScope scope)
    {
        try
        {
            IStatsCollectorFactory factory = scope.ServiceProvider.GetRequiredService<IStatsCollectorFactory>();
            IStatsCollector[] collectors = factory.CreateCollectors(sellerTask.Marketplace, sellerTask.TaskType);
            if (collectors.Length > 0)
                return collectors;
        }
        catch (NotSupportedException ex)
        {
            logger.LogError(ex, "Unsupported task type: {Marketplace}, {TaskType}", sellerTask.Marketplace, sellerTask.TaskType);
            throw;
        }

        logger.LogError("No collectors found for Marketplace: {Marketplace}, TaskType: {TaskType}", sellerTask.Marketplace, sellerTask.TaskType);
        throw new InvalidOperationException($"No collectors found for Marketplace: {sellerTask.Marketplace}, TaskType: {sellerTask.TaskType}");
    }

    /// <summary>
    /// Periodically extends the distributed lock while the task is being processed.
    /// </summary>
    /// <param name="distributedLock">The distributed lock to extend.</param>
    /// <param name="token">The cancellation token to monitor.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async Task ExtendLockPeriodicallyAsync(IDistributedLock distributedLock, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(configuration.LockExtensionInterval, token);
                await distributedLock.ExtendAsync();
            }
        }
        catch (TaskCanceledException)
        {
            // Graceful cancellation
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during lock extension.");
        }
    }

    /// <summary>
    /// Represents the result of a single collector task execution.
    /// </summary>
    /// <param name="CollectorName">The name of the collector.</param>
    /// <param name="Success">Indicates whether the collector executed successfully.</param>
    /// <param name="Exception">The exception thrown during execution, if any.</param>
    private record CollectorTaskResult(string CollectorName, bool Success, Exception? Exception);
}