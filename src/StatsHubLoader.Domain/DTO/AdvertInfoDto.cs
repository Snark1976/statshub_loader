using System.Text.Json;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record AdvertInfoDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("dailyBudget")]
    int DailyBudget,
    [property: JsonPropertyName("advertId")]
    int AdvertId,
    [property: JsonPropertyName("status")] int Status,
    [property: JsonPropertyName("type")] int Type,
    [property: JsonPropertyName("paymentType")]
    string PaymentType,
    [property: JsonPropertyName("searchPluseState")]
    bool? SearchPluseState,
    [property: JsonPropertyName("endTime")]
    DateTimeOffset EndTime,
    [property: JsonPropertyName("createTime")]
    DateTimeOffset CreateTime,
    [property: JsonPropertyName("changeTime")]
    DateTimeOffset ChangeTime,
    [property: JsonPropertyName("startTime")]
    DateTimeOffset StartTime,
    [property: JsonPropertyName("autoParams")]
    AutoParamsDto? AutoParams,
    [property: JsonPropertyName("unitedParams")]
    IReadOnlyList<UnitedParamDto>? UnitedParams,
    [property: JsonPropertyName("auction_multibids")]
    IReadOnlyList<JsonElement>? AuctionMultibids
);

[PublicAPI]
public record AutoParamsDto(
    [property: JsonPropertyName("cpm")] int Cpm,
    [property: JsonPropertyName("subject")]
    AdvSubjectDto Subject,
    [property: JsonPropertyName("MenuIds")]
    object MenuIds,
    [property: JsonPropertyName("nms")] IReadOnlyList<int> Nms,
    [property: JsonPropertyName("active")] JsonElement ActiveDto,
    [property: JsonPropertyName("nmCPM")] IReadOnlyList<JsonElement> NmCpm
);

[PublicAPI]
public record AdvSubjectDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("id")] int Id
);

[PublicAPI]
public record UnitedParamDto(
    [property: JsonPropertyName("catalogCPM")]
    int CatalogCpm,
    [property: JsonPropertyName("searchCPM")]
    int SearchCpm,
    [property: JsonPropertyName("subject")]
    AdvSubjectDto AdvSubjectDto,
    [property: JsonPropertyName("MenuIds")]
    object MenuIds,
    [property: JsonPropertyName("menus")] IReadOnlyList<JsonElement> Menus,
    [property: JsonPropertyName("nms")] IReadOnlyList<int> Nms
);