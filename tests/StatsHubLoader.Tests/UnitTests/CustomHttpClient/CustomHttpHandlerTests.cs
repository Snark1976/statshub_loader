using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.Core;
using StatsHubLoader.Domain.Exceptions;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http;
using StatsHubLoader.Tests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace StatsHubLoader.Tests.UnitTests.CustomHttpClient;

public class CustomHttpHandlerTests(ITestOutputHelper output)
{
    /// <summary>
    ///     Creates a test setup with customizable configuration, HTTP response, and rate limiter options.
    /// </summary>
    /// <param name="configData">The configuration data dictionary. If null, default configuration is used.</param>
    /// <param name="httpResponseFunc">The function that returns the HTTP response. If null, default response is used.</param>
    /// <param name="rateLimiterOptions">The rate limiter options. If null, default options are used.</param>
    /// <returns>A tuple containing the HttpClient, ICache, HttpMetrics, ILogger, and TokenBucketRateLimiter.</returns>
    private (HttpClient Client, ICache Cache, HttpMetrics Metrics, TokenBucketRateLimiter RateLimiter) CreateTestSetup(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? httpResponseFunc = null,
        Dictionary<string, string?>? configData = null,
        TokenBucketRateLimiterOptions? rateLimiterOptions = null)
    {
        configData ??= new Dictionary<string, string?>
        {
            { "HttpClient:MaxRetryAttemptsForRequest", "2" },
            { "HttpClient:RetryDelaySeconds", "0.2" },
            { "HttpClient:UseExponentialBackoff", "false" },
            { "HttpClient:DefaultSuccessStatusCodes:0", "200" },
            { "HttpClient:MaxRetryAttemptsForLimiter", "10" },
            { "HttpClient:DefaultCacheTtlSeconds", "600" }
        };

        httpResponseFunc ??= (req, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = req,
                Content = new StringContent("{\"success\":true}")
            });

        rateLimiterOptions ??= new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            TokensPerPeriod = 10,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
            QueueLimit = 1000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build() ?? throw new InvalidOperationException("Configuration cannot be null");

        ICache cache = Substitute.For<ICache>();
        HttpMetrics metrics = Substitute.For<HttpMetrics>();
        ILogger<CustomHttpHandler> logger = NullLogger<CustomHttpHandler>.Instance;

        CustomHttpHandlerConfiguration config = new(configuration);

        IServiceCollection services = new ServiceCollection();
        services.AddSingleton(config);
        services.AddSingleton<ResiliencePipelineFactory>();
        services.AddSingleton(cache);
        services.AddSingleton(metrics);
        services.AddSingleton(logger);
        services.AddHttpClient("MarketplaceApiClient")
            .ConfigurePrimaryHttpMessageHandler(() => new TestHttpMessageHandler(httpResponseFunc, output))
            .AddHttpMessageHandler(() => new CustomHttpHandler(config, metrics, cache, logger))
            .AddResilienceHandler("MarketplaceApiPipeline", (builder, context) =>
            {
                ResiliencePipelineFactory factory = context.ServiceProvider.GetRequiredService<ResiliencePipelineFactory>();
                factory.ConfigurePipeline(builder);
            });

        IHttpClientFactory httpClientFactory = services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
        HttpClient client = httpClientFactory.CreateClient("MarketplaceApiClient");
        TokenBucketRateLimiter rateLimiter = new(rateLimiterOptions);

