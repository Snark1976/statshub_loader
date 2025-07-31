using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
namespace StatsHubLoader.Infrastructure.Http.WbClients
{
    public interface IWbApiClient2
    {
        Task<List<Feedback>> FetchFeedbacksAsync(
           WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken);
        Task<List<Question>> FetchQuestionsAsync(
            WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken);
    }
}
