using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record AcceptanceDto(
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("giCreateDate")] DateOnly GiCreateDate,
    [property: JsonPropertyName("incomeId")] int IncomeId,
    [property: JsonPropertyName("nmID")] int NmId,
    [property: JsonPropertyName("shkCreateDate")] DateOnly ShkCreateDate,
    [property: JsonPropertyName("subjectName")] string SubjectName,
    [property: JsonPropertyName("total")] double Total
);