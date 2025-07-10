using StackExchange.Redis;
using System.Text.Json;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Redis;

public class RedisCache(IConnectionMultiplexer redis) : ICache
{
    private readonly IDatabase _redis = redis.GetDatabase();

    public async Task<bool> SetAsync<T>(string key, T value, TimeSpan? expiry)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(value);

        string serialized = JsonSerializer.Serialize(value);
        return await _redis.StringSetAsync(key, serialized, expiry);
    }
    
    public async Task<T?> GetAsync<T>(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        RedisValue value = await _redis.StringGetAsync(key);
        return value.IsNull ? default : JsonSerializer.Deserialize<T>(value.ToString());
    }

    public async Task<bool> RemoveAsync(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        return await _redis.KeyDeleteAsync(key);
    }
}