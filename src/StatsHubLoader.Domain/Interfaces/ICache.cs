using Microsoft.Extensions.Caching.Distributed;

namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
///     Defines a cache for storing and retrieving data.
/// </summary>
public interface ICache
{
    /// <summary>
    ///     Sets a value in the cache with specified cache options.
    /// </summary>
    /// <param name="key">The key to set.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="options">The cache entry options, if any (e.g., expiration, priority).</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if successful.</returns>
    Task<bool> SetAsync<T>(string key, T value, DistributedCacheEntryOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets a value from the cache.
    /// </summary>
    /// <param name="key">The key to retrieve.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning the value associated with the key, or null if not found.</returns>
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Checks if a key exists in the cache.
    /// </summary>
    /// <param name="key">The key to check.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if the key exists.</returns>
    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Removes a key from the cache.
    /// </summary>
    /// <param name="key">The key to remove.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if successful.</returns>
    Task<bool> RemoveAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Removes all keys matching the specified pattern from the cache.
    /// </summary>
    /// <param name="pattern">The pattern to match keys (e.g., "wb:orders:*").</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if successful.</returns>
    Task<bool> RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default);
}