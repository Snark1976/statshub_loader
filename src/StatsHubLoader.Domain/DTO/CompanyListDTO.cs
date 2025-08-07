using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.DTO
{
    public record AdvertDTO(
        [property: JsonPropertyName("type")] int Type,
        [property: JsonPropertyName("status")] int Status,
        [property: JsonPropertyName("count")] int Count,
        [property: JsonPropertyName("advert_list")] IReadOnlyList<AdvertListDTO> AdvertList
    );

    public record AdvertListDTO(
        [property: JsonPropertyName("advertId")] int AdvertId,
        [property: JsonPropertyName("changeTime")] DateTime ChangeTime
    );

    public record CompanyListDTO(
        [property: JsonPropertyName("adverts")] IReadOnlyList<AdvertDTO> Adverts,
        [property: JsonPropertyName("all")] int All
    );


}
