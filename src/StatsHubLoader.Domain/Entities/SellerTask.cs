namespace StatsHubLoader.Domain.Entities;

public record SellerTask(
    string Marketplace,
    string TaskType,
    Guid SellerId,
    string ApiKey,
    string? Metadata
    );