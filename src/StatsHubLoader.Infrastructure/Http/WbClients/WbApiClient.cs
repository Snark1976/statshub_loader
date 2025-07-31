using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using System;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Threading.RateLimiting;

namespace StatsHubLoader.Infrastructure.Http.WbClients;

public class WbApiClient(IHttpClientFactory httpClientFactory) : IWbApiClient
{
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");

    private static readonly SemaphoreSlim FetchCardsSemaphore = new(1, 1);

    public async Task<List<CardDto>> FetchCardsAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        await FetchCardsSemaphore.WaitAsync(cancellationToken);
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
                HttpRequestMessage request = MakeCardsRequest(authToken, rateLimiter, limit, nmId, updateAt);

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
            FetchCardsSemaphore.Release();
        }
    }

    private static HttpRequestMessage MakeCardsRequest(
        WbAuthTokenInfo authToken, TokenBucketRateLimiter rateLimiter, int limit, int? nmId, string? updatedAt)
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
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(
            rateLimiter: rateLimiter,
            cacheKey: content.ToJsonString() + uri + authToken.SellerId //  Кешируем для данного селлера
        );
        return request;
    }
    
    public async Task<List<BalanceInStockDto>> FetchBalancesInStocksAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("statistics_stocks");
        string dateFrom = "2019-06-20";
        List<BalanceInStockDto> stocks = [];
        while (true)
        {
            HttpRequestMessage request = new(
                HttpMethod.Get, $"https://statistics-api.wildberries.ru/api/v1/supplier/stocks?dateFrom={dateFrom}");
            request.Headers.Add("Authorization", authToken.Token);
            request.AddOptions(rateLimiter);
            
            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

            List<BalanceInStockDto> pageWithStocks = await response.Content.ReadFromJsonAsync<List<BalanceInStockDto>>(cancellationToken)
                ?? throw new InvalidOperationException("Failed to deserialize response into BalanceInStockDto list");
            
            stocks.AddRange(pageWithStocks);
            
            if (pageWithStocks.Count == 0)
                return stocks;

            dateFrom = pageWithStocks.Last().LastChangeDate;
        }
    }
    
    public async Task<List<SubjectDto>> FetchSubjectsAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("content");
        List<SubjectDto> subjects = [];
        const int limit = 1000;
        int offset = 0;
        while (true)
        {
            string uri = $"https://content-api.wildberries.ru/content/v2/object/all?locale=ru&limit={limit}&offset={limit * offset++}";
            HttpRequestMessage request = new(
                HttpMethod.Get,uri);
            request.Headers.Add("Authorization", authToken.Token);
            request.AddOptions(
            rateLimiter: rateLimiter,
            cacheKey: uri,
            cacheTtlSeconds: 60*60);

            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

            SubjectsPageDto subjectsPageDto = await response.Content.ReadFromJsonAsync<SubjectsPageDto>(cancellationToken)
                          ?? throw new InvalidOperationException("Failed to deserialize response into SubjectsDto object");
            
            subjects.AddRange(subjectsPageDto.Subjects);

            if (subjectsPageDto.Subjects.Count == 0)
                return subjects;
        }
    }
}
