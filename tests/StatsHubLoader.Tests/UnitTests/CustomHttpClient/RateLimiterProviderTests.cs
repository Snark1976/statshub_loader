using System.Threading.RateLimiting;
using FluentAssertions;
using StatsHubLoader.Domain.Entities;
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

        // Act
        TokenBucketRateLimiter limiter = provider.GetOrCreateLimiter("default"); // Create default limiter
        RateLimiterStatistics? stats = limiter.GetStatistics();

        // Assert
        limiter.Should().NotBeNull();
        stats.Should().NotBeNull();
        stats.CurrentAvailablePermits.Should().Be(1, "TokenLimit should be set to 1");
        RateLimitLease lease = await limiter.AcquireAsync();
        lease.IsAcquired.Should().BeTrue("Should acquire token when tokens are available");
        lease.Dispose();
    }

    [Fact]
    public void GetOrCreateLimiter_SameKey_ReturnsSameLimiter()
    {
        // Arrange
        RateLimiterProvider provider = new();
        const string key = "default";

        // Act
        TokenBucketRateLimiter limiter1 = provider.GetOrCreateLimiter(key);
        TokenBucketRateLimiter limiter2 = provider.GetOrCreateLimiter(key);

        // Assert
        limiter1.Should().BeSameAs(limiter2, "Same key should return the same limiter instance");
    }

    [Fact]
    public async Task GetOrCreateLimiter_ConcurrentAccess_ReturnsSameLimiter()
    {
        // Arrange
        RateLimiterProvider provider = new();
        const string key = "default";
        const int concurrentTasks = 10;
        Task<TokenBucketRateLimiter>[] tasks = new Task<TokenBucketRateLimiter>[concurrentTasks];

        // Act
        for (int i = 0; i < concurrentTasks; i++)
        {
            tasks[i] = Task.Run(() => provider.GetOrCreateLimiter(key));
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