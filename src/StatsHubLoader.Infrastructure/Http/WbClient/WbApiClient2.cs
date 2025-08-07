using System.Collections.Specialized;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;
using System.Net.Http.Json;
using System.Threading.RateLimiting;
using System.Web;

namespace StatsHubLoader.Infrastructure.Http.WbClients;

internal class WbApiClient2(IHttpClientFactory httpClientFactory) : IWbApiClient2
{
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");
    private const string FeedbacksUri = "https://feedbacks-api.wildberries.ru/api/v1/feedbacks";
    private const string QuestionsUri = "https://feedbacks-api.wildberries.ru/api/v1/questions";
    private const string OrdersUri = "https://statistics-api.wildberries.ru/api/v1/supplier/orders";
    private const string PromotionCostsUri = "https://advert-api.wildberries.ru/adv/v1/upd";
    private const string SalesReportUri = "https://statistics-api.wildberries.ru/api/v1/supplier/sales";
    private const string SupplyReportUri = "https://statistics-api.wildberries.ru/api/v1/supplier/incomes";
    private const string FinancialReport = "https://statistics-api.wildberries.ru/api/v5/supplier/reportDetailByPeriod";
    private const string BaseAnalyticsUrl = "https://seller-analytics-api.wildberries.ru/api/v1";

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
    public async Task<List<SupplyReportDTO>> FetchSupplyReportAsync(
    DateTime dateFrom,
    WbAuthTokenInfo authToken,
    IRateLimiterProvider limiterProvider,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
        ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("reports");

        HttpRequestMessage request = MakeSupplyReportRequest(
            authToken: authToken,
            rateLimiter: rateLimiter,
            dateFrom: dateFrom);


        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);


        string rawResponse = await response.Content.ReadAsStringAsync(cancellationToken);

        List<SupplyReportDTO> reportData = await response.Content.ReadFromJsonAsync<List<SupplyReportDTO>>(cancellationToken)
            ?? throw new InvalidOperationException("Failed to deserialize supply report response");

        return reportData;
    }
    private static HttpRequestMessage MakeSupplyReportRequest(
        WbAuthTokenInfo authToken,
        TokenBucketRateLimiter rateLimiter,
        DateTime dateFrom)
    {

        UriBuilder uriBuilder = new(SupplyReportUri);
        NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);

        // Обязательный параметр
        query["dateFrom"] = dateFrom.ToString("yyyy-MM-ddTHH:mm:ssZ"); // RFC3339 format

        uriBuilder.Query = query.ToString();

        HttpRequestMessage request = new(HttpMethod.Get, uriBuilder.Uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        return request;
    }


    public async Task<List<SalesReportDTO>> FetchSalesReportAsync(
     DateTime dateFrom,
     WbAuthTokenInfo authToken,
     IRateLimiterProvider limiterProvider,
     CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
        ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("reports");

        HttpRequestMessage request = MakeSalesReportRequest(
            authToken: authToken,
            rateLimiter: rateLimiter,
            dateFrom: dateFrom,
            flag: null);


        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);


        string rawResponse = await response.Content.ReadAsStringAsync(cancellationToken);

        List<SalesReportDTO> reportData = await response.Content.ReadFromJsonAsync<List<SalesReportDTO>>(cancellationToken)
            ?? throw new InvalidOperationException("Failed to deserialize sales report response");

        return reportData;
    }
    private static HttpRequestMessage MakeSalesReportRequest(
       WbAuthTokenInfo authToken,
       TokenBucketRateLimiter rateLimiter,
       DateTime dateFrom,
       int? flag = null)
    {

        UriBuilder uriBuilder = new(SalesReportUri);
        NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);

        query["dateFrom"] = dateFrom.ToString("yyyy-MM-ddTHH:mm:ssZ");

        if (flag.HasValue)
        {
            query["flag"] = flag.Value.ToString();
        }

        uriBuilder.Query = query.ToString();

        HttpRequestMessage request = new(HttpMethod.Get, uriBuilder.Uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        return request;
    }

    public async Task<List<FinancialReportDTO>> FetchFinancialReportAsync(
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
            authToken: authToken,
            rateLimiter: rateLimiter,
            dateFrom: dateFrom,
            dateTo: dateTo,
            limit: 1000);


        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        List<FinancialReportDTO> reportData = await response.Content.ReadFromJsonAsync<List<FinancialReportDTO>>(cancellationToken)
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