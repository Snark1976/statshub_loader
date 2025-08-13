using System.Collections.Frozen;
using System.Data.Common;
using System.Reflection;
using ClickHouse.Client.ADO;
using ClickHouse.Client.Copy;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.DataBase;

/// <summary>
///     A generic repository implementation for performing database operations with ClickHouse.
/// </summary>
/// <typeparam name="T">The entity type that implements the <see cref="IDbModel" /> interface.</typeparam>
// ReSharper disable StaticMemberInGenericType
public class ClickHouseRepository<T>(ClickHouseConnection connection, IQueryBuilderFactory queryBuilderFactory) : IRepository<T> where T : IDbModel
{
    private static readonly string TableName = DbModelHelper.GetTableName<T>();
    private static readonly FrozenDictionary<Type, PropertyInfo[]> Properties;
    private static readonly string[] ColumnNames;
    private static readonly string[] OrderByProperties;

    /// <summary>
    ///     Initializes static members of the <see cref="ClickHouseRepository{T}" /> class.
    ///     Reflection is performed only once, assuming no dynamic changes to IDbModel implementations.
    /// </summary>
    static ClickHouseRepository()
    {
        PropertyInfo[] modelProperties = typeof(T).GetProperties();

        PropertyInfo[] orderByProperties = modelProperties.Where(p => Attribute.IsDefined(p, typeof(OrderByAttribute))).ToArray();

        ColumnNames = modelProperties.Select(p => p.Name).ToArray();

        Dictionary<Type, PropertyInfo[]> properties = new()
        {
            { typeof(T), modelProperties },
            { typeof(OrderByAttribute), orderByProperties },
            { typeof(SelectKeyAttribute), modelProperties.Where(p => Attribute.IsDefined(p, typeof(SelectKeyAttribute))).ToArray() },
            { typeof(UpdateKeyAttribute), modelProperties.Where(p => Attribute.IsDefined(p, typeof(UpdateKeyAttribute))).ToArray() },
            { typeof(DeleteKeyAttribute), modelProperties.Where(p => Attribute.IsDefined(p, typeof(DeleteKeyAttribute))).ToArray() }
        };
        Properties = properties.ToFrozenDictionary();

        OrderByProperties = orderByProperties
            .OrderBy(p => p.GetCustomAttribute<OrderByAttribute>()!.Order)
            .Select(p => p.Name)
            .ToArray();
    }

    /// <summary>
    ///     Performs a bulk insertion of entities into the ClickHouse database asynchronously.
    /// </summary>
    /// <param name="entities">The collection of entities to insert. Can be null or empty.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the bulk copy operation fails.</exception>
    public async Task AddRangeAsync(ICollection<T>? entities, CancellationToken cancellationToken)
    {
        if (entities == null || entities.Count == 0)
            return;

        // Initialize bulk copy for efficient mass insertion
        using ClickHouseBulkCopy bulkCopy = new(connection)
        {
            DestinationTableName = TableName, // Target table name
            ColumnNames = ColumnNames, // Column names from entity model properties
            BatchSize = 10000 // Batch size for insertion
        };

        await bulkCopy.InitAsync();

        IEnumerable<object?[]> values = entities.Select(entity =>
            Properties[typeof(T)].Select(p => p.GetValue(entity)).ToArray()
        );

        await bulkCopy.WriteToServerAsync(values, cancellationToken);
    }

