namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
///     Defines a factory for creating instances of IQueryBuilder.
/// </summary>
public interface IQueryBuilderFactory
{
    /// <summary>
    ///     Creates a new instance of IQueryBuilder.
    /// </summary>
    /// <returns>A new IQueryBuilder instance.</returns>
    IQueryBuilder Create();
}