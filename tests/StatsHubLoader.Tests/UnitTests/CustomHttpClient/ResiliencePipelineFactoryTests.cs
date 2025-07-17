using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using StatsHubLoader.Domain.Exceptions;
using StatsHubLoader.Infrastructure.Http;
using System.Net;
using System.Threading.RateLimiting;
using Polly;
using Polly.Timeout;
using StatsHubLoader.Tests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace StatsHubLoader.Tests.UnitTests.CustomHttpClient;



public class ResiliencePipelineFactoryTests
{
    private readonly ITestOutputHelper _output;
    private readonly CustomHttpHandlerConfiguration _configuration;
    private readonly ILogger<ResiliencePipelineFactory> _logger;

    public ResiliencePipelineFactoryTests(ITestOutputHelper output)
    {
        _output = output;
        Dictionary<string, string?> configData = new()
        {
            { "HttpClient:MaxRetryAttemptsForRequest", "2" }, // Reduced from 5 to 2
            { "HttpClient:RetryDelaySeconds", "0.1" }, // Reduced from 2 to 0.1
            { "HttpClient:UseExponentialBackoff", "false" }, // Disabled exponential backoff
            { "HttpClient:DefaultSuccessStatusCodes:0", "200" },
            { "HttpClient:MaxRetryAttemptsForLimiter", "10" },
            { "HttpClient:DefaultCacheTtlSeconds", "600" }
        };
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();
        _configuration = new CustomHttpHandlerConfiguration(configuration);
        _logger = Substitute.For<ILogger<ResiliencePipelineFactory>>();
    }

    [Fact]
    public async Task ConfigurePipeline_SuccessfulStatusCode_NoRetries()
    {
        // Arrange
        ResiliencePipelineFactory factory = new(_configuration, _logger);
        ResiliencePipelineBuilder<HttpResponseMessage> builder = new();
        factory.ConfigurePipeline(builder);
        ResiliencePipeline<HttpResponseMessage> pipeline = builder.Build();
        int attemptCount = 0;

        HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
        TokenBucketRateLimiter rateLimiter = new(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            TokensPerPeriod = 10,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
            QueueLimit = 1000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        });
        request.AddOptions(rateLimiter, null, null, [200]);

