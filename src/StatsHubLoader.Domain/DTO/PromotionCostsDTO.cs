using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.DTO
{
    internal class PromotionCostsDTO;

    public record PromotionCostDTO(
        [property: JsonPropertyName("updNum")] int UpdNum,
        [property: JsonPropertyName("updTime")] DateTime? UpdTime,
        [property: JsonPropertyName("updSum")] int UpdSum,
        [property: JsonPropertyName("advertId")] int AdvertId,
        [property: JsonPropertyName("campName")] string CampName,
        [property: JsonPropertyName("advertType")] int AdvertType,
        [property: JsonPropertyName("paymentType")] string PaymentType,
        [property: JsonPropertyName("advertStatus")] int AdvertStatus
    );


}
