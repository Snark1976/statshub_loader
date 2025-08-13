using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;

namespace StatsHubLoader.Worker.Endpoints;

/// <summary>
///     Defines debug endpoints for testing collectors in development environment.
/// </summary>
public static class DebugEndpoints
{
    /// <summary>
    ///     Maps debug endpoints to the application.
    /// </summary>
    /// <param name="app">The application builder.</param>
    public static void MapDebugEndpoints(this WebApplication app)
    {
        app.MapGet("/api/debug/sellerTask", async (
                IStatsCollectorFactory collectorFactory,
                IRateLimiterProviderFactory rateLimiterProviderFactory,
                string apiKey,
                string marketplace = "Wildberries",
                string taskType = "Base",
                string sellerId = "FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF",
                string metaData = "{\"SellerName\":\"Test seller\"}",
                CancellationToken cancellationToken = default) =>
            {
                if (!Guid.TryParse(sellerId, out Guid parsedSellerId)) return Results.Problem("Invalid SellerId format.", statusCode: 400);

                SellerTask sellerTask = new(marketplace, taskType, parsedSellerId, apiKey, metaData);

                IStatsCollector[] collectors = collectorFactory.CreateCollectors(sellerTask.Marketplace, sellerTask.TaskType);
                if (collectors.Length == 0)
                    return Results.Problem("No collectors found for the specified task.", statusCode: 400);

                IRateLimiterProvider rateLimiter = rateLimiterProviderFactory.CreateProvider();

                foreach (IStatsCollector collector in collectors) await collector.CollectAsync(sellerTask, rateLimiter, cancellationToken);

                return Results.Ok("SellerTask completed successfully. ");
            })
            .WithName("DebugSellerTask")
            .WithTags("Debug");

        app.MapGet("/api/debug/apiClient", async (
                HttpContext context,
                IRateLimiterProviderFactory rateLimiterProviderFactory,
                IServiceProvider serviceProvider,
                string methodName,
                string apiKey,
                string clientType = "WbApiClient",
                string marketplace = "Wildberries",
                string taskType = "Base",
                string sellerId = "FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF",
                string metaData = "{\"SellerName\":\"Test seller\"}",
                string? additionalParameters = null,
                CancellationToken cancellationToken = default) =>
            {
                ILogger logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("StatsHubLoader.Worker.Endpoints.DebugEndpoints");

                object? apiClient = clientType switch
                {
                    "WbApiClient" => serviceProvider.GetService<IWbApiClient>(),
                    "WbApiClient2" => serviceProvider.GetService<IWbApiClient2>(),
                    _ => null
                };
                if (apiClient is null)
                {
                    logger.LogWarning("Invalid client type: {ClientType}", clientType);
                    return Results.Problem("Invalid client type.", statusCode: 400);
                }

                MethodInfo? method = apiClient.GetType().GetMethod(methodName);
                if (method is null)
                {
                    logger.LogWarning("No method found: {MethodName} for client type: {ClientType}", methodName, clientType);
                    return Results.Problem("No method found with the specified name.", statusCode: 400);
                }

                if (!Guid.TryParse(sellerId, out Guid parsedSellerId))
                {
                    logger.LogWarning("Invalid SellerId format: {SellerId}", sellerId);
                    return Results.Problem("Invalid SellerId format.", statusCode: 400);
                }

                SellerTask sellerTask = new(marketplace, taskType, parsedSellerId, apiKey, metaData);

                IRateLimiterProvider rateLimiterProvider = rateLimiterProviderFactory.CreateProvider();
                object?[]? invokeParams =
                    PrepareMethodParameters(method, sellerTask, rateLimiterProvider, additionalParameters, logger, cancellationToken);
                if (invokeParams is null)
                {
                    logger.LogWarning("Failed to prepare parameters for method: {MethodName}", methodName);
                    return Results.Problem("Invalid parameter format or missing required parameters.", statusCode: 400);
                }

                Task task = (Task)method.Invoke(apiClient, invokeParams)!;
                await task.ConfigureAwait(false);
                object? result = task.GetType().GetProperty("Result")?.GetValue(task);
                return Results.Ok(result);
            })
            .WithName("DebugApiClient")
            .WithTags("Debug");
    }

    /// <summary>
    ///     Prepares parameters for invoking a method on an API client.
    /// </summary>
    /// <param name="method">The method to invoke.</param>
    /// <param name="sellerTask">The seller task containing authentication information.</param>
    /// <param name="rateLimiterProvider">The rate limiter provider for API requests.</param>
    /// <param name="parameters">Optional JSON string of parameters in key:value format.</param>
    /// <param name="logger">The logger for error reporting.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>An array of parameters for method invocation, or null if parameters are invalid.</returns>
    private static object?[]? PrepareMethodParameters(
        MethodInfo method,
        SellerTask sellerTask,
        IRateLimiterProvider rateLimiterProvider,
        string? parameters,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string> paramDict = new();
        if (!string.IsNullOrEmpty(parameters))
            try
            {
                paramDict = JsonSerializer.Deserialize<Dictionary<string, string>>(parameters)
                            ?? throw new JsonException("Deserialized parameters are null.");
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Failed to parse parameters: {Parameters}", parameters);
                return null;
            }

        ParameterInfo[] methodParams = method.GetParameters();
        object?[] invokeParams = new object?[methodParams.Length];

        for (int i = 0; i < methodParams.Length; i++)
        {
            ParameterInfo param = methodParams[i];
            try
            {
                invokeParams[i] = param.ParameterType switch
                {
                    { } t when t == typeof(WbAuthTokenInfo) => WbAuthTokenInfo.GetInfo(sellerTask),
                    { } t when t == typeof(IRateLimiterProvider) => rateLimiterProvider,
                    { } t when t == typeof(CancellationToken) => cancellationToken,
                    _ => paramDict.TryGetValue(param.Name!, out string? value)
                        ? ConvertValue(value, param.ParameterType)
                        : param.IsOptional
                            ? param.DefaultValue
                            : throw new InvalidOperationException($"Missing parameter: {param.Name}")
                };
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Invalid value for parameter: {ParameterName}", param.Name);
                return null;
            }
        }

        return invokeParams;
    }
    
    private static object? ConvertValue(string value, Type targetType)
    {
        try
        {
            return Convert.ChangeType(value, targetType);
        }
        catch
        {
            MethodInfo? parseMethod = targetType.GetMethod("Parse", [typeof(string)]);
            if (parseMethod != null && parseMethod.IsStatic)
            {
                return parseMethod.Invoke(null, [value]);
            }

            if (targetType.IsEnum)
                return Enum.Parse(targetType, value, ignoreCase: true);

            throw;
        }
    }
}