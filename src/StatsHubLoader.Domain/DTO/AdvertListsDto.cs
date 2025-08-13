using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

public record AdvertListsDto(
    [property: JsonPropertyName("adverts")]
    IReadOnlyList<AdvertListDto> Adverts,
    [property: JsonPropertyName("all")] int All
);

[PublicAPI]
public record AdvertListDto(
    [property: JsonPropertyName("type")] int Type,
    [property: JsonPropertyName("status")] int Status,
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("advert_list")]
    IReadOnlyList<AdvBaseInfoDto> AdvertList
);

[PublicAPI]
public record AdvBaseInfoDto(
    [property: JsonPropertyName("advertId")]
    int AdvertId,
    [property: JsonPropertyName("changeTime")]
    DateTimeOffset ChangeTime
);