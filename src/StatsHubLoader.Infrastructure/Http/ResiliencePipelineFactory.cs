using Microsoft.Extensions.Logging;
using Polly;
using Polly.Fallback;
using Polly.Retry;
using Polly.Timeout;
using StatsHubLoader.Domain.Exceptions;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Factory for configuring resilience pipelines for HTTP clients.
/// </summary>
public sealed class ResiliencePipelineFactory(
    CustomHttpHandlerConfiguration config,
    ILogger<ResiliencePipelineFactory> logger)
{
    /// <summary>
    /// Configures the resilience pipeline for the Marketplace API.
    /// </summary>
    /// <param name="builder">The resilience pipeline builder.</param>
    public void ConfigurePipeline(ResiliencePipelineBuilder<HttpResponseMessage> builder)
    {
        // Retry strategy for all unsuccessful requests
        builder.AddRetry(new RetryStrategyOptions<HttpResponseMessage>
        {
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .Handle<TimeoutRejectedException>()
                .HandleResult(response =>
                {
                    int[] allowed = response.RequestMessage?.GetSuccessStatusCodes(config) ?? config.DefaultSuccessStatusCodes;
                    return !allowed.Contains((int)response.StatusCode);
                }),
            MaxRetryAttempts = config.MaxRetryAttemptsForRequest,
            Delay = TimeSpan.FromSeconds(config.RetryDelaySeconds),
            BackoffType = config.UseExponentialBackoff ? DelayBackoffType.Exponential : DelayBackoffType.Constant,
            UseJitter = true,
            OnRetry = args =>
            {
                logger.LogDebug("Retrying request due to {Exception} or status {StatusCode}. Attempt {Attempt}/{MaxAttempts}",
                    args.Outcome.Exception?.Message,
                    args.Outcome.Result?.StatusCode,
                    args.AttemptNumber + 1,
                    config.MaxRetryAttemptsForRequest);
                args.Context.CancellationToken.ThrowIfCancellationRequested();
                return ValueTask.CompletedTask;
            }
        });

        // Fallback strategy after retries are exhausted
        builder.AddFallback(new FallbackStrategyOptions<HttpResponseMessage>
        {
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .Handle<TimeoutRejectedException>()
                .Handle<RateLimitExceededException>()
                .HandleResult(response =>
                {
                    int[] allowed = response.RequestMessage?.GetSuccessStatusCodes(config) ?? config.DefaultSuccessStatusCodes;
                    return !allowed.Contains((int)response.StatusCode);
                }),
            FallbackAction = args =>
            {
                string message = args.Outcome.Result != null
                    ? $"Failed to get successful response after {config.MaxRetryAttemptsForRequest} retries: {args.Outcome.Result.StatusCode}"
                    : $"Failed to get response after {config.MaxRetryAttemptsForRequest} retries: {args.Outcome.Exception?.Message ?? "Unknown error"}";
                logger.LogError("Fallback triggered: {Message}", message);
                throw new MarketplaceApiClientFallbackException(message, args.Outcome.Result);
            }
        });
    }
}