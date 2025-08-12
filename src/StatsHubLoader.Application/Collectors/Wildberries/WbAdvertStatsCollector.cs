using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Entities.DbModels;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;

namespace StatsHubLoader.Application.Collectors.Wildberries;

/// <summary>
/// Collects advert campaign data from the Wildberries API, processes it, and saves it to the database.
/// </summary>
/// <param name="wbApiClient">The API client for interacting with Wildberries.</param>
/// <param name="repository">The repository for database operations with advert stat entities.</param>
/// <param name="logger">The logger instance for logging advert stat collection operations.</param>
public class WbAdvertStatsCollector(
    IWbApiClient wbApiClient,
    IRepository<AdStat> repository,
    ILogger<WbAdvertStatsCollector> logger
) : WbCollectorBase(logger)
{
    private static readonly Random Random = new();
    private readonly TimeZoneInfo _moscowZone = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");
    private DateTimeOffset _now;
    private DateTimeOffset _oldest;
    private List<CardDto> _cards = null!;
    private List<SubjectDto> _subjects = null!;
    private List<AdvertInfoDto> _ads = null!;
    private Dictionary<int, List<(DateTime, List<AdStat>?)>> _updateRequired = null!;
    private FrozenDictionary<(int AdId, DateOnly Date), List<DailyStat>> _freshAdStatsDto = null!;
    private readonly List<AdStat> _forUpdate = [];
    private readonly List<AdStat> _forDelete = [];
    
    /// <summary>
    /// Represents daily statistics for an advert item.
    /// </summary>
    /// <param name="NmId">The item identifier.</param>
    /// <param name="Views">Number of views.</param>
    /// <param name="Clicks">Number of clicks.</param>
    /// <param name="Orders">Number of orders.</param>
    /// <param name="Atbs">Number of add-to-baskets.</param>
    /// <param name="SumPrice">Total price sum.</param>
    /// <param name="Sum">Total sum.</param>
    private record DailyStat(int NmId, int Views, int Clicks, int Orders, int Atbs, int SumPrice, decimal Sum);

    /// <summary>
    /// Fetches advert-related data (fresh stats, cards, subjects) from the Wildberries API.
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
        cancellationToken.ThrowIfCancellationRequested();
        _now = DateTimeOffset.Now;
        _oldest = _now.AddYears(-1);
        
        Task freshStatsTask = Task.Run(async () =>
        {
            _freshAdStatsDto = await GetFreshStatsAsync(authToken, limiterProvider, cancellationToken);
            logger.LogInformation("{Count} updates for daily campaign statistics data fetched.", _freshAdStatsDto.Values.Sum(x => x.Count));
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

        try
        {
            await Task.WhenAll(freshStatsTask, cardsTask, subjectsTask);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, 
                "Error occurred during data collection for SellerId: {SellerId}. Some data may be incomplete.", authToken.SellerId);
            // Optionally rethrow or handle based on requirements; here we log and continue with partial data
        }
    }

    /// <summary>
    /// Processes fetched advert data, combining it with card and subject information, and prepares updates/deletes.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override Task ProcessDataAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        FrozenDictionary<string, string> parents = 
            _subjects.ToDictionary(k => k.SubjectName, v => v.ParentName).ToFrozenDictionary();
        
        FrozenDictionary<int, CardDto> cards = _cards.ToDictionary(k => k.NmId).ToFrozenDictionary();
        
        FrozenDictionary<int, AdvertInfoDto> ads = _ads.ToDictionary(k => k.AdvertId).ToFrozenDictionary();
        
        foreach ((int adId, DateTime date, List<AdStat>? oldStats) in _updateRequired.SelectMany(
                     pair => pair.Value, (pair, value) => (pair.Key, value.Item1,  value.Item2)))
        {
            List<DailyStat>? freshStats = _freshAdStatsDto.GetValueOrDefault((AdId: adId, Date: DateOnly.FromDateTime(date)));
            ProcessDaily(authToken, adId, date, oldStats, freshStats, cards, ads, parents);
        }
        
        logger.LogInformation("Prepared to update {fCount} fresh ad data. {oCount} outdated data needs to be removed", 
            _forUpdate.Count, _forDelete.Count);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Saves processed advert stat entities to the database, handling deletes and updates.
    /// </summary>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override async Task SaveToDatabaseAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        if (_forDelete.Count > 0)
        {
            foreach (AdStat item in _forDelete)
            {
                try
                {
                    await repository.DeleteAsync(item, cancellationToken: CancellationToken.None);
                }
                catch (Exception e)
                {
                    logger.LogError(e, "Failed to delete ad stat {Stat}", item);
                }
            }
            logger.LogInformation("Deleted outdated ad stat: {Stat}", _forDelete.Count);
        }
        
        if (_forUpdate.Count == 0)
        {
            logger.LogInformation("No fresh ad stat to update for SellerId: {SellerId}", authToken.SellerId);
            return;
        }

        try
        {
            await repository.AddRangeAsync(_forUpdate, CancellationToken.None);

            logger.LogInformation("Successfully saved {Count} fresh ad stat for SellerId: {SellerId}", _forUpdate.Count, authToken.SellerId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error saving advert stats for SellerId: {SellerId}", authToken.SellerId);
            throw;
        }
    }
    
    /// <summary>
    /// Fetches fresh advert statistics from the API, including config and required updates.
    /// </summary>
    /// <param name="authToken">The authentication token.</param>
    /// <param name="limiterProvider">The rate limiter provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A frozen dictionary of fresh daily stats keyed by (AdId, Date).</returns>
    private async Task<FrozenDictionary<(int AdId, DateOnly Date), List<DailyStat>>> GetFreshStatsAsync(
        WbAuthTokenInfo authToken, IRateLimiterProvider limiterProvider, CancellationToken cancellationToken)
    {
        // STEP 1
        _ads = await wbApiClient.FetchAdInfoAsync(_oldest, authToken, limiterProvider, cancellationToken); 
        AdvertConfigDto config = await wbApiClient.FetchAdConfigAsync(authToken, limiterProvider, cancellationToken); 
        int dayDepth = int.Parse(config.Config.FirstOrDefault(x => x.Name == "api_fullstat_day_depth")?.Value ?? "5");
        
        // STEP 2
        _updateRequired = await GetAdStatsForUpdateAsync(_ads, dayDepth, authToken, cancellationToken); 
        List<List<AdvertIdWithDates>> contents = PrepareRequests(_updateRequired, dayDepth);
        
        // STEP 3
        List<AdvertFullStatDto> freshAdStatsDto = [];
        foreach (List<AdvertIdWithDates> content in contents.TakeWhile(_ => !cancellationToken.IsCancellationRequested))
        {
            try
            {
                List<AdvertFullStatDto> a = await wbApiClient.FetchAdFullStatsAsync(content, authToken, limiterProvider, cancellationToken);
                freshAdStatsDto.AddRange(a);
            }
            catch (OperationCanceledException) 
            {
                logger.LogWarning("Operation canceled during fetching advert full stats for SellerId: {SellerId}. Fetched {FetchedCount} stats before cancellation.", authToken.SellerId, freshAdStatsDto.Count);
                break;
            }
        }
        return freshAdStatsDto
            .SelectMany(fullStat =>
                fullStat.DailyStat.SelectMany(day =>
                    day.AppStat.SelectMany(app =>
                        app.SkuDailyStat.Select(card => new
                        {
                            fullStat.AdvertId,
                            day.Date,
                            card.NmId,
                            card.Views,
                            card.Clicks,
                            card.Orders,
                            card.Atbs,
                            card.SumPrice,
                            card.Sum
                        })
                    )
                )
            )
            .GroupBy(x => (AdId: x.AdvertId, Date: DateOnly.FromDateTime(x.Date)))
            .ToDictionary(g => g.Key, g => g
                .GroupBy(x => x.NmId)
                .Select(cardGroup => new DailyStat(
                    NmId: cardGroup.Key,
                    Views: cardGroup.Sum(x => x.Views),
                    Clicks: cardGroup.Sum(x => x.Clicks),
                    Orders: cardGroup.Sum(x => x.Orders),
                    Atbs: cardGroup.Sum(x => x.Atbs),
                    SumPrice: cardGroup.Sum(x => x.SumPrice),
                    Sum: (decimal)cardGroup.Sum(x => x.Sum)
                ))
                .ToList()
            )
            .ToFrozenDictionary();
    }

    /// <summary>
    /// Processes daily advert stats, comparing fresh and old data to determine updates and deletes.
    /// </summary>
    /// <param name="authToken">The authentication token.</param>
    /// <param name="adId">The advert ID.</param>
    /// <param name="date">The date of the stats.</param>
    /// <param name="oldStats">The old stats from the database.</param>
    /// <param name="freshStats">The fresh stats from the API.</param>
    /// <param name="cards">Frozen dictionary of cards.</param>
    /// <param name="ads">Frozen dictionary of adverts.</param>
    /// <param name="parents">Frozen dictionary of subject parents.</param>
    private void ProcessDaily(
        WbAuthTokenInfo authToken, 
        int adId,
        DateTime date,
        List<AdStat>? oldStats,
        List<DailyStat>? freshStats, 
        FrozenDictionary<int, CardDto> cards, 
        FrozenDictionary<int, AdvertInfoDto> ads,
        FrozenDictionary<string, string> parents)
    {
        // If fresh data exists
        if (freshStats is not null)
        {
            foreach (DailyStat fresh in freshStats)
            {
                CardDto card = cards[fresh.NmId];
                AdStat freshStat = CreateAdStats(authToken, date, ads[adId], card, fresh, parents[card.SubjectName]);

                // Try to find old record by NmId
                AdStat? oldStat = oldStats?.FirstOrDefault(adStat => adStat.NmId == fresh.NmId);

                if (oldStat is not null)
                {
                    // If records differ — update
                    (bool areEqual, AdStat merged) = AreSimilarAndMergeStats(freshStat, oldStat);
                    if (!areEqual)
                        _forUpdate.Add(merged);

                    // Remove old record from list to avoid deletion
                    oldStats!.Remove(oldStat);
                }
                else
                {
                    // No old record — add new
                    _forUpdate.Add(freshStat);
                }
            }
        }
        else
        {
            // No fresh data — save "empty" stats
            _forUpdate.Add(CreateAdStats(authToken, date, ads[adId], null, null, null));

            if (oldStats is [{ NmId: 0 }]) // "Empty" already exists
                oldStats.Clear();
        }

        // Remaining in oldStats are outdated
        if (oldStats?.Count > 0)
            _forDelete.AddRange(oldStats);
    }

    /// <summary>
    /// Creates an AdStat entity from provided data.
    /// </summary>
    /// <param name="authToken">The authentication token.</param>
    /// <param name="date">The date.</param>
    /// <param name="ad">The advert info.</param>
    /// <param name="card">The card info (optional).</param>
    /// <param name="dailyStat">The daily stat (optional).</param>
    /// <param name="parent">The parent subject (optional).</param>
    /// <returns>The created AdStat entity.</returns>
    private static AdStat CreateAdStats(
        WbAuthTokenInfo authToken, DateTime date, AdvertInfoDto ad, CardDto? card, DailyStat? dailyStat, string? parent) => new AdStat
    {
        SellerId = authToken.SellerId,
        SellerName = authToken.SellerName,
        Date = date,
        AdId = ad.AdvertId,
        AdName = ad.Name,
        Status = ad.Status,
        Type = ad.Type,
        Views = dailyStat?.Views ?? 0,
        Clicks = dailyStat?.Clicks ?? 0,
        Orders = dailyStat?.Orders ?? 0,
        Atbs = dailyStat?.Atbs ?? 0,
        SumPrice = dailyStat?.SumPrice ?? 0,
        Sum = dailyStat?.Sum ?? 0,
        NmId = card?.NmId ?? 0,
        VendorCode = card?.VendorCode ?? string.Empty,
        Brand = card?.Brand ?? string.Empty,
        Subject = card?.SubjectName ?? string.Empty,
        Parent = parent ?? string.Empty,
        PhotoUri = card?.Photos.Count > 0 ? card.Photos[0].Square : string.Empty,
        NmIdNameFormula = card is null ? string.Empty : $"{card.NmId} ({card.VendorCode})",
        NmIdUriFormula = card is null ? string.Empty : $"{card.NmId} (https://www.wildberries.ru/catalog/{card.NmId}/detail.aspx)",
        AdIdAdNameFormula = $"{ad.AdvertId} ({ad.Name})",
        StatusCustom = string.Empty,
        TagCustom = string.Empty
    };

    /// <summary>
    /// Determines if two AdStat entities are similar and merges them if necessary.
    /// </summary>
    /// <param name="fresh">The fresh AdStat.</param>
    /// <param name="old">The old AdStat.</param>
    /// <returns>A tuple indicating if they are equal and the merged AdStat.</returns>
    private static (bool areEqual, AdStat merged) AreSimilarAndMergeStats(AdStat fresh, AdStat? old)
    {
        if (ReferenceEquals(old, fresh))
            return (true, fresh);

        if (old is null || !AreMainFieldsEqual(fresh, old))
            return (false, fresh);

        if (old.Orders == fresh.Orders &&
            old.Atbs == fresh.Atbs &&
            old.SumPrice == fresh.SumPrice)
        {
            return (true, fresh);
        }

        // Differ only in Orders, Atbs, or SumPrice → merge with priority to larger (90%) or smaller (10%) values
        AdStat merged = MergeVolatileStats(fresh, old);
        return (false, merged);
    }

    /// <summary>
    /// Checks if main fields of two AdStat entities are equal.
    /// </summary>
    /// <param name="fresh">The fresh AdStat.</param>
    /// <param name="old">The old AdStat.</param>
    /// <returns>True if main fields are equal; otherwise, false.</returns>
    private static bool AreMainFieldsEqual(AdStat fresh, AdStat old)
    {
        return old.SellerId == fresh.SellerId
               && old.SellerName == fresh.SellerName
               && old.AdId == fresh.AdId
               && old.Date == fresh.Date
               && old.AdName == fresh.AdName
               && old.Status == fresh.Status
               && old.Type == fresh.Type
               && old.Views == fresh.Views
               && old.Clicks == fresh.Clicks
               && old.Sum == fresh.Sum
               && old.NmId == fresh.NmId
               && old.StatusCustom == fresh.StatusCustom
               && old.TagCustom == fresh.TagCustom
               && old.VendorCode == fresh.VendorCode
               && old.Brand == fresh.Brand
               && old.Subject == fresh.Subject
               && old.Parent == fresh.Parent
               && old.PhotoUri == fresh.PhotoUri
               && old.NmIdNameFormula == fresh.NmIdNameFormula
               && old.NmIdUriFormula == fresh.NmIdUriFormula
               && old.AdIdAdNameFormula == fresh.AdIdAdNameFormula;
    }

    /// <summary>
    /// Merges volatile fields (Orders, Atbs, SumPrice) using a random selector (max or min).
    /// Uses a random selector (90% max, 10% min) to smooth out inconsistent API data, as consecutive API calls may return varying values.
    /// This approach assumes that larger values are more accurate in most cases (90%), but occasionally (10%) smaller values may be correct to account for potential API overestimations.
    /// </summary>
    /// <param name="fresh">The fresh AdStat.</param>
    /// <param name="old">The old AdStat.</param>
    /// <returns>The merged AdStat.</returns>
    private static AdStat MergeVolatileStats(AdStat fresh, AdStat old)
    {
        Func<int, int, int> selector = Random.NextDouble() < 0.9 ? Math.Max : Math.Min;

        return fresh with
        {
            Atbs = selector(old.Atbs, fresh.Atbs),
            Orders = selector(old.Orders, fresh.Orders),
            SumPrice = selector(old.SumPrice, fresh.SumPrice)
        };
    }
    
    /// <summary>
    /// Retrieves advert stats that require updates from the database.
    /// </summary>
    /// <param name="ads">List of advert info.</param>
    /// <param name="dayDepth">The depth in days for stats.</param>
    /// <param name="authToken">The authentication token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A dictionary of advert IDs to lists of (date, stats) needing updates.</returns>
    private async Task<Dictionary<int, List<(DateTime, List<AdStat>?)>>> GetAdStatsForUpdateAsync(
        List<AdvertInfoDto> ads, int dayDepth, WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        DateTime updateThreshold = TimeZoneInfo.ConvertTime(_now.AddDays(-5).UtcDateTime, _moscowZone);

        Dictionary<int, List<(DateTime, List<AdStat>?)>> updateRequired = [];
        
        foreach (AdvertInfoDto advertInfo in ads)
        {
            List<(DateTime, List<AdStat>?)> forUpdate = [];
            List<(DateTime, List<AdStat>?)> noNeedToUpdate = [];
            // Load stats for one advert campaign from DB
            Dictionary<DateTime, List<AdStat>> storedStats = await GetStoredAdStatsAsync(advertInfo, authToken, cancellationToken);
            
            // Iterate over all dates when advert could be shown
            List<DateTime> dates = GetAllAdDates(advertInfo);
            foreach (DateTime date in dates.OrderDescending())
            {
                // If stats for this date exist
                if (storedStats.TryGetValue(date, out List<AdStat>? adStats))
                {
                    // and if date is recent or stats were checked long ago, add to update list
                    if (date > updateThreshold || adStats.OrderBy(adStat => adStat.UpdatedAt).First().UpdatedAt < updateThreshold)
                    {
                        forUpdate.Add((date, adStats));
                    }
                    else
                    {
                        noNeedToUpdate.Add((date, adStats));
                    }
                }
                // Otherwise, add date with null stats (need to add new entry)
                else
                {
                    forUpdate.Add((date, null));
                }
            }
            // Fill the last request for the advert campaign to full depth
            int canBeAdded = forUpdate.Count % dayDepth;
            if (canBeAdded == 0) continue;
            forUpdate.AddRange(noNeedToUpdate.Take(dayDepth - canBeAdded));
            updateRequired[advertInfo.AdvertId] = forUpdate;
        }
        return updateRequired;
    }

    /// <summary>
    /// Gets all possible dates for an advert based on start/end times.
    /// </summary>
    /// <param name="advertInfo">The advert info.</param>
    /// <returns>A list of dates in Moscow timezone.</returns>
    private List<DateTime> GetAllAdDates(AdvertInfoDto advertInfo)
    {
        DateTimeOffset from = _oldest > advertInfo.StartTime ? _oldest : advertInfo.StartTime; 
        DateTime fromMoscow = TimeZoneInfo.ConvertTime(from.UtcDateTime, _moscowZone).Date;
            
        DateTimeOffset to = advertInfo.EndTime < _now ? advertInfo.EndTime : _now;
        DateTime toMoscow = TimeZoneInfo.ConvertTime(to.UtcDateTime, _moscowZone).Date;

        return Enumerable.Range(0, (toMoscow - fromMoscow).Days + 1)
            .Select(i => fromMoscow.AddDays(i))
            .ToList();
    }

    /// <summary>
    /// Retrieves stored advert stats from the database with pagination.
    /// </summary>
    /// <param name="advertInfo">The advert info.</param>
    /// <param name="authToken">The authentication token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A dictionary of dates to lists of AdStat.</returns>
    private async Task<Dictionary<DateTime, List<AdStat>>> GetStoredAdStatsAsync(
        AdvertInfoDto advertInfo, WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        AdStat pattern = new() { SellerId = authToken.SellerId, Date = DateTime.UtcNow.AddYears(-1), AdId = advertInfo.AdvertId};
        
        List<AdStat> result = [];
        List<AdStat> stats;
        const int pageSize = 10000;
        int pageNumber = 1;
        do
        {
            stats = await repository.GetEntitiesAsync(
                pattern: pattern,
                pageNumber: pageNumber++,
                pageSize: pageSize,
                cancellationToken: cancellationToken
            );
            
            result.AddRange(stats);
        } while (stats.Count == pageSize);

        return result.GroupBy(adStat => adStat.Date).ToDictionary(g => g.Key, g => g.ToList());
    }

    /// <summary>
    /// Prepares batched requests for fetching advert stats.
    /// </summary>
    /// <param name="updateRequired">The dictionary of updates required.</param>
    /// <param name="dayDepth">The depth in days.</param>
    /// <returns>A list of lists of AdvertIdWithDates for batch requests.</returns>
    private List<List<AdvertIdWithDates>> PrepareRequests(Dictionary<int, List<(DateTime, List<AdStat>?)>> updateRequired, int dayDepth)
    {
        List<AdvertIdWithDates> queries = updateRequired
            .SelectMany(pair => pair.Value
                .Select(x => x.Item1.ToString("yyyy-MM-dd"))
                .Chunk(dayDepth)
                .Select(dates => new AdvertIdWithDates(pair.Key, dates)))
            .OrderByDescending(x => (x.Dates[0], x.Dates.Length))
            .ToList();
        
        List<List<AdvertIdWithDates>> result = [];
        List<HashSet<int>> resultIdSets = [];

        foreach (AdvertIdWithDates query in queries)
        {
            bool placed = false;
            
            for (int i = 0; i < result.Count; i++)
            {
                if (result[i].Count >= 100 || resultIdSets[i].Contains(query.Id)) continue;
                result[i].Add(query);
                resultIdSets[i].Add(query.Id);
                placed = true;
                break;
            }

            if (placed) continue;
            
            result.Add([query]);
            resultIdSets.Add([query.Id]);
        }
        logger.LogInformation("Prepared requests: {Requests}. Campaigns updated: {Campaigns}. Daily statistics for campaigns updated: {Stats}", 
            result.Count, updateRequired.Count, queries.Sum(x => x.Dates.Length));
        return result;
    }
}