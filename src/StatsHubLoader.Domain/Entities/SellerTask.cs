using System.Text.Json.Serialization;

namespace StatsHubLoader.Domain.Entities;

public record SellerTask(
    [property: JsonRequired] string Marketplace,
    [property: JsonRequired] string TaskType,
    [property: JsonRequired] Guid SellerId,
    [property: JsonRequired] string ApiKey,
    string? Metadata
);