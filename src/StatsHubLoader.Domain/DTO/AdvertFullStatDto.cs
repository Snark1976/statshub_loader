using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record AdvertFullStatDto(
    [property: JsonPropertyName("dates")] IReadOnlyList<DateTime> IntervalDto,
    [property: JsonPropertyName("views")] int? Views,
    [property: JsonPropertyName("clicks")] int? Clicks,
    [property: JsonPropertyName("ctr")] double? Ctr,
    [property: JsonPropertyName("cpc")] double? Cpc,
    [property: JsonPropertyName("sum")] double? Sum,
    [property: JsonPropertyName("atbs")] int? Atbs,
    [property: JsonPropertyName("orders")] int? Orders,
    [property: JsonPropertyName("cr")] double? Cr,
    [property: JsonPropertyName("shks")] int? Shks,
    [property: JsonPropertyName("sum_price")] int? SumPrice,
    [property: JsonPropertyName("days")] IReadOnlyList<DailyStatDto> DailyStat,
    [property: JsonPropertyName("boosterStats")] IReadOnlyList<BoosterStatDto> BoosterStats,
    [property: JsonPropertyName("advertId")] int AdvertId
);

[PublicAPI]
public record AppDailyStatDto(
    [property: JsonPropertyName("views")] int? Views,
    [property: JsonPropertyName("clicks")] int? Clicks,
    [property: JsonPropertyName("ctr")] double? Ctr,
    [property: JsonPropertyName("cpc")] double? Cpc,
    [property: JsonPropertyName("sum")] double? Sum,
    [property: JsonPropertyName("atbs")] int? Atbs,
    [property: JsonPropertyName("orders")] int? Orders,
    [property: JsonPropertyName("cr")] double? Cr,
    [property: JsonPropertyName("shks")] int? Shks,
    [property: JsonPropertyName("sum_price")] int? SumPrice,
    [property: JsonPropertyName("nm")] IReadOnlyList<CardDailyStatDto> SkuDailyStat,
    [property: JsonPropertyName("appType")]
    int? AppType
);

[PublicAPI]
public record BoosterStatDto(
    [property: JsonPropertyName("date")] DateTime? Date,
    [property: JsonPropertyName("nm")] int? Nm,
    [property: JsonPropertyName("avg_position")] int? AvgPosition
);

[PublicAPI]
public record DailyStatDto(
    [property: JsonPropertyName("date")] DateTime Date,
    [property: JsonPropertyName("views")] int? Views,
    [property: JsonPropertyName("clicks")] int? Clicks,
    [property: JsonPropertyName("ctr")] double? Ctr,
    [property: JsonPropertyName("cpc")] double? Cpc,
    [property: JsonPropertyName("sum")] double? Sum,
    [property: JsonPropertyName("atbs")] int? Atbs,
    [property: JsonPropertyName("orders")] int? Orders,
    [property: JsonPropertyName("cr")] double? Cr,
    [property: JsonPropertyName("shks")] int? Shks,
    [property: JsonPropertyName("sum_price")] int? SumPrice,
    [property: JsonPropertyName("apps")] IReadOnlyList<AppDailyStatDto> AppStat
);

[PublicAPI]
public record IntervalDto(
    [property: JsonPropertyName("begin")] string Begin,
    [property: JsonPropertyName("end")] string End
);

[PublicAPI]
public record CardDailyStatDto(
    [property: JsonPropertyName("views")] int Views,
    [property: JsonPropertyName("clicks")] int Clicks,
    [property: JsonPropertyName("ctr")] double? Ctr,
    [property: JsonPropertyName("cpc")] double? Cpc,
    [property: JsonPropertyName("sum")] double Sum,
    [property: JsonPropertyName("atbs")] int Atbs,
    [property: JsonPropertyName("orders")] int Orders,
    [property: JsonPropertyName("cr")] double? Cr,
    [property: JsonPropertyName("shks")] int Shks,
    [property: JsonPropertyName("sum_price")] int SumPrice,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("nmId")] int NmId
);