using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record PromotionCostDto(
    [property: JsonPropertyName("updNum")] int UpdNum,
    [property: JsonPropertyName("updTime")]
    DateTime? UpdTime,
    [property: JsonPropertyName("updSum")] int UpdSum,
    [property: JsonPropertyName("advertId")]
    int AdvertId,
    [property: JsonPropertyName("campName")]
    string CampName,
    [property: JsonPropertyName("advertType")]
    int AdvertType,
    [property: JsonPropertyName("paymentType")]
    string PaymentType,
    [property: JsonPropertyName("advertStatus")]
    int AdvertStatus
);