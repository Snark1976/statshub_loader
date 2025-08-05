using System.Collections.Specialized;
using System.Net.Http.Json;
using System.Threading.RateLimiting;
using System.Web;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

public partial class WbApiClient
{
    public async Task<List<FeedbackDto>> FetchFeedbacksAsync(
        DateTime from,
        bool isAnswered,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
        ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("feedbacks");
        
        List<FeedbackDto> allFeedbacks = [];
        const int  take = 5000;
        int page = 1;

        while (true)
        {
            HttpRequestMessage request = MakeFeedbacksRequest(authToken, rateLimiter, isAnswered, take, page++, from);

            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            RootFeedbackDto questionsRoot = await response.Content.ReadFromJsonAsync<RootFeedbackDto>(cancellationToken)
                ?? throw new InvalidOperationException("Failed to deserialize questions response");

            allFeedbacks.AddRange(questionsRoot.Data.Feedbacks);
            if (questionsRoot.Data.Feedbacks.Count < take)
            {
                return allFeedbacks;
            }
        }
    }

    private static HttpRequestMessage MakeFeedbacksRequest(
        WbAuthTokenInfo authToken,
        TokenBucketRateLimiter rateLimiter,
        bool isAnswered,
        int take,
        int page,
        DateTime dateFrom)
    {
        NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);
        query["dateFrom"] = ((DateTimeOffset)dateFrom.ToUniversalTime()).ToUnixTimeSeconds().ToString();
        query["isAnswered"] = isAnswered.ToString().ToLower();
        query["take"] = take.ToString();
        query["skip"] = (take * (page - 1)).ToString();
        query["order"] = "dateAsc";

        UriBuilder uriBuilder = new("https://feedbacks-api.wildberries.ru/api/v1/feedbacks")
        {
            Query = query.ToString()
        };
        HttpRequestMessage request = new(HttpMethod.Get, uriBuilder.Uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter);

        return request;
    }
}