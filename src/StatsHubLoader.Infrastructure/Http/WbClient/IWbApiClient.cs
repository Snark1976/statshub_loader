using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

/// <summary>
///     HTTP client for interacting with the Wildberries API.
/// </summary>
public interface IWbApiClient
{
    /// <summary>
    ///     Asynchronously fetches a list of product cards from the Wildberries API.
    /// </summary>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="CardDto" /> objects representing product cards.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<CardDto>> FetchCardsAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a list of stock balances from the Wildberries API.
    /// </summary>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="BalanceInStockDto" /> objects representing stock balances.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<BalanceInStockDto>> FetchBalancesInStocksAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a list of subjects from the Wildberries API.
    /// </summary>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="SubjectDto" /> objects representing product categories and their hierarchy.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<SubjectDto>> FetchSubjectsAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a list of questions from the Wildberries API.
    /// </summary>
    /// <param name="from">The start date from which questions should be retrieved.</param>
    /// <param name="isAnswered">Indicates whether to fetch only answered questions (true) or unanswered questions (false).</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="QuestionDto" /> objects representing customer questions.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<QuestionDto>> FetchQuestionsAsync(
        DateTime from,
        bool isAnswered,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a list of feedbacks from the Wildberries API.
    /// </summary>
    /// <param name="from">The start date from which feedbacks should be retrieved.</param>
    /// <param name="isAnswered">Indicates whether to fetch only answered feedbacks (true) or unanswered feedbacks (false).</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="FeedbackDto" /> objects representing customer feedbacks.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<FeedbackDto>> FetchFeedbacksAsync(
        DateTime from,
        bool isAnswered,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a list of ad campaign information from the Wildberries API.
    /// </summary>
    /// <param name="from">The start date from which campaigns are selected based on their last activity date.</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="AdvertInfoDto" /> objects representing ad campaign details.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<AdvertInfoDto>> FetchAdInfoAsync(
        DateTimeOffset from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously retrieves the Wildberries advertising API configuration.
    /// </summary>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns an <see cref="AdvertConfigDto" /> object representing the advertising API configuration.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<AdvertConfigDto> FetchAdConfigAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a list of ad campaign statistics from the Wildberries API.
    /// </summary>
    /// <param name="content">List of ad campaign IDs and dates for which statistics are requested.</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="AdvertFullStatDto" /> objects representing ad campaign statistics.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<AdvertFullStatDto>> FetchAdFullStatsAsync(
        List<AdvertIdWithDates> content,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches the acceptance report from the Wildberries API for a specified date range.
    /// </summary>
    /// <param name="from">The start date of the period for retrieving the acceptance report.</param>
    /// <param name="to">The end date of the period for retrieving the acceptance report.</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="AcceptanceDto" /> objects representing the acceptance report data.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<AcceptanceDto>> FetchAcceptanceReportAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a sales report from the Wildberries API for a specified period.
    /// </summary>
    /// <param name="from">The start date of the period for retrieving the sales report.</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="SalesReportDto" /> objects representing sales report data.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<SalesReportDto>> FetchSalesReportAsync(
        DateTime from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a list of orders from the Wildberries API for a specified period.
    /// </summary>
    /// <param name="from">The start date of the period for retrieving orders.</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="OrderDto" /> objects representing orders.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<OrderDto>> FetchOrdersAsync(
        DateTime from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    ///     Asynchronously fetches a list of income records from the Wildberries API for a specified period.
    /// </summary>
    /// <param name="from">The start date of the period for retrieving income records.</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="IncomeDto" /> objects representing income records.</returns>
    /// <exception cref="HttpRequestException">Thrown when the API request fails due to network or server issues.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled via the cancellation token.</exception>
    Task<List<IncomeDto>> FetchIncomesAsync(
        DateTime from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);
}