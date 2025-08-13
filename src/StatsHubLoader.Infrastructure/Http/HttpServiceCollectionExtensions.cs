using Microsoft.Extensions.DependencyInjection;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;
using WbApiClient = StatsHubLoader.Infrastructure.Http.WbClient.WbApiClient;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
///     Extension methods for registering HTTP-related services in the dependency injection container.
/// </summary>
public static class HttpServiceCollectionExtensions
{
    /// <summary>
    ///     Configures HTTP client services with resilience strategies for the Marketplace API.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddHttpClientServices(this IServiceCollection services)
    {
        services.AddSingleton<CustomHttpHandlerConfiguration>();
        services.AddSingleton<HttpMetrics>();
        services.AddSingleton<ResiliencePipelineFactory>();
        services.AddSingleton<IRateLimiterProviderFactory, RateLimiterProviderFactory>();

        services.AddTransient<CustomHttpHandler>();

        services.AddHttpClient("MarketplaceApiClient", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(300);
            })
            .AddHttpMessageHandler<CustomHttpHandler>()
            .AddResilienceHandler("MarketplaceApiPipeline", (builder, context) =>
            {
                ResiliencePipelineFactory factory = context.ServiceProvider.GetRequiredService<ResiliencePipelineFactory>();
                factory.ConfigurePipeline(builder);
            });
        
        services.AddTransient<IWbApiClient, WbApiClient>();
        services.AddTransient<IWbApiClient2, WbApiClient2>();

        return services;
    }
}