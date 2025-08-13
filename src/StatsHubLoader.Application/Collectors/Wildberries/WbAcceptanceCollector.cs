using System.Collections.Concurrent;
using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Entities.DbModels;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;

namespace StatsHubLoader.Application.Collectors.Wildberries;

/// <summary>
/// Collects acceptance data from the Wildberries API, processes it, and saves it to the database.
/// </summary>
/// <param name="wbApiClient">The API client for interacting with Wildberries.</param>
/// <param name="repository">The repository for database operations with acceptance entities.</param>
/// <param name="logger">The logger instance for logging acceptance collection operations.</param>
public class WbAcceptanceCollector(
    IWbApiClient wbApiClient,
    IRepository<Acceptance> repository,
    ILogger<WbAcceptanceCollector> logger
) : WbCollectorBase(logger)
{
    private readonly SemaphoreSlim _fetchSemaphore = new(2);
    private readonly ConcurrentBag<(DateOnly from, DateOnly to, List<AcceptanceDto> report)> _acceptanceReports = [];
    private List<CardDto> _cards = null!;
    private List<SubjectDto> _subjects = null!;
    private List<Acceptance> _processedAcceptance = null!;

    /// <summary>
    /// Fetches acceptance-related data (cards, subjects, and acceptance report) from the Wildberries API in parallel.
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
        Task acceptanceTask = Task.Run(async () =>
        {
            await FetchAcceptanceReport(authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} acceptances.", _acceptanceReports.Count);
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

        await Task.WhenAll(cardsTask, acceptanceTask, subjectsTask);
    }

    /// <summary>
    /// Processes fetched acceptance data, combining it with card and subject information into acceptance entities.
    /// Logs warnings for acceptance items without matching cards.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override Task ProcessDataAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        FrozenDictionary<string, string> parentSubjects =
            _subjects.ToDictionary(k => k.SubjectName, v => v.ParentName).ToFrozenDictionary();
        FrozenDictionary<int, CardDto> cards =
            _cards.ToDictionary(k => k.NmId).ToFrozenDictionary();
        
        _processedAcceptance = [];

        foreach ((DateOnly from, DateOnly to, List<AcceptanceDto> report) in _acceptanceReports)
        {
            ILookup<DateOnly, AcceptanceDto> groups = report.ToLookup(x => x.ShkCreateDate);

            for (DateOnly date = from; date <= to; date = date.AddDays(1))
            {
                if (groups.Contains(date))
                {
                    foreach (AcceptanceDto acceptanceDto in groups[date])
                    {
                        CardDto? card = cards.GetValueOrDefault(acceptanceDto.NmId);
                        string? parent = parentSubjects.GetValueOrDefault(acceptanceDto.SubjectName);

                        _processedAcceptance.Add(GetAcceptance(date, authToken, acceptanceDto, card, parent));
                    }
                }
                else
                {
                    _processedAcceptance.Add(GetAcceptance(date, authToken, null, null, null));
                }
            }
        }

        logger.LogInformation("Processed {Count} acceptances.", _processedAcceptance.Count);
        return Task.CompletedTask;
    }

    private static Acceptance GetAcceptance(DateOnly date, WbAuthTokenInfo authToken, AcceptanceDto? acceptanceDto, CardDto? card, string? parent)
    {
        Acceptance acceptance = new Acceptance
        {
            SellerId = authToken.SellerId,
            SellerName = authToken.SellerName,
            NmId = acceptanceDto?.NmId ?? 0,
            Count = acceptanceDto?.Count ?? 0,
            CreateDate = acceptanceDto?.GiCreateDate ?? date,
            IncomeId = acceptanceDto?.IncomeId ?? 0,
            AcceptanceDate = acceptanceDto?.ShkCreateDate?? date,
            Total = (decimal)(acceptanceDto?.Total ?? 0),
            VendorCode = card?.VendorCode ?? string.Empty,
            Brand = card?.Brand ?? string.Empty,
            Subject = card?.SubjectName ?? string.Empty,
            PhotoUri = card?.Photos.Count > 0 ? card.Photos[0].Square : string.Empty,
            Parent = parent ?? string.Empty,
            NmIdNameFormula = acceptanceDto is not null ? $"{acceptanceDto.NmId} ({card?.VendorCode ?? string.Empty})" : string.Empty,
            StatusCustom = string.Empty,
            TagCustom = string.Empty
        };
        return acceptance;
    }

    /// <summary>
    /// Saves the processed acceptance entities to the database.
    /// Skips saving if no new data is available.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="Exception">Thrown if an error occurs during database insertion.</exception>
    protected override async Task SaveToDatabaseAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        if (_processedAcceptance.Count == 0)
        {
            logger.LogInformation("No new acceptances to save for SellerId: {SellerId}", authToken.SellerId);
            return;
        }

        try
        {
            await repository.AddRangeAsync(_processedAcceptance, cancellationToken);
            logger.LogInformation("Successfully saved {Count} acceptances for SellerId: {SellerId}", _processedAcceptance.Count, authToken.SellerId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error saving acceptances for SellerId: {SellerId}", authToken.SellerId);
            throw;
        }
    }

    /// <summary>
    /// Fetches the acceptance report for missing dates over the past year, split into intervals of up to 31 days.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="limiterProvider">The rate limiter provider to control API request frequency.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A list of acceptance DTOs from the API.</returns>
    private async Task FetchAcceptanceReport(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        
        List<DateOnly> missingDates = await GetMissingDatesAsync(today, authToken, cancellationToken);
        
        List<(DateOnly From, DateOnly To)> intervals = GetIntervalsFromMissedDates(today, missingDates);
        
        List<Task> tasks = [];
        
        foreach ((DateOnly from, DateOnly to) in intervals)
        {
            // Ограничиваем количество запущенных задач загрузки, чтобы не "упереться" в таймаут http-клиента, 
            // который настраивается в HttpServiceCollectionExtensions
            await _fetchSemaphore.WaitAsync(cancellationToken);
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    _acceptanceReports.Add((from, to, 
                        await wbApiClient.FetchAcceptanceReportAsync(from, to, authToken, limiterProvider, cancellationToken)));
                }
                catch (OperationCanceledException ex)
                {
                    logger.LogWarning(ex, "Skipped loading data for interval {From}-{To}", from, to);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error for interval {From}-{To}", from, to);
                }
                finally
                {
                    _fetchSemaphore.Release();
                }
            }, cancellationToken));
        }

        await Task.WhenAll(tasks);
    }

    /// <summary>
    /// Retrieves a sorted list of missing dates (DateOnly) from one year ago until today,
    /// for which there are no acceptance records for the given seller.
    /// </summary>
    /// <param name="today">The current date.</param>
    /// <param name="authToken">Authorization token containing seller ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Sorted list of missed dates.</returns>
    private async Task<List<DateOnly>> GetMissingDatesAsync(DateOnly today, WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        DateOnly from = today.AddYears(-1);
        Acceptance pattern = new() { SellerId = authToken.SellerId, AcceptanceDate = from };

        HashSet<DateOnly> savedDates = [];
        const int pageSize = 10000;
        int pageNumber = 1;

        while (true)
        {
            List<Acceptance> acceptances = await repository.GetEntitiesAsync(
                pattern,
                pageNumber: pageNumber++,
                pageSize: pageSize,
                cancellationToken: cancellationToken
            );
            savedDates.UnionWith(acceptances.Select(x => x.AcceptanceDate));
            if (acceptances.Count < pageSize)
                break;
        }

        List<DateOnly> missingDates = [];
        for (DateOnly date = from; date <= today; date = date.AddDays(1))
        {
            if (!savedDates.Contains(date))
                missingDates.Add(date);
        }

        return missingDates;
    }

    /// <summary>
    /// Splits the provided sorted list of missing dates into intervals of no more than 31 days,
    /// covering all missing dates and always including one interval with today.
    /// </summary>
    /// <param name="today">The current date.</param>
    /// <param name="missedDates">Sorted list of missed dates (DateOnly).</param>
    /// <returns>List of intervals as tuples (From, To) covering all missed dates, each max 31 days long.</returns>
    private static List<(DateOnly From, DateOnly To)> GetIntervalsFromMissedDates(DateOnly today, List<DateOnly> missedDates)
    {
        const int maxIntervalDays = 31;
        missedDates.Reverse(); // Process from recent to older

        List<(DateOnly From, DateOnly To)> intervals = [];

        DateOnly intervalEnd = today; 
        DateOnly intervalStart = intervalEnd.AddDays(1 - maxIntervalDays);

        foreach (DateOnly date in missedDates)
        {
            if (date >= intervalStart)
                continue;

            intervals.Add((intervalStart, intervalEnd));
            intervalEnd = date;
            intervalStart = intervalEnd.AddDays(1 - maxIntervalDays);
        }

        intervals.Add((intervalStart, intervalEnd));

        return intervals;
    }
}