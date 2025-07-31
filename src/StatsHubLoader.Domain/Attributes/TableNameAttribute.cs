namespace StatsHubLoader.Domain.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public class TableNameAttribute(string tableName) : Attribute
{
    public string TableName { get; } = tableName;
}