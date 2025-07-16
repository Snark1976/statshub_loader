using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

/// <summary>
/// Implements a distributed lock using DistributedCache for a specific lock key.
/// </summary>
public class DistributedLock(
    string lockKey, 
    TimeSpan lockTimeout,
    TimeSpan extendInterval,
    ICache cache, 
    ILogger<DistributedLock> logger
    ) : IDistributedLock
{
    private readonly string _lockValue = Guid.NewGuid().ToString();
    private readonly CancellationTokenSource _cts = new();
    private bool _disposed;
    private readonly DistributedCacheEntryOptions _cacheTimeOut = new() { AbsoluteExpirationRelativeToNow = lockTimeout };

    /// <summary>
    /// Attempts to acquire the lock.
    /// </summary>
    /// <returns>True if the lock was acquired, false otherwise.</returns>
    public async Task<bool> AcquireAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(DistributedLock));

        bool acquired = await cache.SetAsync(lockKey, _lockValue, _cacheTimeOut);
        if (acquired)
        {
            logger.LogInformation("Lock acquired for key: {LockKey}", lockKey);
        }
        else
        {
            logger.LogWarning("Failed to acquire lock for key: {LockKey}", lockKey);
        }

        return acquired;
    }

    /// <summary>
    /// Checks if the lock is still held.
    /// </summary>
    /// <returns>True if the lock is held, false otherwise.</returns>
    public async Task<bool> IsLockHeldAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(DistributedLock));

        string? currentValue = await cache.GetAsync<string>(lockKey);
        return currentValue == _lockValue;
    }

    /// <summary>
    /// Extends the lock periodically until stopped.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task ExtendLockAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(DistributedLock));

        try
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                await Task.Delay(extendInterval, _cts.Token);
                if (await IsLockHeldAsync())
                {
                    bool extended = await cache.SetAsync(lockKey, _lockValue, _cacheTimeOut);
                    if (extended)
                    {
                        logger.LogInformation("Lock extended for key: {LockKey}", lockKey);
                    }
                    else
                    {
                        logger.LogWarning("Failed to extend lock for key: {LockKey}", lockKey);
                    }
                }
                else
                {
                    logger.LogWarning("Lock no longer held for key: {LockKey}", lockKey);
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Lock extension stopped for key: {LockKey}", lockKey);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error extending lock for key: {LockKey}", lockKey);
            throw;
        }
    }

    /// <summary>
    /// Stops the lock extension process and releases the lock.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task StopExtendingLockAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(DistributedLock));

        try
        {
            await _cts.CancelAsync();
            if (await IsLockHeldAsync())
            {
                await cache.RemoveAsync(lockKey);
                logger.LogInformation("Lock released for key: {LockKey}", lockKey);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error stopping lock extension for key: {LockKey}", lockKey);
            throw;
        }
    }

    /// <summary>
    /// Disposes of the distributed lock resources asynchronously.
    /// </summary>
    /// <returns>A ValueTask representing the asynchronous operation.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            await StopExtendingLockAsync();
            _cts.Dispose();
            logger.LogInformation("Distributed lock disposed for key: {LockKey}", lockKey);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error disposing distributed lock for key: {LockKey}", lockKey);
        }
    }

    /// <summary>
    /// Disposes of the distributed lock resources synchronously.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        try
        {
            Task.Run(async () => await DisposeAsync()).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during synchronous disposal for key: {LockKey}", lockKey);
        }
    }
}