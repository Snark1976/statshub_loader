using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Threading.RateLimiting;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

public partial class WbApiClient
{
    private static readonly SemaphoreSlim FetchingCardsSemaphore = new(1, 1);

    public async Task<List<CardDto>> FetchCardsAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        List<CardDto>[] results = await Task.WhenAll( 
            FetchCardsAsync(true, authToken, limiterProvider, cancellationToken),
            FetchCardsAsync(false, authToken, limiterProvider, cancellationToken)
            );
       return results.SelectMany(x => x).ToList();
    }

    private async Task<List<CardDto>> FetchCardsAsync(
        bool fromTrash, WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        await FetchingCardsSemaphore.WaitAsync(cancellationToken);
        try
        {
            TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("content");
            List<CardDto> result = [];
            PageWithCardsDto pageWithCards;
            int? nmId = null;
            string? updateAt = null;
            const int limit = 100;

            do
            {
                HttpRequestMessage request = MakeCardsRequest(authToken, rateLimiter, fromTrash, limit, nmId, updateAt);
                HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
                pageWithCards = await response.Content.ReadFromJsonAsync<PageWithCardsDto>(cancellationToken)
                    ?? throw new InvalidOperationException("Failed to deserialize response into PageWithCardsDto object");
                result.AddRange(pageWithCards.Cards.ToList());
                nmId = pageWithCards.CursorDto.NmID;
                updateAt = pageWithCards.CursorDto.UpdatedAt;
            } while (pageWithCards.CursorDto.Total == limit);

            return result;
        }
        finally
        {
            FetchingCardsSemaphore.Release();
        }
    }

    private static HttpRequestMessage MakeCardsRequest(
        WbAuthTokenInfo authToken, TokenBucketRateLimiter rateLimiter, bool fromTrash, int limit, int? nmId, string? updatedAt)
    {
        string uri = $"https://content-api.wildberries.ru/content/v2/get/cards/{(fromTrash ? "trash" : "list")}?locale=ru";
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
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(
            rateLimiter: rateLimiter,
            cacheKey: content.ToJsonString() + uri + authToken.SellerId
        );
        return request;
    }
}