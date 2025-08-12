using System.Collections.Specialized;
using System.Net.Http.Json;
using System.Threading.RateLimiting;
using System.Web;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

internal class WbApiClient2(IHttpClientFactory httpClientFactory) : IWbApiClient2
{
    private const string PromotionCostsUri = "https://advert-api.wildberries.ru/adv/v1/upd";
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");


    public async Task<List<PromotionCostDto>> FetchPromotionCostsAsync(
        DateTime from,
        DateTime to,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
        ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("analytics");

        HttpRequestMessage request = MakePromotionCostsRequest(
            authToken,
            rateLimiter,
            from.ToString("yyyy-MM-dd"),
            to.ToString("yyyy-MM-dd"));

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        List<PromotionCostDto> updates = await response.Content.ReadFromJsonAsync<List<PromotionCostDto>>(cancellationToken)
                                         ?? throw new InvalidOperationException("Failed to deserialize promotion costs response");
        return updates;
    }


    public async Task<List<FinancialReportDto>> FetchFinancialReportAsync(
        DateTime dateFrom,
        DateTime dateTo,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
        ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("reports");

        HttpRequestMessage request = MakeFinancialReportRequest(
            authToken,
            rateLimiter,
            dateFrom,
            dateTo,
            1000);


        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        List<FinancialReportDto> reportData = await response.Content.ReadFromJsonAsync<List<FinancialReportDto>>(cancellationToken)
                                              ?? throw new InvalidOperationException("Failed to deserialize financial report response");

        return reportData;
    }

    private static HttpRequestMessage MakeFinancialReportRequest(
        WbAuthTokenInfo authToken,
        TokenBucketRateLimiter rateLimiter,
        DateTime dateFrom,
        DateTime dateTo,
        int? limit = null,
        int? rrdid = null)
    {
        const string baseUri = "https://statistics-api.wildberries.ru/api/v5/supplier/reportDetailByPeriod";

        UriBuilder uriBuilder = new(baseUri);
        NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);

        query["dateFrom"] = dateFrom.ToString("yyyy-MM-dd");
        query["dateTo"] = dateTo.ToString("yyyy-MM-dd");

        if (limit.HasValue)
            query["limit"] = limit.Value.ToString();

        if (rrdid.HasValue)
            query["rrdid"] = rrdid.Value.ToString();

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
        NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);
        query["from"] = from;
        query["to"] = to;

        uriBuilder.Query = query.ToString();

        HttpRequestMessage request = new(HttpMethod.Get, uriBuilder.Uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        return request;
    }
}