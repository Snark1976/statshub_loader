using System.Globalization;
using System.Text;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.DataBase;

/// <summary>
/// A fluent builder for constructing SQL queries compatible with ClickHouse.
/// </summary>
public class ClickHouseQueryBuilder : IQueryBuilder
{
    private string? _tableName;
    private QueryType _queryType = QueryType.None;
    private readonly List<string> _selectColumns = [];
    private readonly List<string> _setClauses = [];
    private readonly List<string> _whereClauses = [];
    private readonly List<string> _orderByClauses = [];
    private int? _limit;
    private int? _offset;

    private enum QueryType
    {
        None,
        Select,
        Update,
        Delete
    }

    /// <summary>
    /// Specifies the table name for the query.
    /// </summary>
    /// <param name="tableName">The name of the table.</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="ArgumentException">Thrown if tableName is null or whitespace.</exception>
    /// <exception cref="InvalidOperationException">Thrown if a query type is already set.</exception>
    public IQueryBuilder From(string tableName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        if (_queryType != QueryType.None)
            throw new InvalidOperationException("Table name cannot be set after a query type has been specified.");

        _tableName = tableName;
        return this;
    }

    /// <summary>
    /// Specifies the columns to select in a SELECT query with optional sorting.
    /// </summary>
    /// <param name="columns">Comma-separated list of column names or "*".</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="ArgumentException">Thrown if columns is null, whitespace, or invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown if a different query type is already set.</exception>
    public IQueryBuilder Select(params string[] columns)
    {
        if (_queryType != QueryType.None && _queryType != QueryType.Select)
            throw new InvalidOperationException("Select can only be used if no other query type (Update or Delete) is set.");

        _queryType = QueryType.Select;

        columns = columns.Select(c => c.Trim()).Where(c => !string.IsNullOrEmpty(c)).ToArray();
        
        if (columns.Length == 0)
        {
            _selectColumns.Add("*");
        }
        else
        {
            _selectColumns.AddRange(columns);
        }

        return this;
    }

    /// <summary>
    /// Adds sorting clauses to the SELECT query.
    /// </summary>
    /// <param name="columns">Array of column names with optional ASC/DESC (e.g., "Date ASC", "NmId DESC").</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the query type is not Select.</exception>
    public IQueryBuilder OrderBy(params string[] columns)
    {
        if (_queryType != QueryType.Select)
            throw new InvalidOperationException("OrderBy can only be used with a SELECT query.");

        _orderByClauses.AddRange(columns.Select(c => c.Trim()).Where(c => !string.IsNullOrEmpty(c)));
        return this;
    }

    /// <summary>
    /// Adds pagination to the SELECT query.
    /// </summary>
    /// <param name="pageNumber">The page number (1-based).</param>
    /// <param name="pageSize">The number of items per page.</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="ArgumentException">Thrown if pageNumber or pageSize is invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown if the query type is not Select.</exception>
    public IQueryBuilder Paginate(int pageNumber, int pageSize)
    {
        if (_queryType != QueryType.Select)
            throw new InvalidOperationException("Paginate can only be used with a SELECT query.");

        if (pageNumber < 1) throw new ArgumentException("Page number must be greater than or equal to 1.", nameof(pageNumber));
        if (pageSize < 1) throw new ArgumentException("Page size must be greater than or equal to 1.", nameof(pageSize));

        _limit = pageSize;
        _offset = (pageNumber - 1) * pageSize;
        return this;
    }

    /// <summary>
    /// Adds fields to update in an UPDATE query.
    /// </summary>
    /// <param name="values">Dictionary of column names and their new values.</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="ArgumentException">Thrown if values is null or empty.</exception>
    /// <exception cref="InvalidOperationException">Thrown if a different query type is already set.</exception>
    public IQueryBuilder Update(Dictionary<string, object> values)
    {
        if (_queryType != QueryType.None && _queryType != QueryType.Update)
            throw new InvalidOperationException("Update can only be used if no other query type (Select or Delete) is set.");

        if (values == null || values.Count == 0)
            throw new ArgumentException("Values dictionary cannot be empty.", nameof(values));

        _queryType = QueryType.Update;

        foreach (KeyValuePair<string, object> kvp in values)
        {
            string formattedValue = FormatValue(kvp.Value);
            _setClauses.Add($"{EscapeIdentifier(kvp.Key)} = {formattedValue}");
        }

        return this;
    }

