using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

/// <summary>
/// Creates distributed lock instances for specific lock keys.
/// </summary>
public class DistributedLockFactory(ICache cache, ILogger<DistributedLock> logger) : IDistributedLockFactory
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
        return new DistributedLock(
            lockKey, 
            lockTimeout,
            extendInterval,
            cache, 
            logger);
    }
}