using System.Net.Http.Json;
using System.Threading.RateLimiting;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

public partial class WbApiClient
{
    private static readonly SemaphoreSlim FetchingSubjectsSemaphore = new(1, 1);

    public async Task<List<SubjectDto>> FetchSubjectsAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        await FetchingSubjectsSemaphore.WaitAsync(cancellationToken);
        try
        {
            TokenBucketRateLimiter rateLimiter = limiterProvider.GetOrCreateLimiter("content");
            List<SubjectDto> subjects = [];
            const int limit = 1000;
            int offset = 0;
            while (true)
            {
                string uri = $"https://content-api.wildberries.ru/content/v2/object/all?locale=ru&limit={limit}&offset={limit * offset++}";
                HttpRequestMessage request = new(HttpMethod.Get, uri);
                request.Headers.Add("Authorization", authToken.Token);
                request.AddOptions(
                    rateLimiter: rateLimiter,
                    cacheKey: uri,
                    cacheTtlSeconds: 60 * 60);

                HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
                SubjectsPageDto subjectsPageDto = await response.Content.ReadFromJsonAsync<SubjectsPageDto>(cancellationToken)
                                                  ?? throw new InvalidOperationException("Failed to deserialize response into SubjectsDto object");

                if (subjectsPageDto.Subjects.Count == 0)
                    return subjects;

                subjects.AddRange(subjectsPageDto.Subjects);
            }
        }
        finally
        {
            FetchingSubjectsSemaphore.Release();
        }
    }
}