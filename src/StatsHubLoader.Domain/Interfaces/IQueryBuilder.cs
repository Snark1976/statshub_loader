namespace StatsHubLoader.Domain.Interfaces;

/// <summary>
///     Defines the contract for building SQL queries for ClickHouse.
/// </summary>
public interface IQueryBuilder
{
    /// <summary>
    ///     Specifies the table name for the query.
    /// </summary>
    /// <param name="tableName">The name of the table.</param>
    /// <returns>The current query builder instance.</returns>
    IQueryBuilder From(string tableName);

    /// <summary>
    ///     Specifies the columns to select in a SELECT query.
    /// </summary>
    /// <param name="columns">List of column names or "*" or empty (automatically replaced with "*").</param>
    /// <returns>The current query builder instance.</returns>
    IQueryBuilder Select(params string[] columns);

    /// <summary>
    ///     Adds fields to update in an UPDATE query.
    /// </summary>
    /// <param name="values">Dictionary of column names and their new values.</param>
    /// <returns>The current query builder instance.</returns>
    IQueryBuilder Update(Dictionary<string, object> values);

    /// <summary>
    ///     Sets the query type to DELETE.
    /// </summary>
    /// <returns>The current query builder instance.</returns>
    IQueryBuilder Delete();

    /// <summary>
    ///     Adds a WHERE clause condition.
    /// </summary>
    /// <param name="items">Items for forming the WHERE clause</param>
    /// <returns>The current query builder instance.</returns>
    IQueryBuilder Where(List<(string Condition, object[] ConditionParams)> items);

    /// <summary>
    ///     Adds a WHERE clause condition.
    /// </summary>
    /// <param name="condition">Условие с плейсхолдерами {0}, {1} и т.д.</param>
    /// <param name="conditionParams">Параметры для подстановки в условие</param>
    /// <returns>Текущий экземпляр построителя запросов</returns>
    IQueryBuilder Where(string condition, params object[] conditionParams);

    /// <summary>
    ///     Adds pagination to the SELECT query.
    /// </summary>
    /// <param name="pageNumber">The page number (1-based).</param>
    /// <param name="pageSize">The number of items per page.</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="ArgumentException">Thrown if pageNumber or pageSize is invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown if the query type is not Select.</exception>
    IQueryBuilder Paginate(int pageNumber, int pageSize);

    /// <summary>
    ///     Adds sorting clauses to the SELECT query.
    /// </summary>
    /// <param name="columns">Array of column names with optional ASC/DESC (e.g., "Date ASC", "NmId DESC").</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the query type is not Select.</exception>
    IQueryBuilder OrderBy(params string[] columns);

    /// <summary>
    ///     Builds the final SQL query string.
    /// </summary>
    /// <returns>The constructed SQL query.</returns>
    string Build();
}