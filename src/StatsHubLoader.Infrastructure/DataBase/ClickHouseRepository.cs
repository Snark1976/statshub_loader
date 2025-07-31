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
/// A generic repository implementation for performing database operations with ClickHouse.
/// </summary>
/// <typeparam name="T">The entity type that implements the <see cref="IDbModel"/> interface.</typeparam>
// ReSharper disable StaticMemberInGenericType
public class ClickHouseRepository<T>(ClickHouseConnection connection, IQueryBuilderFactory queryBuilderFactory) : IRepository<T> where T : IDbModel
{
    private static readonly string TableName = DbModelHelper.GetTableName<T>();
    private static readonly FrozenDictionary<Type, PropertyInfo[]> Properties;
    private static readonly string[] ColumnNames;
    private static readonly string[] OrderByProperties;

    static ClickHouseRepository()
    {
        // Обращение к рефлексии выполняется только однажды, при первом обращении к классу.
        // Подразумевается, что в коде не будет использоваться динамическое изменение реализаций IDbModel.
        PropertyInfo[] modelProperties = typeof(T).GetProperties();
        
        ColumnNames = modelProperties.Select(p => p.Name).ToArray();
        
        Dictionary<Type, PropertyInfo[]> properties = new()
        {
            { typeof (T), modelProperties },
            { typeof (UpdateKeyAttribute), modelProperties.Where(p => Attribute.IsDefined(p, typeof(UpdateKeyAttribute))).ToArray() },
            { typeof (DeleteKeyAttribute), modelProperties.Where(p => Attribute.IsDefined(p, typeof(DeleteKeyAttribute))).ToArray() },
            { typeof (OrderByAttribute), modelProperties.Where(p => Attribute.IsDefined(p, typeof(OrderByAttribute))).ToArray() },
        };
        Properties = properties.ToFrozenDictionary();

        OrderByProperties = modelProperties
            .Where(p => Attribute.IsDefined(p, typeof(OrderByAttribute)))
            .OrderBy(p => p.GetCustomAttribute<OrderByAttribute>()!.Order)
            .Select(p => p.Name)
            .ToArray();
    }

    /// <summary>
    /// Performs a bulk insertion of entities into the ClickHouse database asynchronously.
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
            ColumnNames = ColumnNames, // Column names from entity ModelProperties
            BatchSize = 10000 // Batch size for insertion
        };

        await bulkCopy.InitAsync();

        IEnumerable<object?[]> values = entities.Select(entity =>
            Properties[typeof(T)].Select(p => p.GetValue(entity)).ToArray()
        );

        await bulkCopy.WriteToServerAsync(values, cancellationToken);
    }

    /// <summary>
    /// Updates an entity in the ClickHouse database asynchronously.
    /// </summary>
    /// <param name="updatePattern">The updatePattern to update.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="updatePattern"/> is null.</exception>
    public async Task UpdateAsync(T updatePattern, CancellationToken cancellationToken)
    {
        if (updatePattern == null) throw new ArgumentNullException(nameof(updatePattern));
        
        IQueryBuilder builder = queryBuilderFactory.Create();

        string sql = builder
            .From(TableName)
            .Where(GetWhereItems(updatePattern, typeof(UpdateKeyAttribute)))
            .Update(GetUpdatableValues(updatePattern))
            .Build();
        
        await using ClickHouseCommand? command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Deletes an deletePattern from the ClickHouse database asynchronously based on its key ModelProperties.
    /// </summary>
    /// <param name="deletePattern">The deletePattern to delete.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="deletePattern"/> is null.</exception>
    public async Task DeleteAsync(T deletePattern, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(deletePattern);

        // Create a new query builder instance for this operation
        IQueryBuilder builder = queryBuilderFactory.Create();

        string sql = builder
            .From(TableName)
            .Where(GetWhereItems(deletePattern, typeof(DeleteKeyAttribute)))
            .Delete()
            .Build();
        
        await using ClickHouseCommand? command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
    
    /// <summary>
    /// Retrieves all entities of type T with pagination support.
    /// </summary>
    /// <param name="pageNumber">The page number (1-based).</param>
    /// <param name="pageSize">The number of items per page.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A tuple containing the list of entities and total count.</returns>
    public async Task<List<T>> GetAllAsync(
        int pageNumber = 1, 
        int pageSize = 1000, 
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) throw new ArgumentException("Page number must be greater than or equal to 1.", nameof(pageNumber));
        if (pageSize < 1) throw new ArgumentException("Page size must be greater than or equal to 1.", nameof(pageSize));

        IQueryBuilder queryBuilder = queryBuilderFactory.Create();
        string sql = queryBuilder
            .From(TableName)
            .Select("*")
            .OrderBy(OrderByProperties)
            .Paginate(pageNumber, pageSize)
            .Build();

        await using ClickHouseCommand? command = connection.CreateCommand();
        command.CommandText = sql;
        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        List<T> items = await MapToEntitiesAsync(reader, cancellationToken);

        return items;
    }

    private static async Task<List<T>> MapToEntitiesAsync(DbDataReader reader, CancellationToken cancellationToken)
    {
        List<T> entities = [];
        while (await reader.ReadAsync(cancellationToken))
        {
            entities.Add(MapToEntity(reader));
        }
        return entities;
    }

    private static T MapToEntity(DbDataReader reader)
    {
        T instance = Activator.CreateInstance<T>();

        foreach (PropertyInfo prop in Properties[typeof(T)])
        {
            if (!prop.CanWrite)
            {
                continue;
            }

            int ordinal = reader.GetOrdinal(prop.Name);
            if (reader.IsDBNull(ordinal)) continue;

            object value = reader.GetValue(ordinal);
            Type targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;

            prop.SetValue(instance, Convert.ChangeType(value, targetType));
        }
        
        return instance;
    }

    /// <summary>
    /// Retrieves a dictionary of updatable values from the entity.
    /// </summary>
    /// <param name="entity">The entity to extract values from.</param>
    /// <returns>A dictionary of column names and their values.</returns>
    private static Dictionary<string, object> GetUpdatableValues(T entity) => Properties[typeof(T)]
        .Except(Properties[typeof(UpdateKeyAttribute)])
        .Except(Properties[typeof(OrderByAttribute)])
        .ToDictionary(
            prop => prop.Name,
            prop => prop.GetValue(entity) ?? DBNull.Value
        );

    /// <summary>
    /// Builds the WHERE clause conditions based on the specified key attribute type.
    /// </summary>
    /// <param name="pattern">The pattern to extract key values from.</param>
    /// <param name="attributeType">The type of attribute to filter ModelProperties (e.g., UpdateKeyAttribute or DeleteKeyAttribute).</param>
    /// <returns>A formatted WHERE clause string with placeholders replaced by formatted values.</returns>
    private static List<(string, object[])> GetWhereItems(T pattern, Type attributeType) => Properties[attributeType]
        .Select(prop => ( 
            $"{prop.Name} {GetOperatorString(prop.GetCustomAttribute(attributeType) as ComparisonAttributeBase)} {{0}}",
            new[] {prop.GetValue(pattern) ?? DBNull.Value}))
        .ToList();

    /// <summary>
    /// Converts a <see cref="ComparisonOperator"/> enum value to its corresponding SQL operator string.
    /// </summary>
    /// <param name="attribute">ComparisonAttributeBase for operator extraction.</param>
    /// <returns>The SQL operator string or '=' if the operator is null.</returns>
    /// <exception cref="InvalidOperationException">Thrown when an unsupported operator is provided.</exception>
    private static string GetOperatorString(ComparisonAttributeBase? attribute) => attribute?.Operator switch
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