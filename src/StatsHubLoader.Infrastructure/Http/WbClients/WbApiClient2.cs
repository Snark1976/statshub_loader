using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Exceptions;
using StatsHubLoader.Domain.Interfaces;
using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.RateLimiting;
using System.Web;
namespace StatsHubLoader.Infrastructure.Http.WbClients
{
    internal class WbApiClient2(IHttpClientFactory httpClientFactory, ILogger<WbApiClient2> logger) : IWbApiClient2
    {
        private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");
        private const string FeedbacksUri = "https://feedbacks-api.wildberries.ru/api/v1/feedbacks";
        private const string QuestionsUri = "https://feedbacks-api.wildberries.ru/api/v1/questions";
        private const string OrdersUri = "https://statistics-api.wildberries.ru/api/v1/supplier/orders";
        private const string PromotionCostsUri = "https://advert-api.wildberries.ru/adv/v1/upd";
        public async Task<List<RootFeedbackDTO>> FetchFeedbacksAsync(
            WbAuthTokenInfo authToken,
            IRateLimiterProvider limiterProvider,
            CancellationToken cancellationToken = default)
        {
            TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("feedbacks");

            HttpRequestMessage request = MakeFeedbacksRequest(
                    authToken: authToken,
                    rateLimiter: rateLimiter,
                    isAnswered: true,
                    take: 1000,
                    skip: 0);

            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

            RootFeedbackDTO feedbacksRoot = await response.Content.ReadFromJsonAsync<RootFeedbackDTO>(cancellationToken)
                ?? throw new InvalidOperationException("Failed to deserialize feedbacks response");

            List<RootFeedbackDTO> result = feedbacksRoot.Data?.Feedbacks?.ToList() ?? [];
            return result;
        }


        public async Task<List<QuestionDTO>> FetchQuestionsAsync(
            WbAuthTokenInfo authToken,
            IRateLimiterProvider limiterProvider,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
            ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));


            TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("feedbacks");

            HttpRequestMessage request = MakeQuestionsRequest(
                authToken: authToken,
                rateLimiter: rateLimiter,
                isAnswered: true,
                take: 1000,
                skip: 0);

            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            QuestionsDTO questionsRoot = await response.Content.ReadFromJsonAsync<QuestionsDTO>(cancellationToken)
                ?? throw new InvalidOperationException("Failed to deserialize questions response");


            List<QuestionDTO> result = questionsRoot.Data?.Questions?.ToList() ?? [];
            return result;

        }

        public async Task<List<OrderDTO>> FetchOrdersAsync(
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
            List<OrderDTO> orders = await response.Content.ReadFromJsonAsync<List<OrderDTO>>(cancellationToken)
                        ?? throw new InvalidOperationException("Failed to deserialize orders response");

            return orders;

        }


        public async Task<List<PromotionCostDTO>> FetchPromotionCostsAsync(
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



            string content = await response.Content.ReadAsStringAsync();
            List<PromotionCostDTO> updates = await response.Content.ReadFromJsonAsync<List<PromotionCostDTO>>(cancellationToken)
                 ?? throw new InvalidOperationException("Failed to deserialize promotion costs response");
            return updates;
                
        }


        private static HttpRequestMessage MakeFeedbacksRequest(
            WbAuthTokenInfo authToken,
            TokenBucketRateLimiter rateLimiter,
            bool isAnswered,
            int take,
            int skip,
            int? nmId = null,
            string? order = null,
            long? dateFrom = null,
            long? dateTo = null)
        {
            if (take <= 0) throw new ArgumentOutOfRangeException(nameof(take), "Take must be positive");
            if (skip < 0) throw new ArgumentOutOfRangeException(nameof(skip), "Skip cannot be negative");

            UriBuilder uriBuilder = new UriBuilder(FeedbacksUri);
            System.Collections.Specialized.NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);
            query["isAnswered"] = isAnswered.ToString().ToLower();
            query["take"] = take.ToString();
            query["skip"] = skip.ToString();

            if (nmId.HasValue)
                query["nmId"] = nmId.Value.ToString();

            if (!string.IsNullOrEmpty(order))
                query["order"] = Uri.EscapeDataString(order);

            if (dateFrom.HasValue)
                query["dateFrom"] = dateFrom.Value.ToString();

            if (dateTo.HasValue)
                query["dateTo"] = dateTo.Value.ToString();

            uriBuilder.Query = query.ToString();

            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, uriBuilder.Uri);
            request.Headers.Add("Authorization", authToken.Token);
            request.AddOptions(rateLimiter);

            return request;
        }


        private static HttpRequestMessage MakeQuestionsRequest(
            WbAuthTokenInfo authToken,
            TokenBucketRateLimiter rateLimiter,
            bool isAnswered,
            int take,
            int skip,
            int? nmId = null,
            string? order = null,
            int? dateFrom = null,
            int? dateTo = null)
        {
            if (take <= 0) throw new ArgumentOutOfRangeException(nameof(take), "Take must be positive");
            if (skip < 0) throw new ArgumentOutOfRangeException(nameof(skip), "Skip cannot be negative");

            UriBuilder uriBuilder = new(QuestionsUri);
            System.Collections.Specialized.NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);
            query["isAnswered"] = isAnswered.ToString().ToLower();
            query["take"] = take.ToString();
            query["skip"] = skip.ToString();

            if (nmId.HasValue)
                query["nmId"] = nmId.Value.ToString();

            if (!string.IsNullOrEmpty(order))
                query["order"] = Uri.EscapeDataString(order);

            if (dateFrom.HasValue)
                query["dateFrom"] = dateFrom.Value.ToString();

            if (dateTo.HasValue)
                query["dateTo"] = dateTo.Value.ToString();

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
            ArgumentNullException.ThrowIfNullOrEmpty(dateFrom, nameof(dateFrom));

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
            ArgumentNullException.ThrowIfNullOrEmpty(from, nameof(from));
            ArgumentNullException.ThrowIfNullOrEmpty(to, nameof(to));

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
}