    /// <summary>
    /// Sets the query type to DELETE.
    /// </summary>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="InvalidOperationException">Thrown if a different query type is already set.</exception>
    public IQueryBuilder Delete()
    {
        if (_queryType != QueryType.None && _queryType != QueryType.Delete)
            throw new InvalidOperationException("Delete can only be used if no other query type (Select or Update) is set.");

        _queryType = QueryType.Delete;
        return this;
    }

    /// <summary>
    /// Adds a WHERE clause condition.
    /// </summary>
    /// <param name="items">Items for forming the WHERE clause</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="ArgumentException">Thrown if items is null or empty.</exception>
    /// <exception cref="InvalidOperationException">Thrown if no query type is set.</exception>
    public IQueryBuilder Where(List<(string Condition, object[] ConditionParams)> items)
    {
        if (items == null || items.Count == 0)
            throw new ArgumentException("Condition cannot be empty.", nameof(items));
        
        foreach ((string condition, object[] conditionParams) in items)
            Where(condition, conditionParams);
        return this;
    }
    
    /// <summary>
    /// Adds a WHERE clause condition.
    /// </summary>
    /// <param name="condition">Condition with placeholders {0}, {1}, etc.</param>
    /// <param name="conditionParams">Parameters to substitute into the condition.</param>
    /// <returns>The current query builder instance.</returns>
    /// <exception cref="ArgumentException">Thrown if condition is null or whitespace.</exception>
    /// <exception cref="InvalidOperationException">Thrown if no query type is set.</exception>
    public IQueryBuilder Where(string condition, params object[] conditionParams)
    {
        if (string.IsNullOrWhiteSpace(condition))
            throw new ArgumentException("Condition cannot be empty.", nameof(condition));

        for (int i = 0; i < conditionParams.Length; i++)
        {
            condition = condition.Replace($"{{{i}}}", FormatValue(conditionParams[i]));
        }

        _whereClauses.Add(condition);
        return this;
    }

    /// <summary>
    /// Builds the final SQL query string based on the query type.
    /// </summary>
    /// <returns>The constructed SQL query.</returns>
    /// <exception cref="InvalidOperationException">Thrown if table name is not set or query type is invalid.</exception>
    public string Build()
    {
        if (string.IsNullOrWhiteSpace(_tableName))
            throw new InvalidOperationException("Table name must be specified.");

        return _queryType switch
        {
            QueryType.None => throw new InvalidOperationException("Query type not selected."),
            QueryType.Select => BuildSelect(),
            QueryType.Update => BuildUpdate(),
            QueryType.Delete => BuildDelete(),
            _ => throw new InvalidOperationException("Unsupported query type.")
        };
    }

    /// <summary>
    /// Builds a SELECT query.
    /// </summary>
    /// <returns>The constructed SELECT query.</returns>
    /// <exception cref="InvalidOperationException">Thrown if no columns are specified for SELECT.</exception>
    private string BuildSelect()
    {
        if (_selectColumns.Count == 0)
            throw new InvalidOperationException("No columns specified for SELECT.");

        StringBuilder sqlBuilder = new();
        sqlBuilder.Append("SELECT ");
        sqlBuilder.Append(string.Join(", ", _selectColumns.Select(EscapeIdentifier)));
        sqlBuilder.Append($" FROM {EscapeIdentifier(_tableName!)}");

        if (_whereClauses.Count > 0)
        {
            sqlBuilder.Append(" WHERE ");
            sqlBuilder.Append(string.Join(" AND ", _whereClauses));
        }

        if (_orderByClauses.Count > 0)
        {
            sqlBuilder.Append(" ORDER BY ");
            sqlBuilder.Append(string.Join(", ", _orderByClauses));
        }

        if (_limit.HasValue && _offset.HasValue)
        {
            sqlBuilder.Append($" LIMIT {_limit} OFFSET {_offset}");
        }

        ClearState();
        return sqlBuilder.ToString();
    }

