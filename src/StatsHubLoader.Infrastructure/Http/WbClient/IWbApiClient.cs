using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClient;

/// <summary>
/// HTTP client for interacting with the Wildberries API.
/// </summary>
public interface IWbApiClient
{
    /// <summary>
    /// Asynchronously fetches a list of product cards from the Wildberries API.
    /// </summary>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="CardDto"/> objects representing product cards.</returns>
    Task<List<CardDto>> FetchCardsAsync(
        WbAuthTokenInfo authToken, 
        IRateLimiterProvider limiterProvider, 
        CancellationToken cancellationToken);

    /// <summary>
    /// Asynchronously fetches a list of stock balances from the Wildberries API.
    /// </summary>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="BalanceInStockDto"/> objects representing stock balances.</returns>
    Task<List<BalanceInStockDto>> FetchBalancesInStocksAsync(
        WbAuthTokenInfo authToken, 
        IRateLimiterProvider limiterProvider, 
        CancellationToken cancellationToken);

    /// <summary>
    /// Asynchronously fetches a list of subjects from the Wildberries API.
    /// </summary>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="SubjectDto"/> objects representing subjects.</returns>
    Task<List<SubjectDto>> FetchSubjectsAsync(
        WbAuthTokenInfo authToken, 
        IRateLimiterProvider limiterProvider, 
        CancellationToken cancellationToken);

    /// <summary>
    /// Asynchronously fetches a list of questions from the Wildberries API.
    /// </summary>
    /// <param name="from">The date from which questions should be retrieved.</param>
    /// <param name="isAnswered">Indicates whether to fetch only answered questions (true) or unanswered questions (false).</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="QuestionDto"/> objects representing questions.</returns>
    Task<List<QuestionDto>> FetchQuestionsAsync(
        DateTime from,
        bool isAnswered,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    /// Asynchronously fetches a list of feedbacks from the Wildberries API.
    /// </summary>
    /// <param name="from">The date from which feedbacks should be retrieved.</param>
    /// <param name="isAnswered">Indicates whether to fetch only answered feedbacks (true) or unanswered feedbacks (false).</param>
    /// <param name="authToken">The authentication token for accessing the Wildberries API.</param>
    /// <param name="limiterProvider">The rate limiter provider to control the frequency of API requests.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the asynchronous operation.</param>
    /// <returns>A task that returns a list of <see cref="QuestionDto"/> objects representing questions.</returns>
    Task<List<FeedbackDto>> FetchFeedbacksAsync(
        DateTime from,
        bool isAnswered,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);




    /// <summary>
    /// Асинхронно получает список продаж из API маркетплейса за указанный период.
    /// </summary>
    /// <param name="authToken">Токен авторизации для доступа к API.</param>
    /// <param name="limiterProvider">Провайдер ограничения скорости запросов.</param>
    /// <param name="cancellationToken">Токен отмены для асинхронной операции.</param>
    /// <returns>Список объектов <see cref="OrderDto"/>, представляющих заказы.</returns>
    /// 
    Task<List<SalesReportDTO>> FetchSalesReportAsync(
        DateTime from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);


    /// <summary>
    /// Асинхронно получает список заказов из API маркетплейса за указанный период.
    /// </summary>
    /// <param name="authToken">Токен авторизации для доступа к API.</param>
    /// <param name="limiterProvider">Провайдер ограничения скорости запросов.</param>
    /// <param name="cancellationToken">Токен отмены для асинхронной операции.</param>
    /// <returns>Список объектов <see cref="OrderDto"/>, представляющих заказы.</returns>
    /// 
    Task<List<OrderDto>> FetchOrdersAsync(
        DateTime from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);



    Task<List<IncomeDTO>> FetchSupplyReportAsync(
        DateTime from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);
}