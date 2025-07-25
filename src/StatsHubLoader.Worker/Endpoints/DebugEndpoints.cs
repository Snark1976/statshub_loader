using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;
using StatsHubLoader.Infrastructure.Http.WbClients;

namespace StatsHubLoader.Worker.Endpoints;

/// <summary>
/// Defines debug endpoints for testing collectors in development environment.
/// </summary>
public static class DebugEndpoints
{
    /// <summary>
    /// Maps debug endpoints to the application.
    /// </summary>
    /// <param name="app">The application builder.</param>
    public static void MapDebugEndpoints(this WebApplication app)
    {
        app.MapPost("/api/debug/sellerTask", async (
                HttpContext context,
                [FromBody] SellerTask sellerTask,
                IStatsCollectorFactory collectorFactory,
                IRateLimiterProviderFactory rateLimiterProviderFactory,
                CancellationToken cancellationToken) =>
        {
            ILogger logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("StatsHubLoader.Worker.Endpoints.DebugEndpoints");
            
            IStatsCollector[] collectors = collectorFactory.CreateCollectors(sellerTask.Marketplace, sellerTask.TaskType);
            if (collectors.Length == 0)
            {
                logger.LogWarning("No collectors found for Marketplace: {Marketplace}, TaskType: {TaskType}",
                    sellerTask.Marketplace, sellerTask.TaskType);
                return Results.Problem("No collectors found for the specified task.", statusCode: 400);
            }

            IRateLimiterProvider rateLimiter = rateLimiterProviderFactory.CreateProvider();

            foreach (IStatsCollector collector in collectors)
            {
                await collector.CollectAsync(sellerTask, rateLimiter, cancellationToken);
            }

            return Results.Ok("Collection completed successfully.");
        })
        .WithName("DebugSellerTask")
        .WithTags("Debug");
        
        app.MapGet("/api/debug/wbApiClient", async (
                [FromQuery] string wbAuthToken,
                [FromQuery] string methodName,
                IRateLimiterProviderFactory rateLimiterProviderFactory,
                IWbApiClient wbApiClient,
                CancellationToken cancellationToken) =>
        {
            IRateLimiterProvider rateLimiterProvider = rateLimiterProviderFactory.CreateProvider();
            
            MethodInfo? method = wbApiClient.GetType().GetMethod(methodName);

            if (method is null)
                return Results.Problem("No method found with the specified name.", statusCode: 400);
            
            WbAuthTokenInfo wbAuthTokenInfo = WbAuthTokenInfo.GetInfo(wbAuthToken);
            Task task = (Task)method.Invoke(wbApiClient, [wbAuthTokenInfo, rateLimiterProvider, cancellationToken])!;

            await task.ConfigureAwait(false);

            PropertyInfo? resultProperty = task.GetType().GetProperty("Result");
            object? result = resultProperty?.GetValue(task);
            
            return Results.Ok(result);
        })
        .WithName("DebugWbApiClient")
        .WithTags("Debug");
    }
}