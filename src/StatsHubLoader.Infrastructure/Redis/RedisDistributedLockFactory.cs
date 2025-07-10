using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Redis;

/// <summary>
/// Creates distributed lock instances for specific lock keys.
/// </summary>
public class RedisDistributedLockFactory(ICache cache, ILogger<DistributedLockViaRedis> logger) : IDistributedLockFactory
{

    /// <summary>
    /// Creates a distributed lock instance for the specified lock key.
    /// </summary>
    /// <param name="lockKey">The key identifying the lock.</param>
    /// <param name="lockTimeout">The duration for which the lock is extended.</param>
    /// <param name="extendInterval">The interval at which to extend the lock.</param>
    /// <returns>An instance of <see cref="IDistributedLock"/>.</returns>
    public IDistributedLock CreateLock(string lockKey, TimeSpan lockTimeout, TimeSpan extendInterval)
    {
        ArgumentNullException.ThrowIfNull(lockKey);
        return new DistributedLockViaRedis(
            lockKey, 
            lockTimeout,
            extendInterval,
            cache, 
            logger);
    }
}