        return (client, cache, metrics, rateLimiter);
    }

    [Fact]
    public async Task SendAsync_SuccessfulRequest_ReturnsResponseAndRecordsMetrics()
    {
        // Arrange
        (HttpClient client, ICache cache, HttpMetrics metrics, TokenBucketRateLimiter rateLimiter) = CreateTestSetup();

        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        request.AddOptions(rateLimiter, "cache-key", 600, [200]);
        DistributedCacheEntryOptions cacheOptions = new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(600) };
        cache.GetAsync<byte[]>("cache-key", CancellationToken.None).Returns(Task.FromResult<byte[]?>(null));

        // Act
        HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        metrics.Received(1).RecordRequest("GET https://example.com/", (int)HttpStatusCode.OK, true, 0.0);

        // Verify cache SetAsync call
        List<ICall> cacheCalls = cache.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ICache.SetAsync)).ToList();
        cacheCalls.Should().HaveCount(1, "SetAsync should be called exactly once");
        object?[] cacheCallArgs = cacheCalls[0].GetArguments();
        cacheCallArgs[0].Should().Be("cache-key");
        cacheCallArgs[2].Should().BeEquivalentTo(cacheOptions);
        byte[]? cachedData = cacheCallArgs[1] as byte[];
        cachedData.Should().NotBeNull();
        CachedResponse? cachedResponse = JsonSerializer.Deserialize<CachedResponse>(cachedData!);
        cachedResponse.Should().NotBeNull();
        cachedResponse.StatusCode.Should().Be((int)HttpStatusCode.OK);
        cachedResponse.Content.Should().NotBeNull();
    }

    [Fact]
    public async Task SendAsync_TooManyRequests_RetriesAndRecordsMetrics()
    {
        // Arrange
        int requestCount = 0;
        (HttpClient client, ICache cache, HttpMetrics metrics, TokenBucketRateLimiter rateLimiter) = CreateTestSetup((req, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(requestCount <= 2 ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK)
            {
                RequestMessage = req,
                Content = new StringContent(requestCount <= 2 ? "{\"error\":\"too many requests\"}" : "{\"success\":true}")
            });
        });
        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        request.AddOptions(rateLimiter, "cache-key", 600, [200]);
        using CancellationTokenSource cts = new();
        CancellationToken cancellationToken = cts.Token;
        cache.GetAsync<byte[]>("cache-key", cancellationToken).Returns(Task.FromResult<byte[]?>(null));

        // Act
        HttpResponseMessage response = await client.SendAsync(request, cancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        metrics.Received(1).RecordRequest("GET https://example.com/", (int)HttpStatusCode.OK, true, 0.0);
        metrics.Received(2).RecordRequest("GET https://example.com/", (int)HttpStatusCode.TooManyRequests, false, 0.0);

        // Verify cache SetAsync call
        List<ICall> cacheCalls = cache.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ICache.SetAsync)).ToList();
        cacheCalls.Should().HaveCount(1, "SetAsync should be called exactly once for successful response");
        object?[] cacheCallArgs = cacheCalls[0].GetArguments();
        cacheCallArgs[0].Should().Be("cache-key");
        cacheCallArgs[2].Should().BeEquivalentTo(new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(600) });
        byte[]? cachedData = cacheCallArgs[1] as byte[];
        cachedData.Should().NotBeNull();
        CachedResponse? cachedResponse = JsonSerializer.Deserialize<CachedResponse>(cachedData!);
        cachedResponse.Should().NotBeNull();
        cachedResponse.StatusCode.Should().Be((int)HttpStatusCode.OK);
        cachedResponse.Content.Should().NotBeNull();
    }

    [Fact]
    public async Task SendAsync_CachedResponse_ReturnsCachedDataWithoutHttpRequest()
    {
        // Arrange
        CachedResponse cachedResponse = new()
        {
            StatusCode = (int)HttpStatusCode.OK,
            Content = Encoding.UTF8.GetBytes("{\"success\":true}")
        };
        byte[] forCache = JsonSerializer.SerializeToUtf8Bytes(cachedResponse);

        (HttpClient client, ICache cache, HttpMetrics metrics, TokenBucketRateLimiter rateLimiter) = CreateTestSetup();
        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        request.AddOptions(rateLimiter, "cache-key", 600, [200]);
        cache.GetAsync<byte[]>("cache-key", CancellationToken.None).Returns(Task.FromResult<byte[]?>(forCache));

        // Act
        HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        string responseContent = await response.Content.ReadAsStringAsync();
        responseContent.Should().Be("{\"success\":true}");
        metrics.Received(1).RecordRequest("GET https://example.com/", (int)HttpStatusCode.OK, true, 0.0);
        await cache.Received(1).GetAsync<byte[]>("cache-key", Arg.Any<CancellationToken>());

        // Verify cache SetAsync call
        List<ICall> cacheCalls = cache.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ICache.SetAsync)).ToList();
        cacheCalls.Should().HaveCount(1, "SetAsync should be called exactly once");
        object?[] cacheCallArgs = cacheCalls[0].GetArguments();
        cacheCallArgs[0].Should().Be("cache-key");
        cacheCallArgs[2].Should().BeEquivalentTo(new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(600) });
        byte[]? fromCache = cacheCallArgs[1] as byte[];
        fromCache.Should().NotBeNull();
        CachedResponse? cachedResponseFromCache = JsonSerializer.Deserialize<CachedResponse>(fromCache!);
        cachedResponseFromCache.Should().NotBeNull();
        cachedResponseFromCache.StatusCode.Should().Be((int)HttpStatusCode.OK);
        cachedResponseFromCache.Content.Should().NotBeNull();
    }

    [Fact]
    public async Task SendAsync_NetworkError_RetriesAndThrowsException()
    {
        // Arrange
        (HttpClient client, ICache cache, HttpMetrics metrics, TokenBucketRateLimiter rateLimiter) = CreateTestSetup((_, _) =>
            throw new HttpRequestException("Network error"));

        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        request.AddOptions(rateLimiter, "cache-key", 600, [200]);
        cache.GetAsync<byte[]>("cache-key", CancellationToken.None).Returns(Task.FromResult<byte[]?>(null));

        // Act
        Func<Task> act = async () => await client.SendAsync(request, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MarketplaceApiClientFallbackException>()
            .WithMessage("Failed to get successful response after 2 retries: Network error")
            .WithInnerException(typeof(HttpRequestException), "Network error");
        metrics.Received(2).RecordRequest("GET https://example.com/", 500, false, 0.0);
        await cache.DidNotReceive().SetAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<DistributedCacheEntryOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_RateLimiterTokenLimitExceeded_DelaysAndRecordsMetrics()
    {
        // Arrange
        TokenBucketRateLimiterOptions rateLimiterOptions = new()
        {
            TokenLimit = 1,
            TokensPerPeriod = 1,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        };

        (HttpClient client, ICache cache, HttpMetrics metrics, TokenBucketRateLimiter rateLimiter) =
            CreateTestSetup(rateLimiterOptions: rateLimiterOptions);

        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        request.AddOptions(rateLimiter, "cache-key", 600, [200]);
        cache.GetAsync<byte[]>("cache-key", CancellationToken.None).Returns(Task.FromResult<byte[]?>(null));

        // Act
        HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        metrics.Received(1).RecordRequest("GET https://example.com/", (int)HttpStatusCode.OK, true, 0.0);

        // Verify cache SetAsync call
        List<ICall> cacheCalls = cache.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ICache.SetAsync)).ToList();
        cacheCalls.Should().HaveCount(1, "SetAsync should be called exactly once");
        object?[] cacheCallArgs = cacheCalls[0].GetArguments();
        cacheCallArgs[0].Should().Be("cache-key");
        cacheCallArgs[2].Should().BeEquivalentTo(new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(600) });
        byte[]? cachedData = cacheCallArgs[1] as byte[];
        cachedData.Should().NotBeNull();
        CachedResponse? cachedResponse = JsonSerializer.Deserialize<CachedResponse>(cachedData!);
        cachedResponse.Should().NotBeNull();
        cachedResponse.StatusCode.Should().Be((int)HttpStatusCode.OK);
        cachedResponse.Content.Should().NotBeNull();
    }

    /// <summary>
    ///     Tests that a request resulting in a 400 Bad Request response triggers retries and throws MarketplaceApiClientFallbackException.
    /// </summary>
    [Fact]
    public async Task SendAsync_BadRequest_RetriesAndThrowsException()
    {
        // Arrange
        (HttpClient client, ICache cache, HttpMetrics metrics, TokenBucketRateLimiter rateLimiter) = CreateTestSetup((req, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                RequestMessage = req,
                Content = new StringContent("{\"error\":\"bad request\"}")
            }));

        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        request.AddOptions(rateLimiter, "cache-key", 600, [200]);
        cache.GetAsync<byte[]>("cache-key", CancellationToken.None).Returns(Task.FromResult<byte[]?>(null));

        // Act
        Func<Task> act = async () => await client.SendAsync(request, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MarketplaceApiClientFallbackException>()
            .WithMessage("Failed to get successful response after 2 retries: BadRequest")
            .Where(ex => ex.Response != null && ex.Response.StatusCode == HttpStatusCode.BadRequest);

        await cache.Received(1).GetAsync<byte[]>("cache-key", Arg.Any<CancellationToken>());
        await cache.DidNotReceive().SetAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<DistributedCacheEntryOptions>(),
            Arg.Any<CancellationToken>());
        metrics.Received(2).RecordRequest("GET https://example.com/", (int)HttpStatusCode.BadRequest, false, 0.0);
    }

    /// <summary>
    ///     Tests that a request resulting in a 429 Too Many Requests response triggers retries with Retry-After delay
    ///     and throws MarketplaceApiClientFallbackException after maximum attempts.
    /// </summary>
    [Fact]
    public async Task SendAsync_TooManyRequests_RetriesWithRetryAfterAndThrowsException()
    {
        // Arrange
        int requestCount = 0;

        (HttpClient client, ICache cache, HttpMetrics metrics, TokenBucketRateLimiter rateLimiter) = CreateTestSetup((req, _) =>
        {
            requestCount++;
            HttpResponseMessage response = new(HttpStatusCode.TooManyRequests)
            {
                RequestMessage = req,
                Content = new StringContent("{\"error\":\"too many requests\"}")
            };
            response.Headers.Add("Retry-After", "2");
            return Task.FromResult(response);
        });

        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        request.AddOptions(rateLimiter, "cache-key", 600, [200]);
        cache.GetAsync<byte[]>("cache-key", CancellationToken.None).Returns(Task.FromResult<byte[]?>(null));

        // Act
        Func<Task> act = async () => await client.SendAsync(request, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MarketplaceApiClientFallbackException>()
            .WithMessage("Failed to get successful response after 2 retries: TooManyRequests")
            .Where(ex => ex.Response != null && ex.Response.StatusCode == HttpStatusCode.TooManyRequests);

        await cache.Received(1).GetAsync<byte[]>("cache-key", Arg.Any<CancellationToken>());
        await cache.DidNotReceive().SetAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<DistributedCacheEntryOptions>(),
            Arg.Any<CancellationToken>());
        metrics.Received(2).RecordRequest("GET https://example.com/", (int)HttpStatusCode.TooManyRequests, false, 0.0);
        requestCount.Should().Be(3, "The handler should attempt the request three times (initial + 2 retries) based on MaxRetryAttemptsForRequest");
    }

    /// <summary>
    ///     Tests that a request cancelled via CancellationToken throws OperationCanceledException and does not cache or record metrics.
    /// </summary>
    [Fact]
    public async Task SendAsync_CancellationRequested_ThrowsOperationCanceledException()
    {
        // Arrange
        (HttpClient client, ICache cache, HttpMetrics metrics, TokenBucketRateLimiter rateLimiter) = CreateTestSetup();

        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        request.AddOptions(rateLimiter, "cache-key", 600, [200]);
        cache.GetAsync<byte[]>("cache-key", CancellationToken.None).Returns(Task.FromResult<byte[]?>(null));

        using CancellationTokenSource cts = new();
        await cts.CancelAsync();

        // Act
        // ReSharper disable once AccessToDisposedClosure
        Func<Task> act = async () => await client.SendAsync(request, cts.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        await cache.Received(0).GetAsync<byte[]>(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await cache.DidNotReceive().SetAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<DistributedCacheEntryOptions>(),
            Arg.Any<CancellationToken>());
        metrics.Received(0).RecordRequest(request.GetRequestKey(), 200, false, 0.1);
    }
}