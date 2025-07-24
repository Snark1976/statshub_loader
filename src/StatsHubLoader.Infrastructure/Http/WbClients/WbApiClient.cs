using System.Net.Http.Json;
using System.Text.Json.Nodes;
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
        List<CardDto> result = [];
        CardsDto? cards;
        int? nmId = null;
        string? updateAt = null;
        const int limit = 100; 
        
        do
        {
            HttpRequestMessage request = MakeCardsRequest(authToken, rateLimiter, limit, nmId, updateAt);

            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

            cards = await response.Content.ReadFromJsonAsync<CardsDto>(cancellationToken);
 
            result.AddRange(cards?.Cards.ToList() ?? []);
            nmId = cards?.CursorDto.NmID;
            updateAt = cards?.CursorDto.UpdatedAt;
        } while (cards is {CursorDto.Total: limit});
        
        return result;
    }

    private static HttpRequestMessage MakeCardsRequest(
        string authToken, TokenBucketRateLimiter rateLimiter, int limit, int? nmId, string? updatedAt)
    {
        const string uri = "https://content-api.wildberries.ru/content/v2/get/cards/list?locale=ru";
        JsonObject content = new()
        {
            ["settings"] = new JsonObject
            {
                ["cursor"] = new JsonObject
                {
                    ["limit"] = limit,
                },
                ["filter"] = new JsonObject { ["withPhoto"] = -1 }
            }
        };
        if (!string.IsNullOrEmpty(updatedAt))
            content["settings"]!["cursor"]!["updatedAt"] = updatedAt;
        if (nmId.HasValue)
            content["settings"]!["cursor"]!["nmID"] = nmId;
        HttpRequestMessage request = new(HttpMethod.Post, uri);
        request.Content = JsonContent.Create(content);
        request.Headers.Add("Authorization", authToken);
        request.AddOptions(
            rateLimiter: rateLimiter,
            cacheKey: content + uri
        );
        return request;
    }
}