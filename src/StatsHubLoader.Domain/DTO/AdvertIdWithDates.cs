using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record AdvertIdWithDates(
    [property: JsonPropertyName("id")] int Id, 
    [property: JsonPropertyName("dates")] string[] Dates
);