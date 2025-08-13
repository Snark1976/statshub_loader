using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

/// <summary>
/// Represents a distributed lock based on a cache entry.
/// </summary>
public class DistributedLock(
    string lockKey,
    TimeSpan lockTimeout,
    ICache cache,
    ILogger<DistributedLock> logger
) : IDistributedLock
{
    private readonly DistributedCacheEntryOptions _cacheOptions = new() { AbsoluteExpirationRelativeToNow = lockTimeout };
    private readonly string _lockValue = Guid.NewGuid().ToString();
    private bool _disposed;

    /// <inheritdoc />
    public async Task<bool> AcquireAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(DistributedLock));

        bool acquired = await cache.SetAsync(lockKey, _lockValue, _cacheOptions);
        logger.LogInformation("Lock {Status} for key: {LockKey}", acquired ? "acquired" : "already held", lockKey);

        return acquired;
    }

    /// <inheritdocYe />
    public async Task ExtendAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(DistributedLock));
        await cache.SetAsync(lockKey, _lockValue, _cacheOptions);
        logger.LogInformation("Lock extended for key: {LockKey}", lockKey);
    }

    /// <inheritdoc />
    public async Task ReleaseAsync()
    {
        if (_disposed) return;

        try
        {
            await cache.RemoveAsync(lockKey);
            logger.LogInformation("Lock released for key: {LockKey}", lockKey);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to release lock for key: {LockKey}", lockKey);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            await ReleaseAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error during lock disposal for key: {LockKey}", lockKey);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        DisposeAsync().GetAwaiter().GetResult();
    }
}