namespace StatsHubLoader.Domain.Entities;

/// <summary>
///     Конфигурация для параметров RateLimiter.
///     <param name="TokenLimit">Максимальное количество токенов в корзине. У ВБ это "всплеск"</param>
///     <param name="TokensPerPeriod">Добавляется токенов за период. У ВБ это всегда 1</param>
///     <param name="PeriodInMilliseconds">
///         Длительность периода. У ВБ это "интервал" в миллисекундах, для устойчивости нужно немного увеличить (порядка
///         величины пинга)
///     </param>
/// </summary>
public record LimiterOptions(
    int TokenLimit,
    int TokensPerPeriod,
    int PeriodInMilliseconds
);