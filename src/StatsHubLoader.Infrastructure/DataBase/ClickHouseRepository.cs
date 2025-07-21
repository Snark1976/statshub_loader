using ClickHouse.Client.ADO;
using ClickHouse.Client.Copy;
using ClickHouse.Client.Utility;
using StatsHubLoader.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using System.Reflection;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;

namespace StatsHubLoader.Infrastructure.DataBase;

/// <summary>
/// Реализация репозитория для работы с ClickHouse
/// </summary>
/// <typeparam name="T">Тип сущности для работы с репозиторием</typeparam>
public class ClickHouseRepository<T>(ClickHouseConnection connection) : IRepository<T>
{
    private string _tableName = typeof(T).Name;

    /// <summary>
    /// Массовая вставка данных в ClickHouse
    /// </summary>
    /// <param name="entities">Коллекция сущностей для вставки</param>
    /// <param name="cancellationToken">Токен отмены операции</param>
    public async Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken)
    {
        if (entities == null || !entities.Any())
            return;

        var properties = typeof(T).GetProperties();

        // Создаем bulk-копировщик для эффективной массовой вставки
        using var bulkCopy = new ClickHouseBulkCopy(connection)
        {
            DestinationTableName = _tableName,  // Целевая таблица
            ColumnNames = properties.Select(p => p.Name).ToArray(),  // Имена колонок
            BatchSize = 10000  // Размер пакета для вставки
        };

        await bulkCopy.InitAsync();

        var values = entities.Select(entity =>
            properties.Select(p => p.GetValue(entity)).ToArray()
        );

        await bulkCopy.WriteToServerAsync(values, cancellationToken);
    }


    /// <summary>
    /// Обновление сущности в ClickHouse
    /// </summary>
    /// <param name="entity">Сущность для обновления</param>
    /// <param name="cancellationToken">Токен отмены операции</param>
    public async Task UpdateAsync(T entity, CancellationToken cancellationToken)
    {
        if (entity == null) throw new ArgumentNullException(nameof(entity));

        // Формируем SQL запрос
        string sql = BuildUpdateSql(entity);

        // Выполняем запрос
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }


    /// <summary>
    /// Строит SQL запрос для обновления сущности
    /// </summary>
    /// <param name="entity">Сущность для обновления</param>
    /// <returns>SQL запрос для выполнения</returns>
    private string BuildUpdateSql(T entity)
    {
        var type = typeof(T);

        // Получаем свойства с атрибутом [UpdateKey]
        var keyProperties = type.GetProperties()
            .Select(prop => new
            {
                Property = prop,
                Attribute = prop.GetCustomAttribute<UpdateKeyAttribute>(true)
            })
            .Where(x => x.Attribute != null)
            .ToList();

        if (!keyProperties.Any())
        {
            throw new InvalidOperationException($"No properties with [UpdateKey] attribute found for type {type.Name}");
        }

        // Получаем все свойства для обновления (исключая ключевые)
        var updateProperties = type.GetProperties()
            .Where(prop => prop.CanRead &&
                          !prop.GetCustomAttributes<UpdateKeyAttribute>(true).Any())
            .ToList();

        if (!updateProperties.Any())
        {
            throw new InvalidOperationException($"No fields to update for type {type.Name}");
        }

        // Формируем словарь для SET
        var setValues = new Dictionary<string, object>();
        foreach (var prop in updateProperties)
        {
            setValues[prop.Name] = prop.GetValue(entity) ?? DBNull.Value;
        }

        // Используем IQueryBuilder для построения запроса
        var queryBuilder = new ClickHouseQueryBuilder()
            .Table(_tableName)
            .Update(setValues);

        // Формируем условия WHERE
        foreach (var keyProp in keyProperties)
        {
            var value = keyProp.Property.GetValue(entity);
            var operatorStr = GetOperatorString(keyProp.Attribute.Operator);

            queryBuilder.Where($"{keyProp.Property.Name} {operatorStr} {{0}}", value);
        }

        return queryBuilder.Build();
    }



    /// <summary>
    /// Удаляет сущность из базы данных по ключу
    /// </summary>
    /// <param name="entity">Сущность для удаления</param>
    /// <param name="cancellationToken">Токен отмены</param>
    public async Task DeleteAsync(T entity, CancellationToken cancellationToken)
    {
        if (entity == null) throw new ArgumentNullException(nameof(entity));

        // Формируем SQL запрос
        string sql = BuildDeleteSql(entity);

        // Выполняем запрос
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Строит SQL запрос для удаления сущности
    /// </summary>
    /// <param name="entity">Сущность для удаления</param>
    /// <returns>SQL запрос для выполнения</returns>
    private string BuildDeleteSql(T entity)
    {
        var type = typeof(T);

        // Получаем свойства с атрибутом [DeleteKey]
        var keyProperties = type.GetProperties()
            .Select(prop => new
            {
                Property = prop,
                Attribute = prop.GetCustomAttribute<DeleteKeyAttribute>(true)
            })
            .Where(x => x.Attribute != null)
            .ToList();

        if (!keyProperties.Any())
        {
            throw new InvalidOperationException($"No properties with [DeleteKey] attribute found for type {type.Name}");
        }

        // Используем IQueryBuilder для построения запроса
        var queryBuilder = new ClickHouseQueryBuilder()
            .Table(_tableName)
            .Delete();

        // Формируем условия WHERE
        foreach (var keyProp in keyProperties)
        {
            var value = keyProp.Property.GetValue(entity);
            var operatorStr = GetOperatorString(keyProp.Attribute.Operator);

            queryBuilder.Where($"{keyProp.Property.Name} {operatorStr} {{0}}", value);
        }

        return queryBuilder.Build();
    }

    /// <summary>
    /// Преобразует enum ComparisonOperator в SQL оператор
    /// </summary>
    /// <param name="op">Оператор сравнения</param>
    /// <returns>Строковое представление оператора</returns>
    private string GetOperatorString(ComparisonOperator op)
    {
        return op switch
        {
            ComparisonOperator.Equal => "=",
            ComparisonOperator.Less => "<",
            ComparisonOperator.More => ">",
            ComparisonOperator.NotEqual => "!=",
            ComparisonOperator.LessOrEqual => "<=",
            ComparisonOperator.MoreOrEqual => ">=",
            _ => throw new InvalidOperationException($"Unsupported operator: {op}")
        };
    }
}