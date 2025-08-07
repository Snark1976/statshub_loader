using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Entities.DbModels;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;

namespace StatsHubLoader.Application.Collectors.Wildberries;

/// <summary>
/// Collects adv campaign data from the Wildberries API, processes it, and saves it to the database.
/// </summary>
/// <param name="wbApiClient">The API client for interacting with Wildberries.</param>
/// <param name="repository">The repository for database operations with question entities.</param>
/// <param name="logger">The logger instance for logging question collection operations.</param>
public class WbAdvertStatsCollector(
    IWbApiClient wbApiClient,
    IRepository<AdStat> repository,
    ILogger<WbAdvertStatsCollector> logger
) : WbCollectorBase(logger)
{
    private readonly TimeZoneInfo _moscowZone = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");
    private DateTimeOffset _now;
    private DateTimeOffset _oldest;
    private List<CardDto> _cards = null!;
    private List<SubjectDto> _subjects = null!;
    private List<AdvertInfoDto> _ads = null!;
    private Dictionary<int, List<(DateTime, List<AdStat>?)>> _updateRequired = null!;
    private List<AdvertFullStatDto> _freshAdStatsDto = null!;
    private readonly List<AdStat> _forUpdate = [];
    private readonly List<AdStat> _forDelete = [];
    
    private record AdDailyKey(int AdvertId, DateTime Date);
    
    private record DailyStat(int Views, int Clicks, int Orders, int Atbs, int SumPrice, decimal Sum);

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
        cancellationToken.ThrowIfCancellationRequested();
        _now = DateTimeOffset.Now;
        _oldest = _now.AddYears(-1);
        
        Task answeredQuestionsTask = Task.Run(async () =>
        {
            _ads = await wbApiClient.FetchAdInfoAsync(_oldest, authToken, limiterProvider, cancellationToken); // step 1
            AdvertConfigDto config = await wbApiClient.FetchAdConfigAsync(authToken, limiterProvider, cancellationToken); // step 1
            _updateRequired = await GetAdStatsForUpdateAsync(_ads, authToken, cancellationToken); // step 2
            _freshAdStatsDto = await FetchAdStatsAsync(_updateRequired, config, authToken, limiterProvider, cancellationToken); // step 3
            logger.LogInformation("Fetched {Count} FullAdStatDtos.", _freshAdStatsDto.Count);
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

        await Task.WhenAll(answeredQuestionsTask, cardsTask, subjectsTask);
    }

    /// <summary>
    /// Processes fetched question data, combining it with card and subject information into question entities.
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

        FrozenDictionary<AdDailyKey, List<AdStat>?> oldValues = _updateRequired
            .SelectMany(pair => pair.Value, (pair, value) => new { Key = new AdDailyKey(pair.Key, value.Item1), Value = value.Item2})
            .ToDictionary(k => k.Key, v => v.Value)
            .ToFrozenDictionary();

        FrozenDictionary<AdDailyKey, FrozenDictionary<int, DailyStat>> freshValues = _freshAdStatsDto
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
            .GroupBy(x => new AdDailyKey( x.AdvertId, x.Date ))
            .ToDictionary(g => g.Key, g => g
                .GroupBy(x => x.NmId)
                .ToDictionary(cardGroup => cardGroup.Key, cardGroup => new DailyStat(
                    Views: cardGroup.Sum(x => x.Views),
                    Clicks: cardGroup.Sum(x => x.Clicks),
                    Orders: cardGroup.Sum(x => x.Orders),
                    Atbs: cardGroup.Sum(x => x.Atbs),
                    SumPrice: cardGroup.Sum(x => x.SumPrice),
                    Sum: (decimal)cardGroup.Sum(x => x.Sum)
                ))
                .ToFrozenDictionary()
            )
            .ToFrozenDictionary();
        
        foreach ((AdDailyKey key, List<AdStat>? oldDailyValues) in oldValues)
        {
            ProcessDaily(authToken, freshValues, key, cards, ads, parents, oldDailyValues);
        }

        logger.LogInformation("Prepared to update {fCount} fresh ad data. {oCount} outdated data needs to be removed", 
            _forUpdate.Count, _forDelete.Count);
        return Task.CompletedTask;
    }

    private void ProcessDaily(
        WbAuthTokenInfo authToken, 
        FrozenDictionary<AdDailyKey, FrozenDictionary<int, DailyStat>> freshValues, 
        AdDailyKey key, 
        FrozenDictionary<int, CardDto> cards, 
        FrozenDictionary<int, AdvertInfoDto> ads,
        FrozenDictionary<string, string> parents, 
        List<AdStat>? oldDailyValues)
    {
        // Если есть свежие данные, то создаем новые записи, сравниваем их со старыми и добавляем в список на обновление только те, которые
        // отличаются от старых.
        if (freshValues.TryGetValue(key, out FrozenDictionary<int, DailyStat>? freshDailyValues)) // TODO Разобраться, почему сохраняется только "пустая" статистика
        {
            _forUpdate.AddRange(freshDailyValues.Select(pair =>
                {
                    CardDto card = cards[pair.Key];
                    AdStat freshStat = CreateAdStats(authToken, key, ads[key.AdvertId], card, pair.Value, parents[card.SubjectName]);
                    AdStat? oldStat = oldDailyValues?.FirstOrDefault(adStat => adStat.NmId == pair.Key);
                    if (oldStat is not null)
                    {
                        oldDailyValues?.Remove(oldStat);
                    }
                    return freshStat != oldStat ? freshStat : null;
                })
                .Where(freshStat => freshStat is not null)
                .Cast<AdStat>());
        }
        else
        {
            // При отсутствии свежих данных добавляем "пустую" статистику, чтобы пометить ключ обработанным
            _forUpdate.Add(CreateAdStats(authToken, key, ads[key.AdvertId], null, null, null));
        }

        //  Если среди старых данных после обработки есть записи с ключами, которых нет среди свежих, то их помещаем в список на удаление.
        if (oldDailyValues?.Count > 0)
            _forDelete.AddRange(oldDailyValues);
    }

    private static AdStat CreateAdStats(
        WbAuthTokenInfo authToken, AdDailyKey adDailyKey, AdvertInfoDto ad, CardDto? card, DailyStat? dailyStat, string? parent) => new AdStat
    {
        SellerId = authToken.SellerId,
        SellerName = authToken.SellerName,
        Date = adDailyKey.Date,
        AdId = adDailyKey.AdvertId,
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
        AdIdAdNameFormula = $"{adDailyKey.AdvertId} ({ad.Name})",
        StatusCustom = string.Empty,
        TagCustom = string.Empty
    };

    /// <summary>
    /// Saves processed question entities to the database.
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
            logger.LogError(ex, "Error saving questions for SellerId: {SellerId}", authToken.SellerId);
            throw;
        }
    }

    /// <summary>
    /// Retrieves the date of the most recent question for the seller to determine the starting point for fetching new questions.
    /// </summary>
    /// <param name="ads"></param>
    /// <param name="authToken">The authentication token information for the seller.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that returns the date of the most recent question or one year ago if none exists.</returns>
    private async Task<Dictionary<int, List<(DateTime, List<AdStat>?)>>> GetAdStatsForUpdateAsync(
        List<AdvertInfoDto> ads, WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        DateTime updateThreshold = TimeZoneInfo.ConvertTime(_now.AddDays(-5).UtcDateTime, _moscowZone);

        Dictionary<int, List<(DateTime, List<AdStat>?)>> updateRequired = [];
        
        foreach (AdvertInfoDto advertInfo in ads)
        {
            List<(DateTime, List<AdStat>?)> forUpdate = [];
            // Загружаем из БД статистику по одной рекламной кампании
            Dictionary<DateTime, List<AdStat>> stats = await GetStoredAdStatsAsync(advertInfo, authToken, cancellationToken);
            
            // Пробегаем по всем датам, когда могла быть показана реклама
            foreach (DateTime date in GetAllAdDates(advertInfo))
            {
                // Если статистика на эту дату есть
                if (stats.TryGetValue(date, out List<AdStat>? adStats))
                {
                    // и если дата статистики свежая, или статистика давно проверялась, то добавляем ее в список на обновление
                    if (date > updateThreshold || adStats.OrderBy(adStat => adStat.UpdatedAt).First().UpdatedAt < updateThreshold)
                        forUpdate.Add((date, adStats));
                }
                // Иначе добавляем в список на обновление дату с пустой статистикой (признак необходимости добавить новый объект)
                else
                {
                    forUpdate.Add((date, null));
                }
            }
            if (forUpdate.Count != 0)
                updateRequired[advertInfo.AdvertId] = forUpdate;
        }
        return updateRequired;
    }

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

    private async Task<List<AdvertFullStatDto>> FetchAdStatsAsync(
        Dictionary<int, List<(DateTime, List<AdStat>?)>> updateRequired, 
        AdvertConfigDto config, 
        WbAuthTokenInfo authToken, 
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int dayDepth = int.Parse(config.Config.FirstOrDefault(x => x.Name == "api_fullstat_day_depth")?.Value ?? "5");
        List<List<AdvertIdWithDates>> contents = PrepareRequests(updateRequired, dayDepth);
        List<AdvertFullStatDto> result = [];
        foreach (List<AdvertIdWithDates> content in contents.Take(6).TakeWhile(_ => !cancellationToken.IsCancellationRequested))
        {
            try
            {
                result.AddRange(await wbApiClient.FetchAdFullStatsAsync(content, authToken, limiterProvider, cancellationToken));
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
        return result;
    }

    private static List<List<AdvertIdWithDates>> PrepareRequests(Dictionary<int, List<(DateTime, List<AdStat>?)>> updateRequired, int dayDepth)
    {
        List<AdvertIdWithDates> queries = updateRequired
            .SelectMany(pair => pair.Value
                .Select(x => x.Item1.ToString("yyyy-MM-dd"))
                .OrderDescending()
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
        
        return result;
    }
}