    /// <summary>
    ///     Updates an entity in the ClickHouse database asynchronously.
    /// </summary>
    /// <param name="updatePattern">The update pattern to update.</param>
    /// <param name="whereClause">An optional custom WHERE clause to append to the query.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="updatePattern" /> is null.</exception>
    public async Task UpdateAsync(T updatePattern, string? whereClause = null, CancellationToken cancellationToken = default)
    {
        if (updatePattern == null) throw new ArgumentNullException(nameof(updatePattern));

        IQueryBuilder builder = queryBuilderFactory
            .Create()
            .From(TableName)
            .Where(GetWhereItems(updatePattern, typeof(UpdateKeyAttribute)))
            .Update(GetUpdatableValues(updatePattern));

        if (!string.IsNullOrWhiteSpace(whereClause)) builder.Where(whereClause);

        string sql = builder.Build();

        await using ClickHouseCommand? command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    ///     Deletes an entity from the ClickHouse database asynchronously based on its key properties.
    /// </summary>
    /// <param name="deletePattern">The delete pattern to delete.</param>
    /// <param name="whereClause">An optional custom WHERE clause to append to the query.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="deletePattern" /> is null.</exception>
    public async Task DeleteAsync(T? deletePattern, string? whereClause = null, CancellationToken cancellationToken = default)
    {
        IQueryBuilder builder = queryBuilderFactory
            .Create()
            .From(TableName)
            .Delete();

        if (deletePattern is not null)
            builder.Where(GetWhereItems(deletePattern, typeof(DeleteKeyAttribute)));

        if (!string.IsNullOrWhiteSpace(whereClause)) builder.Where(whereClause);

        string sql = builder.Build();

        await using ClickHouseCommand? command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    ///     Retrieves all entities of type T with pagination, optional pattern-based filtering, and custom WHERE clause.
    /// </summary>
    /// <param name="pattern">An optional pattern entity to filter results based on SelectKey attributes.</param>
    /// <param name="whereClause">An optional custom WHERE clause to append to the query.</param>
    /// <param name="orderByClause">Optional custom ORDER BY clause to override default sorting defined by [OrderBy] attributes (e.g., "CreatedAt DESC").</param>
    /// <param name="pageNumber">The page number (1-based).</param>
    /// <param name="pageSize">The number of items per page.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A list of entities matching the criteria.</returns>
    /// <exception cref="ArgumentException">Thrown if pageNumber or pageSize is invalid.</exception>
    public async Task<List<T>> GetEntitiesAsync(
        T? pattern = default,
        string? whereClause = null,
        string? orderByClause = null,
        int pageNumber = 1,
        int pageSize = 1000,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) throw new ArgumentException("Page number must be greater than or equal to 1.", nameof(pageNumber));
        if (pageSize < 1) throw new ArgumentException("Page size must be greater than or equal to 1.", nameof(pageSize));

        IQueryBuilder queryBuilder = queryBuilderFactory
            .Create()
            .From(TableName)
            .Select(ColumnNames)
            // Используем пользовательскую сортировку, если указана, иначе стандартную
            .OrderBy(orderByClause is null ? OrderByProperties : [orderByClause])
            .Paginate(pageNumber, pageSize);

        if (pattern != null) queryBuilder.Where(GetWhereItems(pattern, typeof(SelectKeyAttribute)));

        if (!string.IsNullOrWhiteSpace(whereClause)) queryBuilder.Where(whereClause);

        string sql = queryBuilder.Build();

        await using ClickHouseCommand? command = connection.CreateCommand();
        command.CommandText = sql;
        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        List<T> items = await MapToEntitiesAsync(reader, cancellationToken);

        return items;
    }

    /// <summary>
    ///     Maps data from a DbDataReader to a list of entities asynchronously.
    /// </summary>
    /// <param name="reader">The DbDataReader containing the data.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A list of mapped entities.</returns>
    private static async Task<List<T>> MapToEntitiesAsync(DbDataReader reader, CancellationToken cancellationToken)
    {
        List<T> entities = [];
        while (await reader.ReadAsync(cancellationToken)) entities.Add(MapToEntity(reader));
        return entities;
    }

    /// <summary>
    /// Maps a single row from a DbDataReader to an entity instance.
    /// </summary>
    /// <param name="reader">The DbDataReader containing the data.</param>
    /// <returns>A mapped entity instance.</returns>
    private static T MapToEntity(DbDataReader reader)
    {
        T instance = Activator.CreateInstance<T>();

        foreach (PropertyInfo prop in Properties[typeof(T)])
        {
            if (!prop.CanWrite) continue;

            int ordinal = reader.GetOrdinal(prop.Name);
            if (reader.IsDBNull(ordinal)) continue;

            object value = reader.GetValue(ordinal);
            Type sourceType = value.GetType();
            Type targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;

            try
            {
                object? convertedValue = ConvertValue(value, sourceType, targetType);
                prop.SetValue(instance, convertedValue);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Failed to map column '{prop.Name}' from type {sourceType.Name} to {targetType.Name}.", ex);
            }
        }

        return instance;
    }

    /// <summary>
    /// Converts a value from the source type to the target type with specific handling for known type pairs.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <param name="sourceType">The source type of the value.</param>
    /// <param name="targetType">The target type to convert to.</param>
    /// <returns>The converted value.</returns>
    private static object? ConvertValue(object value, Type sourceType, Type targetType)
    {
        // Handle same type or compatible types directly
        if (sourceType == targetType || targetType.IsAssignableFrom(sourceType))
            return value;

        // Handle DateOnly from DateTime
        if (targetType == typeof(DateOnly) && sourceType == typeof(DateTime))
            return DateOnly.FromDateTime((DateTime)value);

        // Handle nullable types
        if (Nullable.GetUnderlyingType(targetType) is { } underlyingType)
        {
            return value == DBNull.Value ? null : ConvertValue(value, sourceType, underlyingType);
        }

        // Fallback to standard conversion
        try
        {
            return Convert.ChangeType(value, targetType);
        }
        catch (InvalidCastException ex)
        {
            throw new InvalidCastException(
                $"Cannot convert value of type {sourceType.Name} to {targetType.Name}.", ex);
        }
    }

    /// <summary>
    ///     Retrieves a dictionary of updatable values from the entity, excluding key and order-by properties.
    /// </summary>
    /// <param name="entity">The entity to extract values from.</param>
    /// <returns>A dictionary of column names and their values, excluding key and order-by fields.</returns>
    private static Dictionary<string, object> GetUpdatableValues(T entity)
    {
        return Properties[typeof(T)]
            .Except(Properties[typeof(UpdateKeyAttribute)])
            .Except(Properties[typeof(OrderByAttribute)])
            .ToDictionary(
                prop => prop.Name,
                prop => prop.GetValue(entity) ?? DBNull.Value
            );
    }

    /// <summary>
    ///     Builds the WHERE clause conditions based on the specified key attribute type.
    /// </summary>
    /// <param name="pattern">The pattern to extract key values from.</param>
    /// <param name="attributeType">The type of attribute to filter properties (e.g., UpdateKeyAttribute or DeleteKeyAttribute).</param>
    /// <returns>A list of tuples containing the condition string and its parameters.</returns>
    private static List<(string, object[])> GetWhereItems(T pattern, Type attributeType)
    {
        return Properties[attributeType]
            .Select(prop => (
                $"{prop.Name} {GetOperatorString(prop.GetCustomAttribute(attributeType) as ComparisonAttributeBase)} {{0}}",
                new[] { prop.GetValue(pattern) ?? DBNull.Value }))
            .ToList();
    }

    /// <summary>
    ///     Converts a <see cref="ComparisonOperator" /> enum value to its corresponding SQL operator string.
    /// </summary>
    /// <param name="attribute">The comparison attribute base for operator extraction.</param>
    /// <returns>The SQL operator string or '=' if the operator is null.</returns>
    /// <exception cref="InvalidOperationException">Thrown when an unsupported operator is provided.</exception>
    private static string GetOperatorString(ComparisonAttributeBase? attribute)
    {
        return attribute?.Operator switch
        {
            null => "=",
            ComparisonOperator.Equal => "=",
            ComparisonOperator.Less => "<",
            ComparisonOperator.More => ">",
            ComparisonOperator.NotEqual => "!=",
            ComparisonOperator.LessOrEqual => "<=",
            ComparisonOperator.MoreOrEqual => ">=",
            _ => throw new InvalidOperationException($"Unsupported operator: {attribute.Operator}")
        };
    }
}