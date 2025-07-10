using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Infrastructure;
using System.Text.Json;
using StatsHubLoader.Application;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Worker;

/// <summary>
/// A background service that processes messages from a message queue, coordinating task execution with distributed locking.
/// </summary>
public class Worker(
    WorkerConfiguration configuration,
    IMessageConsumer messageConsumer,
    IStatsCollectorFactory statsCollectorFactory,
    IDistributedLockFactory distributedLockFactory,
    ILogger<Worker> logger
    ) : BackgroundService
{
    private readonly SemaphoreSlim _semaphore = new(configuration.MaxConcurrentWorkers);
    private readonly TimeSpan _lockTimeout = TimeSpan.FromSeconds(configuration.DefaultProcessingTimeoutSeconds);
    private readonly TimeSpan _extendInterval = TimeSpan.FromSeconds(30);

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
    /// Processes a single message from the queue.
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
    /// Deserializes a message into a <see cref="SellerTask"/> object.
    /// </summary>
    /// <param name="message">The message to deserialize.</param>
    /// <returns>The deserialized <see cref="SellerTask"/>, or null if deserialization fails.</returns>
    private SellerTask? DeserializeMessage(string message)
    {
        try
        {
            SellerTask? sellerTask = JsonSerializer.Deserialize<SellerTask>(message);
            if (sellerTask == null)
            {
                logger.LogError("Failed to deserialize message: {Message}", message);
            }
            return sellerTask;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Invalid JSON format in message: {Message}", message);
            return null;
        }
    }

    /// <summary>
    /// Processes a <see cref="SellerTask"/> with distributed locking and collector execution.
    /// </summary>
    /// <param name="sellerTask">The task to process.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="Exception">Thrown when an error occurs during processing, to requeue the message.</exception>
    private async Task ProcessSellerTaskAsync(SellerTask sellerTask)
    {
        string lockKey = GetLockKey(sellerTask);
        await using IDistributedLock distributedLock = distributedLockFactory.CreateLock(lockKey, _lockTimeout, _extendInterval);

        if (!await distributedLock.AcquireAsync())
        {
            logger.LogWarning("Task already being processed: {Marketplace}, {SellerId}, {TaskType}",
                sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType);
            return;
        }

        Task lockExtensionTask = distributedLock.ExtendLockAsync();

        try
        {
            await ExecuteCollectorsAsync(sellerTask, distributedLock);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing collectors for task: {Marketplace}, {SellerId}, {TaskType}",
                sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType);
            throw;
        }
        finally
        {
            await distributedLock.StopExtendingLockAsync();
            try
            {
                await lockExtensionTask;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error completing lock extension task for key: {LockKey}", lockKey);
            }
        }
    }

    private static string GetLockKey(SellerTask sellerTask) => $"lock:{sellerTask.Marketplace}:{sellerTask.SellerId}";

    /// <summary>
    /// Executes collectors for a given <see cref="SellerTask"/> in parallel, ensuring the lock is still held.
    /// </summary>
    /// <param name="sellerTask">The task containing marketplace and task type information.</param>
    /// <param name="distributedLock">The distributed lock instance.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="Exception">Thrown when a collector fails, to requeue the message.</exception>
    private async Task ExecuteCollectorsAsync(SellerTask sellerTask, IDistributedLock distributedLock)
    {
        if (!await distributedLock.IsLockHeldAsync())
        {
            string lockKey = GetLockKey(sellerTask);
            logger.LogError("Lock lost before processing for key: {LockKey}", lockKey);
            return;
        }

        IStatsCollector[] collectors;
        try
        {
            collectors = statsCollectorFactory.CreateCollectors(sellerTask.Marketplace, sellerTask.TaskType);
        }
        catch (NotSupportedException ex)
        {
            logger.LogError(ex, "Unsupported task: {Marketplace}, {TaskType}", sellerTask.Marketplace, sellerTask.TaskType);
            return;
        }

        if (collectors.Length == 0)
        {
            logger.LogError("No collectors found for Marketplace: {Marketplace}, TaskType: {TaskType}",
                sellerTask.Marketplace, sellerTask.TaskType);
            return;
        }

        Task[] tasks = collectors.Select(async collector =>
        {
            try
            {
                await collector.CollectAsync(sellerTask);
                logger.LogInformation("Successfully processed task: {Marketplace}, {SellerId}, {TaskType}",
                    sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error processing task: {Marketplace}, {SellerId}, {TaskType}",
                    sellerTask.Marketplace, sellerTask.SellerId, sellerTask.TaskType);
                throw;
            }
        }).ToArray();

        await Task.WhenAll(tasks);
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
}