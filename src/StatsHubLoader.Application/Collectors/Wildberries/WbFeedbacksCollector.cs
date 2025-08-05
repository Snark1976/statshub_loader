using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Entities.DbModels;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;

namespace StatsHubLoader.Application.Collectors.Wildberries;

/// <summary>
/// Collects feedback data from the Wildberries API, processes it, and saves it to the database.
/// </summary>
/// <param name="wbApiClient">The API client for interacting with Wildberries.</param>
/// <param name="repository">The repository for database operations with feedback entities.</param>
/// <param name="logger">The logger instance for logging feedback collection operations.</param>
public class WbFeedbacksCollector(
    IWbApiClient wbApiClient,
    IRepository<Feedback> repository,
    ILogger<WbFeedbacksCollector> logger
) : WbCollectorBase(logger)
{
    private List<CardDto> _cards = null!;
    private List<SubjectDto> _subjects = null!;
    private List<FeedbackDto> _answeredFeedbacks = null!;
    private List<FeedbackDto> _unAnsweredFeedbacks = null!;
    private List<Feedback> _processedFeedbacks = null!;

    /// <summary>
    /// Fetches feedback-related data (cards, subjects, answered and unanswered feedbacks) from the Wildberries API.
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
        Task answeredFeedbacksTask = Task.Run(async () =>
        {
            DateTime from = await GetDateFromAsync(authToken);
            _answeredFeedbacks = await wbApiClient.FetchFeedbacksAsync(from, true, authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} answered feedbacks.", _answeredFeedbacks.Count);
        }, cancellationToken);   
        
        Task unAnsweredFeedbacksTask = Task.Run(async () =>
        {
            DateTime from = await GetDateFromAsync(authToken);
            _unAnsweredFeedbacks = await wbApiClient.FetchFeedbacksAsync(from, false, authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} unanswered feedbacks.", _unAnsweredFeedbacks.Count);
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

        await Task.WhenAll(answeredFeedbacksTask, unAnsweredFeedbacksTask, cardsTask, subjectsTask);
    }

    /// <summary>
    /// Processes fetched feedback data, combining it with card and subject information into feedback entities.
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
        _processedFeedbacks = _answeredFeedbacks
            .Concat(_unAnsweredFeedbacks)
            .Select(feedbackDto =>
            {
                if (!cards.TryGetValue(feedbackDto.ProductDetails.NmId, out CardDto? card))
                    return null;

                return new Feedback()
                {
                    SellerId = authToken.SellerId,
                    SellerName = authToken.SellerName,
                    FeedbackId = feedbackDto.Id,
                    FeedbackUserName = feedbackDto.UserName,
                    Text = feedbackDto.Text,
                    CreatedAt = feedbackDto.CreatedDate,
                    Answer = feedbackDto.Answer?.Text,
                    WasViewed = feedbackDto.WasViewed,
                    MatchingSize = feedbackDto.MatchingSize ?? string.Empty,
                    ProductValuation = feedbackDto.ProductValuation,
                    Size = feedbackDto.ProductDetails.Size,
                    Bables = feedbackDto.Bables is null ? string.Empty : string.Join(", ", feedbackDto.Bables),
                    NmId = feedbackDto.ProductDetails.NmId,
                    VendorCode = card.VendorCode,
                    Brand = card.Brand,
                    Subject = card.SubjectName,
                    PhotoUri = card.Photos.Count > 0 ? card.Photos[0].Square : string.Empty,
                    Parent = parentSubjects.GetValueOrDefault(card.SubjectName) ?? string.Empty,
                    NmIdNameFormula = $"{feedbackDto.ProductDetails.NmId} ({card.VendorCode})",
                    StatusCustom = string.Empty,
                    TagCustom = string.Empty
                };
            })
            .Where(feedback => feedback is not null)
            .Cast<Feedback>()
            .ToList();
        logger.LogInformation("Collected {Count} feedbacks.", _processedFeedbacks.Count);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Saves processed feedback entities to the database.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override async Task SaveToDatabaseAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        if (_processedFeedbacks.Count == 0)
        {
            logger.LogInformation("No fresh feedbacks to save for SellerId: {SellerId}", authToken.SellerId);
            return;
        }

        try
        {
            await repository.AddRangeAsync(_processedFeedbacks, cancellationToken);

            logger.LogInformation("Successfully saved {Count} feedbacks for SellerId: {SellerId}", _processedFeedbacks.Count, authToken.SellerId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error saving feedbacks for SellerId: {SellerId}", authToken.SellerId);
            throw;
        }
    }

    /// <summary>
    /// Retrieves the date of the most recent feedback for the seller to determine the starting point for fetching new feedbacks.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <returns>A task that returns the date of the most recent feedback or one year ago if none exists.</returns>
    private async Task<DateTime> GetDateFromAsync(WbAuthTokenInfo authToken)
    {
        Feedback pattern = new() { SellerId = authToken.SellerId };
        List<Feedback> feedbacks = await repository.GetEntitiesAsync(
            pattern: pattern,
            orderByClause: "CreatedAt DESC",
            pageNumber: 1,
            pageSize: 1,
            cancellationToken: CancellationToken.None
        );
        return feedbacks.FirstOrDefault()?.CreatedAt ?? DateTime.Now.AddYears(-1);
    }
}