using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Extension methods for registering HTTP-related services in the dependency injection container.
/// </summary>
public static class HttpServiceCollectionExtensions
{
    /// <summary>
    /// Configures HTTP client services with resilience strategies for the Marketplace API.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddHttpServices(this IServiceCollection services)
    {
        services.AddSingleton<CustomHttpHandlerConfiguration>();
        services.AddSingleton<HttpMetrics>();
        services.AddTransient<CustomHttpHandler>();
        services.AddSingleton<ResiliencePipelineFactory>();
        services.AddSingleton<IRateLimiterPool, RateLimiterPool>();

        services.AddHttpClient("MarketplaceApiClient")
            .AddHttpMessageHandler<CustomHttpHandler>()
            .AddResilienceHandler("MarketplaceApiPipeline", (builder, context) =>
            {
                ResiliencePipelineFactory factory = context.ServiceProvider.GetRequiredService<ResiliencePipelineFactory>();
                factory.ConfigurePipeline(builder);
            });

        return services;
    }
}