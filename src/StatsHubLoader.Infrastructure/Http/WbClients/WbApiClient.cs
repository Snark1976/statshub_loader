using System.Net.Http.Json;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClients;

public class WbApiClient(
    IHttpClientFactory httpClientFactory,
    ILogger<WbApiClient> logger
) : IWbApiClient
{
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");
    
    public async Task<List<CardDto>> FetchCardsAsync(string authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("content-api");
        HttpRequestMessage request = MakeCardsRequest(authToken, rateLimiter, null, null);

        logger.LogTrace("Sending request to {RequestUri}", request.RequestUri);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        CardsDto? cards = await response.Content.ReadFromJsonAsync<CardsDto>(cancellationToken);
        List<CardDto> result = cards?.Cards.ToList() ?? [];
        
        logger.LogDebug("Received response for {RequestUri} with status code {StatusCode}",
            request.RequestUri, response.StatusCode);

        return result;
    }

    private static HttpRequestMessage MakeCardsRequest(string authToken, TokenBucketRateLimiter rateLimiter, int? nmId, string? updatedAt)
    {
        const string uri = "https://content-api.wildberries.ru/content/v2/get/cards/list?locale=ru";
        string content = $$"""
                               {
                                 "settings": {
                                   "cursor": {
                                     "limit": 100
                                   },
                                   "filter": {
                                     "withPhoto": -1
                                   }
                                 }
                               }
                               """;
        HttpRequestMessage request = new(HttpMethod.Post, uri);
        request.Content = new StringContent(content, null, "application/json");
        request.Headers.Add("accept", "application/json");
        request.Headers.Add("Authorization", authToken);
        request.AddOptions(
            rateLimiter: rateLimiter,
            cacheKey: content + uri
        );
        return request;
    }
}