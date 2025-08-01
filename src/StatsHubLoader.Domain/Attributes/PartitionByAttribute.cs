namespace StatsHubLoader.Domain.Attributes;

/// <summary>
/// Specifies the partitioning strategy for a ClickHouse table.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class PartitionByAttribute(string partitionExpression) : Attribute
{
    /// <summary>
    /// Gets the partitioning expression (e.g., "toYYYYMM(Date)").
    /// </summary>
    public string PartitionExpression { get; } =  partitionExpression;
}