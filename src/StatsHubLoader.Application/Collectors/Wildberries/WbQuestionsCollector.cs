using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Entities.DbModels;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;

namespace StatsHubLoader.Application.Collectors.Wildberries;

/// <summary>
/// Collects question data from the Wildberries API, processes it, and saves it to the database.
/// </summary>
/// <param name="wbApiClient">The API client for interacting with Wildberries.</param>
/// <param name="repository">The repository for database operations with question entities.</param>
/// <param name="logger">The logger instance for logging question collection operations.</param>
public class WbQuestionsCollector(
    IWbApiClient wbApiClient,
    IRepository<Question> repository,
    ILogger<WbQuestionsCollector> logger
) : WbCollectorBase(logger)
{
    private List<CardDto> _cards = null!;
    private List<SubjectDto> _subjects = null!;
    private List<QuestionDto> _answeredQuestions = null!;
    private List<QuestionDto> _unAnsweredQuestions = null!;
    private List<Question> _processedQuestions = null!;

    /// <summary>
    /// Fetches question-related data (cards, subjects, answered and unanswered questions) from the Wildberries API.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="limiterProvider">The rate limiter provider to control API request frequency.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override async Task CollectDataAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        Task answeredQuestionsTask = Task.Run(async () =>
        {
            DateTime from = await GetDateFromAsync(authToken);
            _answeredQuestions = await wbApiClient.FetchQuestionsAsync(from, true, authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} answered questions.", _answeredQuestions.Count);
        }, cancellationToken);   
        
        Task unAnsweredQuestionsTask = Task.Run(async () =>
        {
            DateTime from = await GetDateFromAsync(authToken);
            _unAnsweredQuestions = await wbApiClient.FetchQuestionsAsync(from, false, authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} unanswered questions.", _unAnsweredQuestions.Count);
        }, cancellationToken);     
        
        Task cardsTask = Task.Run(async () =>
        {
            _cards = await wbApiClient.FetchCardsAsync(authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} cards.", _cards.Count);
        }, cancellationToken);

        Task subjectsTask = Task.Run(async () =>
        {
            _subjects = await wbApiClient.FetchSubjectsAsync(authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} subjects.", _subjects.Count);
        }, cancellationToken);

        await Task.WhenAll(answeredQuestionsTask, unAnsweredQuestionsTask, cardsTask, subjectsTask);
    }

    /// <summary>
    /// Processes fetched question data, combining it with card and subject information into question entities.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override Task ProcessDataAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        FrozenDictionary<string, string> parentSubjects = 
            _subjects.ToDictionary(k => k.SubjectName, v => v.ParentName).ToFrozenDictionary();
        FrozenDictionary<int, CardDto> cards =
            _cards.ToDictionary(k => k.NmID).ToFrozenDictionary();
        _processedQuestions = _answeredQuestions
            .Concat(_unAnsweredQuestions)
            .Select(questionDto =>
            {
                if (!cards.TryGetValue(questionDto.ProductDetails.NmId, out CardDto? card))
                    return null;

                return new Question()
                {
                    SellerId = authToken.SellerId,
                    SellerName = authToken.SellerName,
                    QuestionId = questionDto.Id,
                    Text = questionDto.Text,
                    CreatedAt = questionDto.CreatedDate,
                    Answer = questionDto.Answer?.Text,
                    WasViewed = questionDto.WasViewed,
                    NmId = questionDto.ProductDetails.NmId,
                    VendorCode = card.VendorCode,
                    Brand = card.Brand,
                    Subject = card.SubjectName,
                    PhotoUri = card.Photos.Count > 0 ? card.Photos[0].Square : string.Empty,
                    Parent = parentSubjects.GetValueOrDefault(card.SubjectName) ?? string.Empty,
                    NmIdNameFormula = $"{questionDto.ProductDetails.NmId} ({card.VendorCode})",
                    StatusCustom = string.Empty,
                    TagCustom = string.Empty
                };
            })
            .Where(question => question is not null)
            .Cast<Question>()
            .ToList();
        logger.LogInformation("Collected {Count} questions.", _processedQuestions.Count);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Saves processed question entities to the database.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override async Task SaveToDatabaseAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        if (_processedQuestions.Count == 0)
        {
            logger.LogInformation("No fresh questions to save for SellerId: {SellerId}", authToken.SellerId);
            return;
        }

        try
        {
            await repository.AddRangeAsync(_processedQuestions, cancellationToken);

            logger.LogInformation("Successfully saved {Count} questions for SellerId: {SellerId}", _processedQuestions.Count, authToken.SellerId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error saving questions for SellerId: {SellerId}", authToken.SellerId);
            throw;
        }
    }

    /// <summary>
    /// Retrieves the date of the most recent question for the seller to determine the starting point for fetching new questions.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <returns>A task that returns the date of the most recent question or one year ago if none exists.</returns>
    private async Task<DateTime> GetDateFromAsync(WbAuthTokenInfo authToken)
    {
        Question pattern = new() { SellerId = authToken.SellerId };
        List<Question> questions = await repository.GetEntitiesAsync(
            pattern: pattern,
            orderByClause: "CreatedAt DESC",
            pageNumber: 1,
            pageSize: 1,
            cancellationToken: CancellationToken.None
        );
        return questions.FirstOrDefault()?.CreatedAt ?? DateTime.Now.AddYears(-1);
    }
}