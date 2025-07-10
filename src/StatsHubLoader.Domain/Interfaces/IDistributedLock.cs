namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
/// Defines a distributed lock mechanism for a specific lock key.
/// </summary>
public interface IDistributedLock : IAsyncDisposable
{
    /// <summary>
    /// Attempts to acquire the lock.
    /// </summary>
    /// <returns>True if the lock was acquired, false otherwise.</returns>
    Task<bool> AcquireAsync();

    /// <summary>
    /// Checks if the lock is still held.
    /// </summary>
    /// <returns>True if the lock is held, false otherwise.</returns>
    Task<bool> IsLockHeldAsync();

    /// <summary>
    /// Extends the lock periodically until stopped.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task ExtendLockAsync();

    /// <summary>
    /// Stops the lock extension process and releases the lock.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task StopExtendingLockAsync();
}