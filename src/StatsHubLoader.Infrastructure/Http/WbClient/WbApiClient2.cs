using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using System.Net.Http.Json;
using System.Threading.RateLimiting;
using System.Web;
using StatsHubLoader.Infrastructure.Http.WbClient;

namespace StatsHubLoader.Infrastructure.Http.WbClients;

internal class WbApiClient2(IHttpClientFactory httpClientFactory) : IWbApiClient2
{
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");
    private const string OrdersUri = "https://statistics-api.wildberries.ru/api/v1/supplier/orders";
    private const string PromotionCostsUri = "https://advert-api.wildberries.ru/adv/v1/upd";
        
    public async Task<List<OrderDto>> FetchOrdersAsync(
        DateTime from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
        ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("orders");

        HttpRequestMessage request = MakeOrdersRequest(
            authToken: authToken,
            rateLimiter: rateLimiter,
            dateFrom: from.ToString("yyyy-MM-ddTHH:mm:ss"));
        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        //var content = await response.Content.ReadAsStringAsync();
        //logger.LogInformation("Response content: {Content}", content);
        List<OrderDto> orders = await response.Content.ReadFromJsonAsync<List<OrderDto>>(cancellationToken)
                                ?? throw new InvalidOperationException("Failed to deserialize orders response");

        return orders;
    }


    public async Task<List<PromotionCostDto>> FetchPromotionCostsAsync(
        DateTime from,
        DateTime to,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
        ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("analytics");
            
        HttpRequestMessage request = MakePromotionCostsRequest(
            authToken: authToken,
            rateLimiter: rateLimiter,
            from: from.ToString("yyyy-MM-dd"),
            to: to.ToString("yyyy-MM-dd"));

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        List<PromotionCostDto> updates = await response.Content.ReadFromJsonAsync<List<PromotionCostDto>>(cancellationToken)
                                         ?? throw new InvalidOperationException("Failed to deserialize promotion costs response");
        return updates;
    }

    private static HttpRequestMessage MakeOrdersRequest(
        WbAuthTokenInfo authToken,
        TokenBucketRateLimiter rateLimiter,
        string dateFrom,
        int? flag = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(dateFrom, nameof(dateFrom));

        UriBuilder uriBuilder = new(OrdersUri);
        System.Collections.Specialized.NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);
        query["dateFrom"] = dateFrom;

        if (flag.HasValue)
            query["flag"] = flag.Value.ToString();

        uriBuilder.Query = query.ToString();

        HttpRequestMessage request = new(HttpMethod.Get, uriBuilder.Uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        return request;
    }

    private static HttpRequestMessage MakePromotionCostsRequest(
        WbAuthTokenInfo authToken,
        TokenBucketRateLimiter rateLimiter,
        string from,
        string to)
    {
        ArgumentException.ThrowIfNullOrEmpty(from, nameof(from));
        ArgumentException.ThrowIfNullOrEmpty(to, nameof(to));

        UriBuilder uriBuilder = new(PromotionCostsUri);
        System.Collections.Specialized.NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);
        query["from"] = from;
        query["to"] = to;

        uriBuilder.Query = query.ToString();

        HttpRequestMessage request = new(HttpMethod.Get, uriBuilder.Uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        return request;
    }
}