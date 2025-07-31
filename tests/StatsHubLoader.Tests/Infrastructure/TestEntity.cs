using JetBrains.Annotations;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;

namespace StatsHubLoader.Tests.Infrastructure;

/// <summary>
/// Represents a test database model for ClickHouse migration tests.
/// </summary>
[PublicAPI]
[TableName("TestEntities")] // Необязательный атрибут
[TableEngine("MergeTree")] // Необязательный атрибут
public record TestEntity : ITestDbModel
{
    /// <summary>
    /// Gets or initializes the seller identifier.
    /// </summary>
    [ClickHouseColumn("UUID")]  // Необязательный атрибут
    public Guid SellerId { get; init; }

    /// <summary>
    /// Gets or initializes the product identifier.
    /// </summary>
    [SelectKey(ComparisonOperator.LessOrEqual)]
    [UpdateKey(ComparisonOperator.LessOrEqual)]
    [DeleteKey(ComparisonOperator.LessOrEqual)]
    [OrderBy(2)]
    public int NmId { get; init; }

    /// <summary>
    /// Gets or initializes the price of the product.
    /// </summary>
    [ClickHouseColumn("Decimal(18, 2)")] // Необязательный атрибут
    public decimal Price { get; init; }

    /// <summary>
    /// Gets or initializes the last change date.
    /// </summary>
    [ClickHouseColumn("DateTime")]  // Необязательный атрибут
    public DateTime LastChangeDate { get; init; }

    /// <summary>
    /// Gets or initializes the date for ordering.
    /// </summary>
    [UpdateKey(ComparisonOperator.Equal)]
    [OrderBy(1)]
    public DateTime Date { get; init; }
}