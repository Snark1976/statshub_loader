using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Manages HTTP metrics for tracking request duration and total requests.
/// </summary>
public sealed class HttpMetrics
{
    private readonly Histogram<double> _requestDuration;
    private readonly Counter<long> _requestsTotal;

    public HttpMetrics()
    {
        Meter meter = new Meter("StatsHubLoader.Http", "1.0.0");
        _requestDuration = meter.CreateHistogram<double>(
            name: "http_request_duration_ms",
            unit: "ms",
            description: "Duration of HTTP requests in milliseconds"
        );
        _requestsTotal = meter.CreateCounter<long>(
            name: "http_requests_total",
            description: "Total number of HTTP requests"
        );
    }

    /// <summary>
    /// Records the duration and outcome of an HTTP request.
    /// </summary>
    /// <param name="request">The HTTP request message.</param>
    /// <param name="statusCode">The HTTP status code of the response.</param>
    /// <param name="isSuccess">Whether the request was successful based on success status codes.</param>
    /// <param name="durationMs">The duration of the request in milliseconds.</param>
    public void RecordRequest(HttpRequestMessage request, int statusCode, bool isSuccess, double durationMs)
    {
        TagList tags = new()
        {
            { "request_key", request.GetRequestKey() },
            { "status_code", statusCode.ToString() },
            { "is_success", isSuccess.ToString() }
        };
        _requestDuration.Record(durationMs, tags);
        _requestsTotal.Add(1, tags);
    }
}