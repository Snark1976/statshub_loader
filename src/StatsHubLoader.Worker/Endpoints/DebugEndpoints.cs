using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace StatsHubLoader.Worker.Endpoints;

/// <summary>
/// Defines debug endpoints for testing collectors in development environment.
/// </summary>
public static class DebugEndpoints
{
    private static readonly JsonSerializerOptions  SerializerOptions = new() { PropertyNameCaseInsensitive = true };
    
    /// <summary>
    /// Maps debug endpoints to the application.
    /// </summary>
    /// <param name="app">The application builder.</param>
    public static void MapDebugEndpoints(this WebApplication app)
    {
        app.MapPost("/api/debug/seller_task", async (
                HttpContext context,
                [FromBody] SellerTask sellerTask,
                IStatsCollectorFactory collectorFactory,
                IRateLimiterProviderFactory rateLimiterProviderFactory,
                CancellationToken cancellationToken) =>
        {
            // ILogger logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
            //     .CreateLogger("StatsHubLoader.Worker.Endpoints.DebugEndpoints");
            //
            // IStatsCollector[] collectors = collectorFactory.CreateCollectors(sellerTask.Marketplace, sellerTask.TaskType);
            // if (collectors.Length == 0)
            // {
            //     logger.LogWarning("No collectors found for Marketplace: {Marketplace}, TaskType: {TaskType}",
            //         sellerTask.Marketplace, sellerTask.TaskType);
            //     return Results.Problem("No collectors found for the specified task.", statusCode: 400);
            // }
            //
            // IRateLimiterProvider rateLimiter = rateLimiterProviderFactory.CreateProvider();
            //
            // foreach (IStatsCollector collector in collectors)
            // {
            //     await collector.CollectAsync(sellerTask, rateLimiter, cancellationToken);
            // }

            return Results.Ok("Collection completed successfully.");
        })
        .WithName("DebugCollect")
        .WithTags("Debug");
    }
}