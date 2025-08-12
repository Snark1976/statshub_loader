using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record AdvertConfigDto(
    [property: JsonPropertyName("categories")]
    IReadOnlyList<AdvertCategoryDto> Categories,
    [property: JsonPropertyName("config")] IReadOnlyList<AdvertConfigRowDto> Config
);

[PublicAPI]
public record AdvertCategoryDto(
    [property: JsonPropertyName("cpm_min")]
    int CpmMin,
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Name
);

[PublicAPI]
public record AdvertConfigRowDto(
    [property: JsonPropertyName("description")]
    string Description,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("value")] string Value
);