using System.Text.Json.Serialization;

namespace StatsHubLoader.Domain.DTO
{
    public record OrderByDTO(
        [property: JsonPropertyName("field")] string Field,
        [property: JsonPropertyName("mode")] string Mode
    );

    public record PeriodDTO(
        [property: JsonPropertyName("begin")] string Begin,
        [property: JsonPropertyName("end")] string End
    );

    public record SalesFunnelRequestDTO(
        [property: JsonPropertyName("brandNames")] IReadOnlyList<string> BrandNames,
        [property: JsonPropertyName("objectIDs")] IReadOnlyList<int> ObjectIDs,
        [property: JsonPropertyName("tagIDs")] IReadOnlyList<int> TagIDs,
        [property: JsonPropertyName("nmIDs")] IReadOnlyList<int> NmIDs,
        [property: JsonPropertyName("timezone")] string Timezone,
        [property: JsonPropertyName("period")] PeriodDTO Period,
        [property: JsonPropertyName("orderBy")] OrderByDTO OrderBy,
        [property: JsonPropertyName("page")] int Page
    );


}
