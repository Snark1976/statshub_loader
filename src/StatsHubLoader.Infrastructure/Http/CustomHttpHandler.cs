using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Exceptions;
using StatsHubLoader.Domain.Interfaces;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Custom HTTP message handler for handling rate limiting, caching, metrics, and request processing.
/// </summary>
public sealed class CustomHttpHandler(
    CustomHttpHandlerConfiguration configuration,
    HttpMetrics metrics,
    ICache cache,
    ILogger<CustomHttpHandler> logger
    ) : DelegatingHandler
{
    /// <summary>
    /// Sends an HTTP request with rate limiting, caching, and metrics.
    /// </summary>
    /// <param name="request">The HTTP request message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning the HTTP response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stopwatch stopwatch = new();
        try
        {
            (string? cacheKey, HttpResponseMessage? cachedResponse) = await TryGetFromCacheAsync(request,  cancellationToken);
            if (cachedResponse != null)
            {
                // No metrics for cache hits as per requirements
                return cachedResponse;
            }
            await ApplyRateLimitingAsync(request, cancellationToken);
            stopwatch.Start();
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
            stopwatch.Stop();
            //TODO Добавить обработку хедеров лимитов запросов при реализации отдельного клиента для WB:
            //https://dev.wildberries.ru/openapi/api-information#tag/Vvedenie/Limity-zaprosov
            bool isSuccess = request.GetSuccessStatusCodes(configuration).Contains((int)response.StatusCode);
            logger.LogDebug("HTTP {Method} {Uri} returned {StatusCode} in {DurationMs}ms",
                request.Method, request.RequestUri, response.StatusCode, stopwatch.ElapsedMilliseconds);
            metrics.RecordRequest(request.GetRequestKey(), (int)response.StatusCode, isSuccess, stopwatch.ElapsedMilliseconds);
            if (isSuccess && cacheKey is not null)
                await CacheResponseAsync(response, cacheKey, request.GetCacheTtl(configuration), cancellationToken);
            return response;
        }
        catch (RateLimitExceededException ex)
        {
            logger.LogWarning(ex, "Request {RequestKey} failed due to rate limit: {Message}", request.GetRequestKey(), ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            HttpStatusCode statusCode = ex is HttpRequestException e
                ? e.StatusCode ?? HttpStatusCode.InternalServerError
                : HttpStatusCode.InternalServerError;
            logger.LogWarning(ex, "Request {RequestKey} failed: {Message}", request.GetRequestKey(), ex.Message);
            metrics.RecordRequest(request.GetRequestKey(), (int)statusCode, false, stopwatch.ElapsedMilliseconds);
            throw;
        }
    }

    /// <summary>
    /// Attempts to retrieve a response from the cache if a cache key is provided.
    /// </summary>
    /// <param name="request">The HTTP request message.</param>
    /// <param name="cancellationToken"></param>
    /// <returns>A tuple containing the cache key and the cached response, if any.</returns>
    private async Task<(string? CacheKey, HttpResponseMessage? Response)> TryGetFromCacheAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? cacheKey = request.GetCacheKey();
        if (cacheKey == null)
        {
            logger.LogDebug("No cache key for request");
            return (null, null);
        }
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            byte[]? cachedData = await cache.GetAsync<byte[]>(cacheKey, cancellationToken);
            if (cachedData == null)
            {
                logger.LogDebug("Cache miss for key {CacheKey}", cacheKey);
                return (cacheKey, null);
            }
            HttpResponseMessage? cachedResponse = DeserializeHttpResponseMessage(cachedData);
            logger.LogDebug("Cache {CacheResult} for key {CacheKey}", cachedResponse is null ? "error" : "hit", cacheKey);
            return (cacheKey, cachedResponse);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to retrieve or deserialize cache for key {CacheKey}", cacheKey);
            return (cacheKey, null);
        }
    }

    /// <summary>
    /// Applies rate limiting to the request.
    /// </summary>
    private async Task ApplyRateLimitingAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = request.GetRateLimiter();
        string requestKey = request.GetRequestKey();
        int retryCount = 0;
        cancellationToken.ThrowIfCancellationRequested();
        RateLimitLease lease = await rateLimiter.AcquireAsync(1, cancellationToken);
        try
        {
            while (!lease.IsAcquired && retryCount < configuration.MaxRetryAttemptsForLimiter)
            {
                if (lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
                {
                    logger.LogDebug("Rate limit exceeded for {RequestKey}, retrying after {RetryAfterMs}ms, attempt {RetryCount}/{MaxRetries}",
                        requestKey, retryAfter.TotalMilliseconds, retryCount + 1, configuration.MaxRetryAttemptsForLimiter);
                    cancellationToken.ThrowIfCancellationRequested();
                    await Task.Delay((int)retryAfter.TotalMilliseconds, cancellationToken);
                    lease.Dispose();
                    lease = await rateLimiter.AcquireAsync(1, cancellationToken);
                    retryCount++;
                }
                else
                {
                    throw new RateLimitExceededException($"Rate limit exceeded for {requestKey}, no RetryAfter metadata");
                }
            }
            if (!lease.IsAcquired)
            {
                throw new RateLimitExceededException(
                    $"Rate limit exceeded for {requestKey} after {configuration.MaxRetryAttemptsForLimiter} retries");
            }
        }
        finally
        {
            lease.Dispose();
        }
    }

    /// <summary>
    /// Caches the response if a cache key and options are provided.
    /// </summary>
    private async Task CacheResponseAsync(HttpResponseMessage response, string cacheKey, int cacheTtlSeconds, CancellationToken cancellationToken)
    {
        try
        {
            DistributedCacheEntryOptions cacheOptions = new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(cacheTtlSeconds) };
            cancellationToken.ThrowIfCancellationRequested();
            byte[]? responseBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (responseBytes == null)
                throw new InvalidOperationException("Response content is null");
            CachedResponse cachedResponse = new()
            {
                StatusCode = (int)response.StatusCode,
                Content = responseBytes,
                Headers = response.Headers.ToDictionary(h => h.Key, h => h.Value.ToArray()),
                ContentHeaders = response.Content.Headers.ToDictionary(h => h.Key, h => h.Value.ToArray())
            };
            byte[] serializedResponse = JsonSerializer.SerializeToUtf8Bytes(cachedResponse);
            cancellationToken.ThrowIfCancellationRequested();
            await cache.SetAsync(cacheKey, serializedResponse, cacheOptions, cancellationToken);
            logger.LogInformation("Cached response for key {CacheKey} with expiry {Expiry}",
                cacheKey, cacheOptions.AbsoluteExpirationRelativeToNow?.ToString() ?? "none");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to cache response for key {CacheKey}", cacheKey);
        }
    }

    /// <summary>
    /// Deserializes a byte array into a HttpResponseMessage.
    /// </summary>
    /// <param name="data">The byte array to deserialize.</param>
    /// <returns>The deserialized HttpResponseMessage, or null if deserialization fails.</returns>
    private static HttpResponseMessage? DeserializeHttpResponseMessage(byte[]? data)
    {
        if (data is null)
            return null;
        CachedResponse? cachedResponse = JsonSerializer.Deserialize<CachedResponse>(data);
        if (cachedResponse == null)
            return null;
        HttpResponseMessage response = new((HttpStatusCode)cachedResponse.StatusCode)
        {
            Content = new ByteArrayContent(cachedResponse.Content)
        };
        foreach (KeyValuePair<string, string[]> header in cachedResponse.Headers)
        {
            response.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        foreach (KeyValuePair<string, string[]> header in cachedResponse.ContentHeaders)
        {
            response.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        return response;
    }
}