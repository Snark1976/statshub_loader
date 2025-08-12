namespace StatsHubLoader.Infrastructure.Http;

/// <summary>
///     Represents a cached HTTP response with status code, content, headers, and content headers.
/// </summary>
public sealed record CachedResponse
{
    /// <summary>
    ///     The HTTP status code of the response.
    /// </summary>
    public int StatusCode { get; init; }

    /// <summary>
    ///     The content of the response as a byte array.
    /// </summary>
    public required byte[] Content { get; init; }

    /// <summary>
    ///     The headers of the response as a dictionary of header names to values.
    /// </summary>
    public Dictionary<string, string[]> Headers { get; init; } = new();

    /// <summary>
    ///     The content headers of the response as a dictionary of header names to values.
    /// </summary>
    public Dictionary<string, string[]> ContentHeaders { get; init; } = new();
}