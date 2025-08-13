using System.Net;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http;
using Xunit.Abstractions;

namespace StatsHubLoader.Tests.Infrastructure;

/// <summary>
///     Factory for creating test setups for CustomHttpHandler tests with customizable configuration and dependencies.
/// </summary>
public sealed class CustomHttpHandlerTestFactory(ITestOutputHelper output)
{
    private readonly ITestOutputHelper _output = output ?? throw new ArgumentNullException(nameof(output));

    private Dictionary<string, string?> _configData = new()
    {
        { "HttpClient:MaxRetryAttemptsForRequest", "2" },
        { "HttpClient:RetryDelaySeconds", "0.2" },
        { "HttpClient:UseExponentialBackoff", "false" },
        { "HttpClient:DefaultSuccessStatusCodes:0", "200" },
        { "HttpClient:MaxRetryAttemptsForLimiter", "10" },
        { "HttpClient:DefaultCacheTtlSeconds", "600" }
    };

    private Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _httpResponseFunc = (req, _) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = req,
            Content = new StringContent("{\"success\":true}")
        });

    private TokenBucketRateLimiterOptions _rateLimiterOptions = new()
    {
        TokenLimit = 100,
        TokensPerPeriod = 10,
        ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
        QueueLimit = 1000,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        AutoReplenishment = true
    };

    /// <summary>
    ///     Configures the test configuration with the specified dictionary.
    /// </summary>
    /// <param name="configData">The configuration data dictionary.</param>
    /// <returns>The current factory instance for chaining.</returns>
    public CustomHttpHandlerTestFactory WithConfig(Dictionary<string, string?> configData)
    {
        _configData = configData ?? throw new ArgumentNullException(nameof(configData));
        return this;
    }

    /// <summary>
    ///     Configures the HTTP response behavior for the test.
    /// </summary>
    /// <param name="responseFunc">The function that returns the HTTP response.</param>
    /// <returns>The current factory instance for chaining.</returns>
    public CustomHttpHandlerTestFactory WithHttpResponse(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFunc)
    {
        _httpResponseFunc = responseFunc ?? throw new ArgumentNullException(nameof(responseFunc));
        return this;
    }

    /// <summary>
    ///     Configures the rate limiter options for the test.
    /// </summary>
    /// <param name="options">The rate limiter options.</param>
    /// <returns>The current factory instance for chaining.</returns>
    public CustomHttpHandlerTestFactory WithRateLimiterOptions(TokenBucketRateLimiterOptions options)
    {
        _rateLimiterOptions = options ?? throw new ArgumentNullException(nameof(options));
        return this;
    }

    /// <summary>
    ///     Builds the test setup with the configured dependencies and returns the test components.
    /// </summary>
    /// <returns>A tuple containing the HttpClient, ICache, HttpMetrics, ILogger, and TokenBucketRateLimiter.</returns>
    public (HttpClient Client, ICache Cache, HttpMetrics Metrics, ILogger<CustomHttpHandler> Logger, TokenBucketRateLimiter RateLimiter) Build()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(_configData)
            .Build() ?? throw new InvalidOperationException("Configuration cannot be null");

        ICache cache = Substitute.For<ICache>();
        HttpMetrics metrics = Substitute.For<HttpMetrics>();
        ILogger<CustomHttpHandler> logger = Substitute.For<ILogger<CustomHttpHandler>>();

        IServiceCollection services = new ServiceCollection();
        CustomHttpHandlerConfiguration config = new(configuration.GetSection("HttpClient")); // Прямое создание конфигурации
        services.AddSingleton<ResiliencePipelineFactory>();
        services.AddSingleton(cache);
        services.AddSingleton(metrics);
        services.AddSingleton(logger);
        services.AddHttpClient("MarketplaceApiClient")
            .ConfigurePrimaryHttpMessageHandler(() => new TestHttpMessageHandler(_httpResponseFunc, _output))
            .AddHttpMessageHandler(() => new CustomHttpHandler(config, metrics, cache, logger))
            .AddResilienceHandler("MarketplaceApiPipeline", (builder, context) =>
            {
                ResiliencePipelineFactory factory = context.ServiceProvider.GetRequiredService<ResiliencePipelineFactory>();
                factory.ConfigurePipeline(builder);
            });

        IHttpClientFactory httpClientFactory = services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
        HttpClient client = httpClientFactory.CreateClient("MarketplaceApiClient");
        TokenBucketRateLimiter rateLimiter = new(_rateLimiterOptions);

        return (client, cache, metrics, logger, rateLimiter);
    }
}