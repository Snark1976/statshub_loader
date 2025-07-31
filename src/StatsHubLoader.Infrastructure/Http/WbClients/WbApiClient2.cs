using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Exceptions;
using StatsHubLoader.Domain.Interfaces;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.RateLimiting;
using System.Web;
namespace StatsHubLoader.Infrastructure.Http.WbClients
{
    internal class WbApiClient2(IHttpClientFactory httpClientFactory) : IWbApiClient2
    {
        private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");
        private const string FeedbacksUri = "https://feedbacks-api.wildberries.ru/api/v1/feedbacks";
        private const string QuestionsUri = "https://feedbacks-api.wildberries.ru/api/v1/questions";
        public async Task<List<Feedback>> FetchFeedbacksAsync(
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

            FeedbackDTO feedbacksRoot = await response.Content.ReadFromJsonAsync<FeedbackDTO>(cancellationToken)
                ?? throw new InvalidOperationException("Failed to deserialize feedbacks response");

            List<Feedback> result = feedbacksRoot.Data?.Feedbacks?.ToList() ?? [];
            return result;
        }


        public async Task<List<Question>> FetchQuestionsAsync(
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


            List<Question> result = questionsRoot.Data?.Questions?.ToList() ?? [];
            return result;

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
    }
}
