using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Threading.RateLimiting;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

public partial class WbApiClient
{
    public async Task<List<AcceptanceDto>> FetchAcceptanceReportAsync(
        DateTimeOffset from, DateTimeOffset to, WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        string taskId = await CreateReportAsync(from, to, authToken, limiterProvider, cancellationToken);

        while (!cancellationToken.IsCancellationRequested)
            // Частотой запросов управляет лимитер
            if (await CheckReportAsync(taskId, authToken, limiterProvider, cancellationToken))
                break;

        return await FetchReportAsync(taskId, authToken, limiterProvider, cancellationToken);
    }

    private async Task<string> CreateReportAsync(
        DateTimeOffset from, DateTimeOffset to, WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("acceptance_report_create");
        string dateFrom = TimeZoneInfo.ConvertTime(from.UtcDateTime, _moscowZone).ToString("yyyy-MM-dd");
        string dateTo = TimeZoneInfo.ConvertTime(to.UtcDateTime, _moscowZone).ToString("yyyy-MM-dd");
        string uri = $"https://seller-analytics-api.wildberries.ru/api/v1/acceptance_report?dateFrom={dateFrom}&dateTo={dateTo}";
        HttpRequestMessage request = new(HttpMethod.Get, uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        JsonNode json = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken)
                        ?? throw new InvalidOperationException("Failed to deserialize response into taskId");

        return json["data"]!["taskId"]!.ToString();
    }

    private async Task<bool> CheckReportAsync(
        string taskId, WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("acceptance_report_check");
        string uri = $"https://seller-analytics-api.wildberries.ru/api/v1/acceptance_report/tasks/{taskId}/status";
        HttpRequestMessage request = new(HttpMethod.Get, uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        JsonNode json = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken)
                        ?? throw new InvalidOperationException("Failed to deserialize response into report status");

        return json["data"]!["id"]!.ToString() == taskId && json["data"]!["status"]!.ToString() == "done";
    }

    private async Task<List<AcceptanceDto>> FetchReportAsync(
        string taskId, WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("acceptance_report_download");
        string uri = $"https://seller-analytics-api.wildberries.ru/api/v1/acceptance_report/tasks/{taskId}/download";
        HttpRequestMessage request = new(HttpMethod.Get, uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        return await response.Content.ReadFromJsonAsync<List<AcceptanceDto>>(cancellationToken)
               ?? throw new InvalidOperationException("Failed to deserialize response into acceptance report");
    }
}