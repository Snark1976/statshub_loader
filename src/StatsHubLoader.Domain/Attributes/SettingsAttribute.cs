namespace StatsHubLoader.Domain.Attributes;

/// <summary>
/// Specifies additional property settings for a ClickHouse table.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class SettingsAttribute(params string[] settings) : Attribute
{
    /// <summary>
    /// Gets the list of property settings (e.g., "version_column=LastChangeDate", "index_granularity=8192").
    /// </summary>
    public string[] Settings { get; } = settings;
}