using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Polly;
using Polly.Timeout;
using StatsHubLoader.Domain.Exceptions;
using StatsHubLoader.Infrastructure.Http;
using StatsHubLoader.Tests.Infrastructure;
using System.Net;
using System.Threading.RateLimiting;
using Xunit;
using Xunit.Abstractions;

namespace StatsHubLoader.Tests.UnitTests.CustomHttpClient
{
    public class ResiliencePipelineFactoryTests : IAsyncLifetime
    {
        private readonly ITestOutputHelper _output;
        private readonly CustomHttpHandlerConfiguration _configuration;

        public ResiliencePipelineFactoryTests(ITestOutputHelper output)
        {
            _output = output;
            Dictionary<string, string?> configData = new()
            {
                { "HttpClient:MaxRetryAttemptsForRequest", "2" },
                { "HttpClient:RetryDelaySeconds", "0.2" },
                { "HttpClient:UseExponentialBackoff", "false" },
                { "HttpClient:DefaultSuccessStatusCodes:0", "200" },
                { "HttpClient:MaxRetryAttemptsForLimiter", "10" },
                { "HttpClient:DefaultCacheTtlSeconds", "600" }
            };
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(configData)
                .Build() ?? throw new InvalidOperationException("Configuration cannot be null");
            _configuration = new CustomHttpHandlerConfiguration(configuration);
        }

        public Task InitializeAsync() => Task.CompletedTask;

        public Task DisposeAsync() => Task.CompletedTask;

        /// <summary>
        /// Tests that the pipeline does not retry on successful status code.
        /// </summary>
        [Fact]
        public async Task ConfigurePipeline_SuccessfulStatusCode_NoRetries()
        {
            // Arrange
            ResiliencePipelineFactory factory = new(_configuration, NullLogger<ResiliencePipelineFactory>.Instance);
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
            request.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
        }

        /// <summary>
        /// Tests that the pipeline throws MarketplaceApiClientFallbackException after retries on HttpRequestException.
        /// </summary>
        [Fact]
        public async Task ConfigurePipeline_FallbackAfterRetries_ThrowsFallbackException()
        {
            // Arrange
            ResiliencePipelineFactory factory = new(_configuration, NullLogger<ResiliencePipelineFactory>.Instance);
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
        }

        /// <summary>
        /// Tests that the pipeline throws OperationCanceledException when cancellation is requested.
        /// </summary>
        [Fact]
        public async Task ConfigurePipeline_CancellationRequested_ThrowsOperationCanceledException()
        {
            // Arrange
            ResiliencePipelineFactory factory = new(_configuration, NullLogger<ResiliencePipelineFactory>.Instance);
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
        }

        /// <summary>
        /// Tests that the pipeline retries multiple times on unsuccessful status code.
        /// </summary>
        [Fact]
        public async Task ConfigurePipeline_RetriesOnUnsuccessfulStatusCode_ExecutesMultipleAttempts()
        {
            // Arrange
            ResiliencePipelineFactory factory = new(_configuration, NullLogger<ResiliencePipelineFactory>.Instance);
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
            HttpRequestMessage debugRequest = new(HttpMethod.Get, "https://example.com");
            debugRequest.AddOptions(rateLimiter, null, null, [200]);
            debugRequest.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
        }

        /// <summary>
        /// Tests that the pipeline retries multiple times on HttpRequestException.
        /// </summary>
        [Fact]
        public async Task ConfigurePipeline_RetriesOnHttpRequestException_ExecutesMultipleAttempts()
        {
            // Arrange
            ResiliencePipelineFactory factory = new(_configuration, NullLogger<ResiliencePipelineFactory>.Instance);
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
            HttpRequestMessage debugRequest = new(HttpMethod.Get, "https://example.com");
            debugRequest.AddOptions(rateLimiter, null, null, [200]);
            debugRequest.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
        }

        /// <summary>
        /// Tests that the pipeline retries multiple times on TimeoutRejectedException.
        /// </summary>
        [Fact]
        public async Task ConfigurePipeline_RetriesOnTimeoutRejectedException_ExecutesMultipleAttempts()
        {
            // Arrange
            ResiliencePipelineFactory factory = new(_configuration, NullLogger<ResiliencePipelineFactory>.Instance);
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
            HttpRequestMessage debugRequest = new(HttpMethod.Get, "https://example.com");
            debugRequest.AddOptions(rateLimiter, null, null, [200]);
            debugRequest.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
        }

        /// <summary>
        /// Tests that the pipeline retries multiple times on RateLimitExceededException.
        /// </summary>
        [Fact]
        public async Task ConfigurePipeline_RetriesOnRateLimitExceededException_ExecutesMultipleAttempts()
        {
            // Arrange
            ResiliencePipelineFactory factory = new(_configuration, NullLogger<ResiliencePipelineFactory>.Instance);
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
            HttpRequestMessage debugRequest = new(HttpMethod.Get, "https://example.com");
            debugRequest.AddOptions(rateLimiter, null, null, [200]);
            debugRequest.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should be set to [200]");
        }
    }
}