        TestHttpMessageHandler handler = new((req, _) =>
        {
            attemptCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = req });
        }, _output);
        HttpClient client = new(handler);

        // Act
        HttpResponseMessage response = await pipeline.ExecuteAsync(async ct => await client.SendAsync(request, ct), CancellationToken.None);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        attemptCount.Should().Be(1, "Should not retry on successful status code");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Retrying request") ?? false))
            .Should().Be(0, "Should not log retry attempts for successful response");
    }

    [Fact]
    public async Task ConfigurePipeline_FallbackAfterRetries_ThrowsFallbackException()
    {
        // Arrange
        ResiliencePipelineFactory factory = new(_configuration, _logger);
        ResiliencePipelineBuilder<HttpResponseMessage> builder = new();
        factory.ConfigurePipeline(builder);
        ResiliencePipeline<HttpResponseMessage> pipeline = builder.Build();

        TestHttpMessageHandler handler = new((_, _) => throw new HttpRequestException("Network error"), _output);
        HttpClient client = new(handler);

        // Act
        Func<Task> act = async () => await pipeline.ExecuteAsync(async ct =>
        {
            HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
            return await client.SendAsync(request, ct);
        }, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MarketplaceApiClientFallbackException>()
            .WithMessage("Failed to get successful response after 2 retries: Network error");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Fallback triggered") ?? false))
            .Should().Be(1, "Should log fallback trigger");
    }

    [Fact]
    public async Task ConfigurePipeline_CancellationRequested_ThrowsOperationCanceledException()
    {
        // Arrange
        ResiliencePipelineFactory factory = new(_configuration, _logger);
        ResiliencePipelineBuilder<HttpResponseMessage> builder = new();
        factory.ConfigurePipeline(builder);
        ResiliencePipeline<HttpResponseMessage> pipeline = builder.Build();
        CancellationTokenSource cts = new();

        TestHttpMessageHandler handler = new((_, ct) =>
        {
            cts.Cancel();
            throw new OperationCanceledException(ct);
        }, _output);
        HttpClient client = new(handler);

        // Act
        Func<Task> act = async () => await pipeline.ExecuteAsync(async ct =>
        {
            HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
            return await client.SendAsync(request, ct);
        }, cts.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Retrying request") ?? false))
            .Should().BeGreaterThanOrEqualTo(0, "May log retries before cancellation");
    }
    [Fact]
    public async Task ConfigurePipeline_RetriesOnUnsuccessfulStatusCode_ExecutesMultipleAttempts()
    {
        // Arrange
        _logger.ClearReceivedCalls();

        ResiliencePipelineFactory factory = new(_configuration, _logger);
        ResiliencePipelineBuilder<HttpResponseMessage> builder = new();
        factory.ConfigurePipeline(builder);
        ResiliencePipeline<HttpResponseMessage> pipeline = builder.Build();
        int attemptCount = 0;

        TokenBucketRateLimiter rateLimiter = new(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            TokensPerPeriod = 10,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
            QueueLimit = 1000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        });

        TestHttpMessageHandler handler = new((req, _) =>
        {
            attemptCount++;
            HttpResponseMessage response = new(HttpStatusCode.InternalServerError) { RequestMessage = req };
            return Task.FromResult(response);
        }, _output);
        HttpClient client = new(handler);

        // Act
        Func<Task> act = async () => await pipeline.ExecuteAsync(async ct =>
        {
            HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
            request.AddOptions(rateLimiter, null, null, [200]);
            HttpResponseMessage response = await client.SendAsync(request, ct);
            return response;
        }, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MarketplaceApiClientFallbackException>()
            .WithMessage("Failed to get successful response after 2 retries: InternalServerError");
        attemptCount.Should().Be(3, "Should attempt 2 retries plus initial attempt");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Retrying request") ?? false))
            .Should().Be(2, "Should log two retry attempts");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Fallback triggered") ?? false))
            .Should().Be(1, "Should log fallback trigger");
        HttpRequestMessage debugRequest = new(HttpMethod.Get, "https://example.com");
        debugRequest.AddOptions(rateLimiter, null, null, [200]);
        debugRequest.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
    }

    [Fact]
    public async Task ConfigurePipeline_RetriesOnHttpRequestException_ExecutesMultipleAttempts()
    {
        // Arrange
        _logger.ClearReceivedCalls();

        ResiliencePipelineFactory factory = new(_configuration, _logger);
        ResiliencePipelineBuilder<HttpResponseMessage> builder = new();
        factory.ConfigurePipeline(builder);
        ResiliencePipeline<HttpResponseMessage> pipeline = builder.Build();
        int attemptCount = 0;

        TokenBucketRateLimiter rateLimiter = new(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            TokensPerPeriod = 10,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
            QueueLimit = 1000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        });

        TestHttpMessageHandler handler = new((_, _) =>
        {
            attemptCount++;
            throw new HttpRequestException("Network error");
        }, _output);
        HttpClient client = new(handler);

        // Act
        Func<Task> act = async () => await pipeline.ExecuteAsync(async ct =>
        {
            HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
            request.AddOptions(rateLimiter, null, null, [200]);
            HttpResponseMessage response = await client.SendAsync(request, ct);
            return response;
        }, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MarketplaceApiClientFallbackException>()
            .WithMessage("Failed to get successful response after 2 retries: Network error");
        attemptCount.Should().Be(3, "Should attempt 2 retries plus initial attempt");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Retrying request") ?? false))
            .Should().Be(2, "Should log two retry attempts");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Fallback triggered") ?? false))
            .Should().Be(1, "Should log fallback trigger");
        HttpRequestMessage debugRequest = new(HttpMethod.Get, "https://example.com");
        debugRequest.AddOptions(rateLimiter, null, null, [200]);
        debugRequest.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
    }

    [Fact]
    public async Task ConfigurePipeline_RetriesOnTimeoutRejectedException_ExecutesMultipleAttempts()
    {
        // Arrange
        _logger.ClearReceivedCalls();

        ResiliencePipelineFactory factory = new(_configuration, _logger);
        ResiliencePipelineBuilder<HttpResponseMessage> builder = new();
        factory.ConfigurePipeline(builder);
        ResiliencePipeline<HttpResponseMessage> pipeline = builder.Build();
        int attemptCount = 0;

        TokenBucketRateLimiter rateLimiter = new(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            TokensPerPeriod = 10,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
            QueueLimit = 1000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        });

        TestHttpMessageHandler handler = new((_, _) =>
        {
            attemptCount++;
            throw new TimeoutRejectedException("Timeout");
        }, _output);
        HttpClient client = new(handler);

        // Act
        Func<Task> act = async () => await pipeline.ExecuteAsync(async ct =>
        {
            HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
            request.AddOptions(rateLimiter, null, null, [200]);
            HttpResponseMessage response = await client.SendAsync(request, ct);
            return response;
        }, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MarketplaceApiClientFallbackException>()
            .WithMessage("Failed to get successful response after 2 retries: Timeout");
        attemptCount.Should().Be(3, "Should attempt 2 retries plus initial attempt");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Retrying request") ?? false))
            .Should().Be(2, "Should log two retry attempts");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Fallback triggered") ?? false))
            .Should().Be(1, "Should log fallback trigger");
        HttpRequestMessage debugRequest = new(HttpMethod.Get, "https://example.com");
        debugRequest.AddOptions(rateLimiter, null, null, [200]);
        debugRequest.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
    }

    [Fact]
    public async Task ConfigurePipeline_RetriesOnRateLimitExceededException_ExecutesMultipleAttempts()
    {
        // Arrange
        _logger.ClearReceivedCalls();

        ResiliencePipelineFactory factory = new(_configuration, _logger);
        ResiliencePipelineBuilder<HttpResponseMessage> builder = new();
        factory.ConfigurePipeline(builder);
        ResiliencePipeline<HttpResponseMessage> pipeline = builder.Build();
        int attemptCount = 0;

        TokenBucketRateLimiter rateLimiter = new(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            TokensPerPeriod = 10,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
            QueueLimit = 1000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        });

        TestHttpMessageHandler handler = new((_, _) =>
        {
            attemptCount++;
            throw new RateLimitExceededException("Rate limit exceeded");
        }, _output);
        HttpClient client = new(handler);

        // Act
        Func<Task> act = async () => await pipeline.ExecuteAsync(async ct =>
        {
            HttpRequestMessage request = new(HttpMethod.Get, "https://example.com");
            request.AddOptions(rateLimiter, null, null, [200]);
            HttpResponseMessage response = await client.SendAsync(request, ct);
            return response;
        }, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MarketplaceApiClientFallbackException>()
            .WithMessage("Failed to get successful response after 2 retries: Rate limit exceeded");
        attemptCount.Should().Be(3, "Should attempt 2 retries plus initial attempt");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Retrying request") ?? false))
            .Should().Be(2, "Should log two retry attempts");
        _logger.ReceivedCalls().Count(call => call.GetArguments().Any(arg => arg?.ToString()?.Contains("Fallback triggered") ?? false))
            .Should().Be(1, "Should log fallback trigger");
        HttpRequestMessage debugRequest = new(HttpMethod.Get, "https://example.com");
        debugRequest.AddOptions(rateLimiter, null, null, [200]);
        debugRequest.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
    }
}