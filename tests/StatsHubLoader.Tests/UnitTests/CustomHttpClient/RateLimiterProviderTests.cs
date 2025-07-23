using System.Threading.RateLimiting;
using FluentAssertions;
using StatsHubLoader.Infrastructure.Http;
using StatsHubLoader.Domain.Interfaces;
using Xunit;

namespace StatsHubLoader.Tests.UnitTests.CustomHttpClient;

public class RateLimiterProviderTests
{
    [Fact]
    public async Task GetOrCreateLimiter_NewKey_CreatesNewLimiterWithCorrectOptions()
    {
        // Arrange
        RateLimiterProvider provider = new();
        LimiterOptions options = new(TokenLimit: 100, TokensPerPeriod: 10, PeriodInMilliseconds: 1000);
        string key = "test:key";

        // Act
        TokenBucketRateLimiter limiter = provider.GetOrCreateLimiter(key, options);
        RateLimiterStatistics? stats = limiter.GetStatistics();

        // Assert
        limiter.Should().NotBeNull();
        stats.Should().NotBeNull();
        stats.CurrentAvailablePermits.Should().Be(100, "TokenLimit should be set to 100");
        RateLimitLease lease = await limiter.AcquireAsync();
        lease.IsAcquired.Should().BeTrue("Should acquire token when tokens are available");
        lease.Dispose();
    }

    [Fact]
    public void GetOrCreateLimiter_SameKey_ReturnsSameLimiter()
    {
        // Arrange
        RateLimiterProvider provider = new();
        LimiterOptions options = new(TokenLimit: 100, TokensPerPeriod: 10, PeriodInMilliseconds: 1000);
        string key = "test:key";

        // Act
        TokenBucketRateLimiter limiter1 = provider.GetOrCreateLimiter(key, options);
        TokenBucketRateLimiter limiter2 = provider.GetOrCreateLimiter(key, options);

        // Assert
        limiter1.Should().BeSameAs(limiter2, "Same key should return the same limiter instance");
    }

    [Fact]
    public async Task GetOrCreateLimiter_ConcurrentAccess_ReturnsSameLimiter()
    {
        // Arrange
        RateLimiterProvider provider = new();
        LimiterOptions options = new(TokenLimit: 100, TokensPerPeriod: 10, PeriodInMilliseconds: 1000);
        string key = "test:key";
        const int concurrentTasks = 10;
        Task<TokenBucketRateLimiter>[] tasks = new Task<TokenBucketRateLimiter>[concurrentTasks];

        // Act
        for (int i = 0; i < concurrentTasks; i++)
        {
            tasks[i] = Task.Run(() => provider.GetOrCreateLimiter(key, options));
        }
        TokenBucketRateLimiter[] limiters = await Task.WhenAll(tasks);

        // Assert
        TokenBucketRateLimiter firstLimiter = limiters[0];
        foreach (TokenBucketRateLimiter limiter in limiters)
        {
            limiter.Should().BeSameAs(firstLimiter, "Concurrent calls with same key should return the same limiter");
        }
    }
}