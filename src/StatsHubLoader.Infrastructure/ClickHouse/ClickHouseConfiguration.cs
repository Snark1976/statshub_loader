using Microsoft.Extensions.Configuration;

namespace StatsHubLoader.Infrastructure.ClickHouse;

/// <summary>
/// Configuration settings for ClickHouse database connection.
/// </summary>
public class ClickHouseConfiguration(IConfiguration configuration)
{
    private readonly IConfiguration _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    /// <summary>
    /// Gets the ClickHouse connection string from configuration.
    /// </summary>
    public string ConnectionString => _configuration.GetSection("ClickHouse:ConnectionString").Value
                                      ?? throw new InvalidOperationException("ClickHouse connection string is not configured.");
}