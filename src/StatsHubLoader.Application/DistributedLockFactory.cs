using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

/// <summary>
///     Creates distributed lock instances for specific lock keys.
/// </summary>
public class DistributedLockFactory(ICache cache, ILogger<DistributedLock> logger) : IDistributedLockFactory
{
    /// <inheritdoc />
    public IDistributedLock CreateLock(string lockKey, TimeSpan lockTimeout)
    {
        ArgumentNullException.ThrowIfNull(lockKey);
        return new DistributedLock(lockKey, lockTimeout, cache, logger);
    }
}