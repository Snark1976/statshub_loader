using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace StatsHubLoader.Infrastructure.DistributedCache;

public class RedisConnectionFactory : IDisposable
{
    private ConnectionMultiplexer? _connection;
    private readonly string _connectionString;
    private bool _disposed;

    public RedisConnectionFactory(IConfiguration configuration)
    {
        string? connectionString = configuration.GetSection("DistributedCache:ConnectionString").Value;
        if (string.IsNullOrEmpty(connectionString))
            throw new InvalidOperationException("DistributedCache connection string is missing.");
        _connectionString = connectionString;
    }

    public IConnectionMultiplexer GetConnection(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(RedisConnectionFactory));

        if (_connection is { IsConnected: true })
            return _connection;

        _connection = ConnectionMultiplexer.Connect(_connectionString);
        if (_connection == null)
            throw new InvalidOperationException("Failed to create DistributedCache connection.");

        return _connection;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        
        _disposed = true;
        
        if (_connection == null) return;
        
        try
        {
            _connection.Close();
            _connection.Dispose();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during synchronous disposal: {ex.Message}");
        }
    }
}