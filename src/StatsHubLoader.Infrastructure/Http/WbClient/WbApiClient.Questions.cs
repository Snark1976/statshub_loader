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
    public async Task<List<QuestionDto>> FetchQuestionsAsync(
        DateTime from,
        bool isAnswered,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));
        ArgumentNullException.ThrowIfNull(limiterProvider, nameof(limiterProvider));

        TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("feedbacks");

        return await FetchQuestionsAsync(
            from: from,
            to: DateTime.UtcNow,
            isAnswered: isAnswered,
            authToken: authToken,
            rateLimiter,
            cancellationToken);
    }

    private async Task<List<QuestionDto>> FetchQuestionsAsync(
        DateTime from,
        DateTime to,
        bool isAnswered,
        WbAuthTokenInfo authToken,
        TokenBucketRateLimiter rateLimiter,
        CancellationToken cancellationToken)
    {
        Queue<(DateTime from, DateTime to)> intervals = new();
        intervals.Enqueue((from, to));

        List<QuestionDto> allQuestions = [];

        while (intervals.Count > 0)
        {
            (DateTime currentFrom, DateTime currentTo) = intervals.Dequeue();
            TimeSpan duration = currentTo - currentFrom;

            HttpRequestMessage request = MakeQuestionsRequest(
                authToken: authToken,
                rateLimiter: rateLimiter,
                isAnswered: isAnswered,
                dateFrom: currentFrom,
                dateTo: currentTo);

            HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            QuestionsDto questionsRoot = await response.Content.ReadFromJsonAsync<QuestionsDto>(cancellationToken)
                ?? throw new InvalidOperationException("Failed to deserialize questions response");

            if (questionsRoot.DataDto.Questions.Count < 10000 || duration < TimeSpan.FromSeconds(1))
            {
                allQuestions.AddRange(questionsRoot.DataDto.Questions);
            }
            else
            {
                DateTime middle = currentFrom + TimeSpan.FromTicks(duration.Ticks / 2);
                intervals.Enqueue((currentFrom, middle));
                intervals.Enqueue((middle, currentTo));
            }
        }

        return allQuestions;
    }

    private static HttpRequestMessage MakeQuestionsRequest(
        WbAuthTokenInfo authToken,
        TokenBucketRateLimiter rateLimiter,
        bool isAnswered,
        DateTime dateFrom,
        DateTime dateTo)
    {
        NameValueCollection query = HttpUtility.ParseQueryString(string.Empty);
        query["dateFrom"] = ((DateTimeOffset)dateFrom.ToUniversalTime()).ToUnixTimeSeconds().ToString();
        query["dateTo"] = ((DateTimeOffset)dateTo.ToUniversalTime()).ToUnixTimeSeconds().ToString();
        query["isAnswered"] = isAnswered.ToString().ToLower();
        query["take"] = "10000";
        query["skip"] = "0";
        query["order"] = "dateAsc";

        UriBuilder uriBuilder = new("https://feedbacks-api.wildberries.ru/api/v1/questions")
        {
            Query = query.ToString()
        };
        HttpRequestMessage request = new(HttpMethod.Get, uriBuilder.Uri);
        request.Headers.Add("Authorization", authToken.Token);
        request.AddOptions(rateLimiter, successStatusCodes: [200, 400]);

        return request;
    }
}