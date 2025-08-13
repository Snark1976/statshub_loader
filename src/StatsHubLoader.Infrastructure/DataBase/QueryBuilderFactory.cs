using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.DataBase;

/// <summary>
///     A factory for creating instances of IQueryBuilder.
/// </summary>
public class QueryBuilderFactory : IQueryBuilderFactory
{
    /// <summary>
    ///     Creates a new instance of IQueryBuilder.
    /// </summary>
    /// <returns>A new IQueryBuilder instance.</returns>
    public IQueryBuilder Create()
    {
        return new ClickHouseQueryBuilder();
    }
}