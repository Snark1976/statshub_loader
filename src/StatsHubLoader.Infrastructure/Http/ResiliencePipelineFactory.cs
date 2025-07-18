using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Fallback;
using Polly.Timeout;
using StatsHubLoader.Domain.Exceptions;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Factory for configuring resilience pipelines for HTTP requests.
/// </summary>
[SuppressMessage("ReSharper", "ConditionalAccessQualifierIsNonNullableAccordingToAPIContract")]
public class 
    ResiliencePipelineFactory(
    CustomHttpHandlerConfiguration config,
    ILogger<ResiliencePipelineFactory> logger)
{
    private static readonly ResiliencePropertyKey<int> AttemptNumberKey = new("AttemptNumber");

    /// <summary>
    /// Configures a resilience pipeline with retry and fallback strategies.
    /// </summary>
    /// <param name="builder">The resilience pipeline builder.</param>
    public void ConfigurePipeline(ResiliencePipelineBuilder<HttpResponseMessage> builder)
    {
        builder.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = config.MaxRetryAttemptsForRequest,
            Delay = TimeSpan.FromSeconds(config.RetryDelaySeconds),
            UseJitter = config.UseExponentialBackoff,
            BackoffType = config.UseExponentialBackoff ? DelayBackoffType.Exponential : DelayBackoffType.Linear,
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .Handle<TimeoutRejectedException>()
                .Handle<RateLimitExceededException>()
                .HandleResult(response => !response.RequestMessage!.GetSuccessStatusCodes(config).Contains((int)response.StatusCode)),
            OnRetry = args =>
            {
                string reason = args.Outcome.Exception?.Message ?? args.Outcome.Result?.StatusCode.ToString() ?? "Unknown";
                args.Context.Properties.Set(AttemptNumberKey, args.AttemptNumber + 1);
                logger.LogInformation("Retrying request {Attempt} of {MaxAttempts} after {Delay}ms due to {Reason}",
                    args.AttemptNumber + 1, config.MaxRetryAttemptsForRequest + 1, args.RetryDelay.TotalMilliseconds, reason);
                return ValueTask.CompletedTask;
            }
        });

        builder.AddFallback(new FallbackStrategyOptions<HttpResponseMessage>
        {
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .Handle<TimeoutRejectedException>()
                .Handle<RateLimitExceededException>()
                .HandleResult(response => !response.RequestMessage!.GetSuccessStatusCodes(config).Contains((int)response.StatusCode)),
            FallbackAction = args =>
            {
                string reason = args.Outcome.Exception?.Message ?? args.Outcome.Result?.StatusCode.ToString() ?? "Unknown";
                int attemptNumber = args.Context.Properties.TryGetValue(AttemptNumberKey, out int attempts) ? attempts : 1;
                if (attemptNumber < config.MaxRetryAttemptsForRequest)
                {
                    return ValueTask.FromResult(args.Outcome);
                }
                logger.LogWarning("Fallback triggered after {Attempts} attempts due to {Reason}", attemptNumber, reason);
                throw new MarketplaceApiClientFallbackException(
                    $"Failed to get successful response after {config.MaxRetryAttemptsForRequest} retries: {reason}", 
                    args.Outcome.Exception, args.Outcome.Result);
            }
        });
    }
}