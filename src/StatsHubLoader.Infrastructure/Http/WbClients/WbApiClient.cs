using Microsoft.Extensions.Logging;

namespace StatsHubLoader.Infrastructure.Http.WbClients;

public class WbApiClient(
    IHttpClientFactory httpClientFactory,
    ILogger<WbApiClient> logger
) : IWbApiClient
{
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");
    
    public async Task<HttpResponseMessage> GetOrdersAsync(string sellerId, CancellationToken cancellationToken)
    {
        HttpRequestMessage request = new(
            method: HttpMethod.Get, 
            requestUri: $"https://api.wildberries.ru/orders?sellerId={sellerId}");
        
        request.Options.Set(new HttpRequestOptionsKey<int[]>("SuccessStatusCodes"), [200]);

        logger.LogTrace("Sending request to {RequestUri}", request.RequestUri);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        logger.LogDebug("Received response for {RequestUri} with status code {StatusCode}",
            request.RequestUri, response.StatusCode);

        return response;
    }
}