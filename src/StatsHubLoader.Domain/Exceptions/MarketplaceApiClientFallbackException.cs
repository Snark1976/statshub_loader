namespace StatsHubLoader.Domain.Exceptions;

public class MarketplaceApiClientFallbackException(string message, HttpResponseMessage? response) : Exception(message)
{
    public HttpResponseMessage? Response { get; } = response;
}