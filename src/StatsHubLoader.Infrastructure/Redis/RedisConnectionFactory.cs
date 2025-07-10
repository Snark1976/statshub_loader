using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace StatsHubLoader.Infrastructure.Redis;

public class RedisConnectionFactory : IAsyncDisposable
{
    private ConnectionMultiplexer? _connection;
    private readonly string _connectionString;
    private bool _disposed;

    public RedisConnectionFactory(IConfiguration configuration)
    {
        string? connectionString = configuration.GetSection("Redis:ConnectionString").Value;
        if (string.IsNullOrEmpty(connectionString))
            throw new InvalidOperationException("Redis connection string is missing.");
        _connectionString = connectionString;
    }

    public async Task<IConnectionMultiplexer> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(RedisConnectionFactory));

        if (_connection is { IsConnected: true })
            return _connection;

        _connection = await ConnectionMultiplexer.ConnectAsync(_connectionString);
        if (_connection == null)
            throw new InvalidOperationException("Failed to create Redis connection.");

        return _connection;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        if (_connection != null)
        {
            try
            {
                await _connection.CloseAsync();
                await _connection.DisposeAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during RedisConnectionFactory disposal: {ex.Message}");
            }
            finally
            {
                _connection = null;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        try
        {
            Task.Run(async () => await DisposeAsync()).Wait();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during synchronous disposal: {ex.Message}");
        }
    }
}