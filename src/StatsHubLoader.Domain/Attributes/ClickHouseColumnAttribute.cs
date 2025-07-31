namespace StatsHubLoader.Domain.Attributes;

[AttributeUsage(AttributeTargets.Property)]
public class ClickHouseColumnAttribute(string columnType) : Attribute
{
    public string ColumnType { get; } = columnType;
}