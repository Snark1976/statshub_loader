namespace StatsHubLoader.Domain.Entities;

/// <summary>
/// Конфигурация для параметров RateLimiter.
///  <param name="TokenLimit">Максимальное количество токенов в корзине. У ВБ это "всплеск"</param>
///  <param name="TokensPerPeriod">Добавляется токенов за период. У ВБ это всегда 1</param>
///  <param name="PeriodInMilliseconds">Длительность периода. Для ВБ разделите интервал на лимит, переведите результат в миллисекунды и добавьте немного для устойчивости</param>
/// </summary>
public record LimiterOptions(
    int TokenLimit, 
    int TokensPerPeriod, 
    int PeriodInMilliseconds
    ); 