namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
/// Defines a cache for storing and retrieving data.
/// </summary>
public interface ICache
{
    /// <summary>
    /// Sets a value in the cache with an optional expiration time.
    /// </summary>
    /// <param name="key">The key to set.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="expiry">The expiration time, if any.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task<bool> SetAsync<T>(string key, T value, TimeSpan? expiry = null);

    /// <summary>
    /// Gets a value from the cache.
    /// </summary>
    /// <param name="key">The key to retrieve.</param>
    /// <returns>The value associated with the key, or null if not found.</returns>
    Task<T?> GetAsync<T>(string key);

    /// <summary>
    /// Removes a key from the cache.
    /// </summary>
    /// <param name="key">The key to remove.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task<bool> RemoveAsync(string key);
}