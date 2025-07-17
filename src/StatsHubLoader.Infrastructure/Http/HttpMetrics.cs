using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
/// Interface for recording histogram metrics.
/// </summary>
public interface IMetricHistogram
{
    void Record(double value, TagList tags);
}

/// <summary>
/// Interface for recording counter metrics.
/// </summary>
public interface IMetricCounter
{
    void Add(long value, TagList tags);
}

/// <summary>
/// Adapter for System.Diagnostics.Metrics.Histogram to implement IMetricHistogram.
/// </summary>
public class MetricHistogramAdapter(Histogram<double> histogram) : IMetricHistogram
{
    public void Record(double value, TagList tags)
    {
        histogram.Record(value, tags);
    }
}

/// <summary>
/// Adapter for System.Diagnostics.Metrics.Counter to implement IMetricCounter.
/// </summary>
public class MetricCounterAdapter(Counter<long> counter) : IMetricCounter
{
    public void Add(long value, TagList tags)
    {
        counter.Add(value, tags);
    }
}

/// <summary>
/// Manages HTTP metrics for tracking request duration and total requests.
/// </summary>
public sealed class HttpMetrics(IMetricHistogram requestDuration, IMetricCounter requestsTotal)
{
    public HttpMetrics() : this(
        new MetricHistogramAdapter(
            new Meter("StatsHubLoader.Http", "1.0.0").CreateHistogram<double>(
                name: "http_request_duration_ms",
                unit: "ms",
                description: "Duration of HTTP requests in milliseconds")),
        new MetricCounterAdapter(
            new Meter("StatsHubLoader.Http", "1.0.0").CreateCounter<long>(
                name: "http_requests_total",
                description: "Total number of HTTP requests")))
    {
    }

    /// <summary>
    /// Records the duration and outcome of an HTTP request.
    /// </summary>
    /// <param name="requestKey">Key for stored metrics. Must not be null or empty.</param>
    /// <param name="statusCode">The HTTP status code of the response. Must be positive.</param>
    /// <param name="isSuccess">Whether the request was successful based on success status codes.</param>
    /// <param name="durationMs">The duration of the request in milliseconds. Must not be negative.</param>
    /// <exception cref="ArgumentNullException">Thrown when requestKey is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when statusCode is not positive or durationMs is negative.</exception>
    public void RecordRequest(string requestKey, int statusCode, bool isSuccess, double durationMs)
    { 
        ArgumentException.ThrowIfNullOrEmpty(requestKey, "Request key must not be null or empty.");
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(statusCode, 0, nameof(statusCode));
        ArgumentOutOfRangeException.ThrowIfLessThan(durationMs, 0, nameof(durationMs));

        TagList tags = new()
        {
            { "request_key", requestKey },
            { "status_code", statusCode.ToString() },
            { "is_success", isSuccess.ToString() }
        };
        requestDuration.Record(durationMs, tags);
        requestsTotal.Add(1, tags);
    }
}