    /// <summary>
    /// Builds an UPDATE query.
    /// </summary>
    /// <returns>The constructed UPDATE query.</returns>
    /// <exception cref="InvalidOperationException">Thrown if no fields are specified for UPDATE.</exception>
    private string BuildUpdate()
    {
        if (_setClauses.Count == 0)
            throw new InvalidOperationException("No fields specified for UPDATE.");

        StringBuilder sqlBuilder = new();
        sqlBuilder.Append($"ALTER TABLE {EscapeIdentifier(_tableName!)} UPDATE ");
        sqlBuilder.Append(string.Join(", ", _setClauses));

        if (_whereClauses.Count > 0)
        {
            sqlBuilder.Append(" WHERE ");
            sqlBuilder.Append(string.Join(" AND ", _whereClauses));
        }

        ClearState();
        return sqlBuilder.ToString();
    }

    /// <summary>
    /// Builds a DELETE query.
    /// </summary>
    /// <returns>The constructed DELETE query.</returns>
    /// <exception cref="InvalidOperationException">Thrown if no WHERE clause is specified for DELETE.</exception>
    private string BuildDelete()
    {
        if (_whereClauses.Count == 0)
            throw new InvalidOperationException("WHERE clause is required for DELETE.");

        StringBuilder sqlBuilder = new();
        sqlBuilder.Append($"ALTER TABLE {EscapeIdentifier(_tableName!)} DELETE");

        if (_whereClauses.Count > 0)
        {
            sqlBuilder.Append(" WHERE ");
            sqlBuilder.Append(string.Join(" AND ", _whereClauses));
        }

        ClearState();
        return sqlBuilder.ToString();
    }

    /// <summary>
    /// Clears the builder state after query construction.
    /// </summary>
    private void ClearState()
    {
        _whereClauses.Clear();
        _selectColumns.Clear();
        _setClauses.Clear();
        _orderByClauses.Clear();
        _limit = null;
        _offset = null;
    }

    /// <summary>
    /// Formats a value as a string suitable for inclusion in a SQL query.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <returns>A string representation of the value.</returns>
    private static string FormatValue(object value)
    {
        if (value is null or DBNull)
            return "NULL";

        try
        {
            return value switch
            {
                string s => $"'{s.Replace("'", "''")}'",
                DateTime dt => $"'{dt:yyyy-MM-dd HH:mm:ss}'",
                Guid guid => $"'{guid}'",
                bool b => b ? "1" : "0",
                decimal d => d.ToString(CultureInfo.InvariantCulture),
                float f => f.ToString(CultureInfo.InvariantCulture),
                double d => d.ToString(CultureInfo.InvariantCulture),
                byte or sbyte or short or ushort or int or uint or long or ulong => value.ToString()!,
                Enum => $"'{value}'",
                IEnumerable<object> list => $"[{string.Join(", ", list.Select(FormatValue))}]",
                _ => value.ToString() ?? "NULL"
            };
        }
        catch
        {
            return "NULL";
        }
    }

    /// <summary>
    /// Escapes an identifier (table or column name) for safe use in SQL.
    /// </summary>
    /// <param name="identifier">The identifier to escape.</param>
    /// <returns>The escaped identifier.</returns>
    private static string EscapeIdentifier(string identifier)
    {
        if (identifier == "*" || identifier.StartsWith('`') && identifier.EndsWith('`')) return identifier;

        return $"`{identifier.Replace("`", "``")}`";
    }
}