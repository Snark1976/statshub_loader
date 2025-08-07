using System.Net.Http.Json;
using System.Threading.RateLimiting;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Domain.Enums;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

public partial class WbApiClient
{
    private static readonly AdCampaignStatus[] ProcessedStatuses = 
        [
            AdCampaignStatus.Archive, 
            AdCampaignStatus.Active, 
            AdCampaignStatus.Pause
        ];

    public async Task<List<AdvertInfoDto>> FetchAdInfoAsync(
        DateTimeOffset from, WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        AdvertListsDto advertLists = await FetchAdvListAsync(authToken, limiterProvider, cancellationToken);
        List<int> ads = advertLists.Adverts
            .Where(advertList => ProcessedStatuses.Contains((AdCampaignStatus)advertList.Status))
            .SelectMany(x => x.AdvertList)
            .Where(advBaseInfo => advBaseInfo.ChangeTime > from)
            .Select(ad => ad.AdvertId)
            .ToList();
        List<AdvertInfoDto> adsInfo = await FetchAdInfoAsync(from, ads, authToken, limiterProvider, cancellationToken);
        return adsInfo;
    }
    
    public async Task<AdvertConfigDto> FetchAdConfigAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("promotion_config");
        HttpRequestMessage request = new(HttpMethod.Get, "https://advert-api.wildberries.ru/adv/v0/config");
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter, cacheKey: "promotion_config", cacheTtlSeconds: 60 * 60);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        
        return await response.Content.ReadFromJsonAsync<AdvertConfigDto>(cancellationToken)
                                          ?? throw new InvalidOperationException("Failed to deserialize response into AdvertConfigDto");
    }

    public async Task<List<AdvertFullStatDto>> FetchAdFullStatsAsync(
        List<AdvertIdWithDates> content, WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("promotion_fullstats");
        HttpRequestMessage request = new(HttpMethod.Post, "https://advert-api.wildberries.ru/adv/v2/fullstats");
        request.Content = JsonContent.Create(content);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        
        return await response.Content.ReadFromJsonAsync<List<AdvertFullStatDto>>(cancellationToken)
                        ?? throw new InvalidOperationException("Failed to deserialize response into FullStatsDto");
    }

    private async Task<AdvertListsDto> FetchAdvListAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("promotion_count");
        HttpRequestMessage request = new(HttpMethod.Get, "https://advert-api.wildberries.ru/adv/v1/promotion/count");
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        return await response.Content.ReadFromJsonAsync<AdvertListsDto>(cancellationToken)
                         ?? throw new InvalidOperationException("Failed to deserialize response into AdvertListsDto");
    }

    private async Task<List<AdvertInfoDto>> FetchAdInfoAsync(
        DateTimeOffset from, List<int> adIds, WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("promotion_adverts");
        IEnumerable<Task<List<AdvertInfoDto>>> tasks = adIds.Chunk(50).Select(async chunk =>
        {
            HttpRequestMessage request = new(HttpMethod.Post, "https://advert-api.wildberries.ru/adv/v1/promotion/adverts");
            request.Content = JsonContent.Create(chunk);
            request.Headers.Add("Authorization", authToken.Token);
            request.AddOptions(rateLimiter, successStatusCodes: [200, 400]);

            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<List<AdvertInfoDto>>(cancellationToken)
                   ?? throw new InvalidOperationException("Failed to deserialize response into AdvertInfoDto list");
        });
        List<AdvertInfoDto>[] results = await Task.WhenAll(tasks);
        
        return results.SelectMany(x => x).Where(x => x.EndTime > from).ToList();
    }
}