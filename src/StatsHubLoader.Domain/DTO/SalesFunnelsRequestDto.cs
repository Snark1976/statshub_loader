using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record OrderByDto(
    [property: JsonPropertyName("field")] string Field,
    [property: JsonPropertyName("mode")] string Mode
);

[PublicAPI]
public record PeriodDto(
    [property: JsonPropertyName("begin")] string Begin,
    [property: JsonPropertyName("end")] string End
);

[PublicAPI]
public record SalesFunnelRequestDto(
    [property: JsonPropertyName("brandNames")]
    IReadOnlyList<string> BrandNames,
    [property: JsonPropertyName("objectIDs")]
    IReadOnlyList<int> ObjectIDs,
    [property: JsonPropertyName("tagIDs")] IReadOnlyList<int> TagIDs,
    [property: JsonPropertyName("nmIDs")] IReadOnlyList<int> NmIDs,
    [property: JsonPropertyName("timezone")]
    string Timezone,
    [property: JsonPropertyName("period")] PeriodDto Period,
    [property: JsonPropertyName("orderBy")]
    OrderByDto OrderBy,
    [property: JsonPropertyName("page")] int Page
);