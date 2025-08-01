using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.Http.WbClients;

/// <summary>
/// Интерфейс для взаимодействия с API маркетплейса (Wildberries).
/// Предоставляет методы для получения данных об отзывах, вопросах, заказах и расходах на продвижение.
/// </summary>
public interface IWbApiClient2
{
    /// <summary>
    /// Асинхронно получает список отзывов (feedback) из API маркетплейса.
    /// </summary>
    /// <param name="authToken">Токен авторизации для доступа к API.</param>
    /// <param name="limiterProvider">Провайдер ограничения скорости запросов.</param>
    /// <param name="cancellationToken">Токен отмены для асинхронной операции.</param>
    /// <returns>Список объектов <see cref="RootFeedbackDto"/>, представляющих отзывы.</returns>
    Task<List<FeedbackDto>> FetchFeedbacksAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    /// Асинхронно получает список вопросов из API маркетплейса.
    /// </summary>
    /// <param name="authToken">Токен авторизации для доступа к API.</param>
    /// <param name="limiterProvider">Провайдер ограничения скорости запросов.</param>
    /// <param name="cancellationToken">Токен отмены для асинхронной операции.</param>
    /// <returns>Список объектов <see cref="QuestionDto"/>, представляющих вопросы.</returns>
    Task<List<QuestionDto>> FetchQuestionsAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    /// Асинхронно получает список заказов из API маркетплейса за указанный период.
    /// </summary>
    /// <param name="from">Дата начала периода для выборки заказов.</param>
    /// <param name="authToken">Токен авторизации для доступа к API.</param>
    /// <param name="limiterProvider">Провайдер ограничения скорости запросов.</param>
    /// <param name="cancellationToken">Токен отмены для асинхронной операции.</param>
    /// <returns>Список объектов <see cref="OrderDto"/>, представляющих заказы.</returns>
    Task<List<OrderDto>> FetchOrdersAsync(
        DateTime from,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken);

    /// <summary>
    /// Асинхронно получает список расходов на продвижение из API маркетплейса за указанный период.
    /// </summary>
    /// <param name="from">Дата начала периода для выборки расходов.</param>
    /// <param name="to">Дата окончания периода для выборки расходов.</param>
    /// <param name="authToken">Токен авторизации для доступа к API.</param>
    /// <param name="limiterProvider">Провайдер ограничения скорости запросов.</param>
    /// <param name="cancellationToken">Токен отмены для асинхронной операции (опционально).</param>
    /// <returns>Список объектов <see cref="PromotionCostDto"/>, представляющих расходы на продвижение.</returns>
    Task<List<PromotionCostDto>> FetchPromotionCostsAsync(
        DateTime from,
        DateTime to,
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken = default);
}