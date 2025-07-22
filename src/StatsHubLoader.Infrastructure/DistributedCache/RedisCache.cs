using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.DistributedCache;

/// <summary>
/// Implementation of ICache using StackExchange.Redis for caching operations.
/// </summary>
public class RedisCache : ICache
{
    private readonly IConnectionMultiplexer _connection;
    private readonly IDatabase _database;
    private readonly ILogger<RedisCache> _logger;

    /// <summary>
    /// Implementation of ICache using StackExchange.Redis for caching operations.
    /// </summary>
    public RedisCache(RedisConnectionFactory factory, ILogger<RedisCache> logger)
    {
        _logger = logger;
        _connection = factory.GetConnection();
        _database = _connection.GetDatabase();
    }

    /// <summary>
    /// Sets a value in the cache with specified cache options.
    /// </summary>
    /// <param name="key">The key to set.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="options">The cache entry options, if any (e.g., expiration, priority).</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if successful.</returns>
    public async Task<bool> SetAsync<T>(string key, T value, DistributedCacheEntryOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(key))
        {
            _logger.LogWarning("Attempted to set cache with null or empty key");
            return false;
        }
        if (value == null)
        {
            _logger.LogWarning("Attempted to set cache with null value for key {Key}", key);
            return false;
        }

        try
        {
            string serializedValue = JsonSerializer.Serialize(value);
            TimeSpan? expiry = options?.AbsoluteExpirationRelativeToNow ?? options?.SlidingExpiration;
            bool success = await _database.StringSetAsync(key, serializedValue, expiry).WaitAsync(cancellationToken);
            if (success)
            {
                _logger.LogDebug("Cached value for key {Key} with expiry {Expiry}", key, expiry?.ToString() ?? "none");
            }
            else
            {
                _logger.LogWarning("Failed to cache value for key {Key}", key);
            }
            return success;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Operation to set cache for key {Key} was canceled", key);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to set cache for key {Key}", key);
            return false;
        }
    }

    /// <summary>
    /// Gets a value from the cache.
    /// </summary>
    /// <param name="key">The key to retrieve.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning the value associated with the key, or null if not found.</returns>
    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(key))
        {
            _logger.LogWarning("Attempted to get cache with null or empty key");
            return default;
        }

        try
        {
            RedisValue value = await _database.StringGetAsync(key).WaitAsync(cancellationToken);
            if (value.IsNull)
            {
                _logger.LogDebug("DistributedCache miss for key {Key}", key);
                return default;
            }

            T? deserializedValue = JsonSerializer.Deserialize<T>(value.ToString());
            _logger.LogDebug("DistributedCache hit for key {Key}", key);
            return deserializedValue;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Operation to get cache for key {Key} was canceled", key);
            return default;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get cache for key {Key}", key);
            return default;
        }
    }

    /// <summary>
    /// Checks if a key exists in the cache.
    /// </summary>
    /// <param name="key">The key to check.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if the key exists.</returns>
    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(key))
        {
            _logger.LogWarning("Attempted to check existence with null or empty key");
            return false;
        }

        try
        {
            bool exists = await _database.KeyExistsAsync(key).WaitAsync(cancellationToken);
            _logger.LogDebug("Key {Key} exists: {Exists}", key, exists);
            return exists;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Operation to check existence for key {Key} was canceled", key);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to check existence for key {Key}", key);
            return false;
        }
    }

    /// <summary>
    /// Removes a key from the cache.
    /// </summary>
    /// <param name="key">The key to remove.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if successful.</returns>
    [SuppressMessage("Usage", "CA2254:Template should be a static expression")]
    public async Task<bool> RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(key))
        {
            _logger.LogWarning("Attempted to remove cache with null or empty key");
            return false;
        }

        try
        {
            bool success = await _database.KeyDeleteAsync(key).WaitAsync(cancellationToken);
            _logger.LogDebug(success ? "Removed key {Key} from cache" : "Key {Key} not found in cache for removal", key);
            return success;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Operation to remove key {Key} from cache was canceled", key);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove key {Key} from cache", key);
            return false;
        }
    }

    /// <summary>
    /// Removes all keys matching the specified pattern from the cache using SCAN.
    /// </summary>
    /// <param name="pattern">The pattern to match keys (e.g., "wb:orders:*").</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if any keys were removed.</returns>
    public async Task<bool> RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            _logger.LogWarning("Attempted to remove keys with null or empty pattern");
            return false;
        }

        try
        {
            IServer[] servers = _connection.GetEndPoints().Select(endpoint => _connection.GetServer(endpoint)).ToArray();
            int totalRemoved = 0;

            foreach (IServer server in servers)
            {
                const int pageSize = 250;
                int iterationRemoved = 0;

                await foreach (RedisKey key in server.KeysAsync(pattern: pattern, pageSize: pageSize).WithCancellation(cancellationToken))
                {
                    bool deleted = await _database.KeyDeleteAsync(key).WaitAsync(cancellationToken);
                    if (!deleted) continue;
                    iterationRemoved++;
                    _logger.LogDebug("Removed key {Key} matching pattern {Pattern}", key, pattern);
                }

                if (iterationRemoved > 0)
                {
                    _logger.LogDebug("Removed {Count} keys matching pattern {Pattern} on server {Server}", iterationRemoved, pattern, server.EndPoint);
                    totalRemoved += iterationRemoved;
                }
                else
                {
                    _logger.LogInformation("No keys found for pattern {Pattern} on server {Server}", pattern, server.EndPoint);
                }
            }

            if (totalRemoved == 0)
            {
                _logger.LogInformation("No keys found for pattern {Pattern} across all servers", pattern);
            }
            else
            {
                _logger.LogInformation("Total removed {Count} keys matching pattern {Pattern}", totalRemoved, pattern);
            }
            return totalRemoved > 0;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Operation to remove keys by pattern {Pattern} was canceled", pattern);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove keys by pattern {Pattern}", pattern);
            return false;
        }
    }
}