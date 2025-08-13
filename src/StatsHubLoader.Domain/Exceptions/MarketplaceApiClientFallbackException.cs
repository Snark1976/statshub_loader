namespace StatsHubLoader.Domain.Exceptions;

/// <summary>
///     Exception thrown when the HTTP client fails to get a response after maximum retry attempts.
/// </summary>
public class MarketplaceApiClientFallbackException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="MarketplaceApiClientFallbackException" /> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="response">The HTTP response message, if available.</param>
    public MarketplaceApiClientFallbackException(string message, HttpResponseMessage? response = null)
        : base(message)
    {
        Response = response;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="MarketplaceApiClientFallbackException" /> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    /// <param name="response">The HTTP response message, if available.</param>
    public MarketplaceApiClientFallbackException(string message, Exception? innerException, HttpResponseMessage? response = null)
        : base(message, innerException)
    {
        Response = response;
    }

    /// <summary>
    ///     Gets the HTTP response message associated with the exception, if available.
    /// </summary>
    public HttpResponseMessage? Response { get; }
}