using FluentAssertions;
using Microsoft.Extensions.Configuration;
using StatsHubLoader.Infrastructure.Http;
using System.Threading.RateLimiting;
using Xunit;

namespace StatsHubLoader.Tests.UnitTests.CustomHttpClient;

public class HttpRequestOptionsExtensionsTests
{
    private readonly CustomHttpHandlerConfiguration _configuration;

    public HttpRequestOptionsExtensionsTests()
    {
        Dictionary<string, string?> configData = new()
        {
            { "HttpClient:DefaultCacheTtlSeconds", "600" },
            { "HttpClient:DefaultSuccessStatusCodes:0", "200" }
        };
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();
        _configuration = new CustomHttpHandlerConfiguration(configuration);
    }

    [Fact]
    public void AddOptions_WithAllParameters_SetsAllOptions()
    {
        // Arrange
        HttpRequestMessage request = new();
        TokenBucketRateLimiter rateLimiter = new(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            TokensPerPeriod = 10,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
            QueueLimit = 1000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        });
        string cacheKey = "test:cache:key";
        int cacheTtlSeconds = 300;
        int[] successStatusCodes = [200, 201];

        // Act
        HttpRequestMessage result = request.AddOptions(rateLimiter, cacheKey, cacheTtlSeconds, successStatusCodes);

        // Assert
        result.Should().BeSameAs(request, "Method should return the same request instance");
        request.GetCacheKey().Should().Be(cacheKey, "Cache key should be set");
        request.GetCacheTtl(_configuration).Should().Be(cacheTtlSeconds, "Cache TTL should be set");
        request.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo(successStatusCodes, "Success status codes should be set");
        request.GetRateLimiter().Should().BeSameAs(rateLimiter, "Rate limiter should be set");
    }

    [Fact]
    public void AddOptions_WithOnlyRateLimiter_SetsOnlyRateLimiter()
    {
        // Arrange
        HttpRequestMessage request = new();
        TokenBucketRateLimiter rateLimiter = new(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            TokensPerPeriod = 10,
            ReplenishmentPeriod = TimeSpan.FromMilliseconds(1000),
            QueueLimit = 1000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        });

        // Act
        HttpRequestMessage result = request.AddOptions(rateLimiter);

        // Assert
        result.Should().BeSameAs(request, "Method should return the same request instance");
        request.GetCacheKey().Should().BeNull("Cache key should not be set");
        request.GetCacheTtl(_configuration).Should().Be(600, "Cache TTL should default to configuration value");
        request.GetSuccessStatusCodes(_configuration).Should().BeEquivalentTo([200], "Success status codes should default to configuration value");
        request.GetRateLimiter().Should().BeSameAs(rateLimiter, "Rate limiter should be set");
    }

    [Fact]
    public void AddOptions_NullRateLimiter_ThrowsArgumentNullException()
    {
        // Arrange
        HttpRequestMessage request = new();

        // Act
        Action act = () => request.AddOptions(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("rateLimiter")
            .WithMessage("Value cannot be null. (Parameter 'rateLimiter')");
    }

    [Fact]
    public void GetCacheKey_NoCacheKey_ReturnsNull()
    {
        // Arrange
        HttpRequestMessage request = new();

        // Act
        string? cacheKey = request.GetCacheKey();

        // Assert
        cacheKey.Should().BeNull("Cache key should be null when not set");
    }

    [Fact]
    public void GetCacheTtl_NoTtlSet_ReturnsDefaultFromConfiguration()
    {
        // Arrange
        HttpRequestMessage request = new();

        // Act
        int ttl = request.GetCacheTtl(_configuration);

        // Assert
        ttl.Should().Be(600, "Should return default TTL from configuration");
    }

    [Fact]
    public void GetSuccessStatusCodes_NoCodesSet_ReturnsDefaultFromConfiguration()
    {
        // Arrange
        HttpRequestMessage request = new();

        // Act
        int[] codes = request.GetSuccessStatusCodes(_configuration);

        // Assert
        codes.Should().BeEquivalentTo([200], "Should return default success status codes from configuration");
    }

    [Fact]
    public void GetRateLimiter_NoLimiterSet_ThrowsInvalidOperationException()
    {
        // Arrange
        HttpRequestMessage request = new();

        // Act
        Action act = () => request.GetRateLimiter();

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Rate limiter must be set for the request.");
    }

    [Fact]
    public void GetRequestKey_WithValidMethodAndUri_ReturnsCorrectKey()
    {
        // Arrange
        HttpRequestMessage request = new(HttpMethod.Get, "http://example.com/api/test");

        // Act
        string key = request.GetRequestKey();

        // Assert
        key.Should().Be("GET:/api/test", "Request key should combine method and URI path");
    }

    [Fact]
    public void GetRequestKey_NullUri_ReturnsKeyWithNullPath()
    {
        // Arrange
        string? uri = null;
        HttpRequestMessage request = new(HttpMethod.Post, uri);

        // Act
        string key = request.GetRequestKey();

        // Assert
        key.Should().Be("POST:null", "Request key should handle null URI correctly");
    }
}