using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClients;

/// <summary>
/// HTTP client for interacting with the Wildberries API.
/// </summary>
public interface IWbApiClient
{
    Task<List<CardDto>> FetchCardsAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken);

    Task<List<BalanceInStockDto>> FetchBalancesInStocksAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken);

    Task<List<SubjectDto>> FetchSubjectsAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken);
}