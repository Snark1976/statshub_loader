namespace StatsHubLoader.Worker;

/// <summary>
/// Configuration settings for the Worker service.
/// </summary>
public class WorkerConfiguration
{
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerConfiguration"/> class.
    /// </summary>
    /// <param name="configuration">The application configuration.</param>
    /// <exception cref="ArgumentNullException">Thrown when configuration is null.</exception>
    public WorkerConfiguration(IConfiguration configuration)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    /// <summary>
    /// Gets the maximum number of concurrent workers.
    /// </summary>
    public int MaxConcurrentWorkers => _configuration.GetSection("Worker:MaxConcurrentWorkers").Get<int>();

    /// <summary>
    /// Gets the default processing timeout in seconds.
    /// </summary>
    public int DefaultProcessingTimeoutSeconds => _configuration.GetSection("DistributedCache:DefaultProcessingTimeoutSeconds").Get<int>();
}