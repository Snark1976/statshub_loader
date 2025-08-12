namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
///     Represents a distributed lock that can be acquired, extended, and released.
/// </summary>
public interface IDistributedLock : IAsyncDisposable, IDisposable
{
    /// <summary>
    ///     Attempts to acquire the lock.
    /// </summary>
    /// <returns>True if the lock was acquired; otherwise, false.</returns>
    Task<bool> AcquireAsync();

    /// <summary>
    ///     Extends the lock's expiration time.
    /// </summary>
    Task ExtendAsync();

    /// <summary>
    ///     Releases the lock.
    /// </summary>
    Task ReleaseAsync();
}