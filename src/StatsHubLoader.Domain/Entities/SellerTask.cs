namespace StatsHubLoader.Domain.Entities;

public record SellerTask
{
    public required string Marketplace { get; init; }
    public required string TaskType { get; init; }
    public required string SellerId { get; init; }
    public required string ApiKey { get; init; }
    public string? Metadata { get; init; }
}