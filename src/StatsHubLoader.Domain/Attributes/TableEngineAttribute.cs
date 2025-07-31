namespace StatsHubLoader.Domain.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public class TableEngineAttribute(string engine, string? versionColumn = null) : Attribute
{
    public string Engine { get; } = engine;
    public string? VersionColumn { get; } = versionColumn;
}