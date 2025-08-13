using System.Reflection;
using Humanizer;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.DataBase;

public static class DbModelHelper
{
    /// <summary>
    ///     Retrieves the table name for the specified model type.
    /// </summary>
    /// <typeparam name="T">The model type implementing TModel.</typeparam>
    /// <returns>The name of the table.</returns>
    public static string GetTableName<T>() where T : IDbModel
    {
        Type type = typeof(T);
        TableNameAttribute? tableAttr = type.GetCustomAttribute<TableNameAttribute>();
        return tableAttr?.TableName ?? type.Name.Pluralize();
    }

    /// <summary>
    ///     Retrieves the table engine for the specified model type.
    /// </summary>
    /// <typeparam name="T">The model type implementing TModel.</typeparam>
    /// <returns>The table engine name (defaults to "MergeTree").</returns>
    public static string GetTableEngine<T>()
    {
        TableEngineAttribute? engineAttr = typeof(T).GetCustomAttribute<TableEngineAttribute>();
        return engineAttr?.Engine ?? "MergeTree()";
    }

    /// <summary>
    ///     Retrieves the column definitions from the specified model type.
    /// </summary>
    /// <typeparam name="T">The model type implementing TModel.</typeparam>
    /// <returns>A list of tuples containing column names and their types.</returns>
    public static List<(string Name, string Type)> GetModelColumns<T>()
    {
        return typeof(T).GetProperties()
            .Select(prop => (
                prop.Name,
                prop.GetCustomAttribute<ClickHouseColumnAttribute>()?.ColumnType ?? MapToClickHouseType(prop.PropertyType)))
            .ToList();
    }

    /// <summary>
    ///     Retrieves the list of columns to order by from the specified model type.
    /// </summary>
    /// <typeparam name="T">The model type implementing TModel.</typeparam>
    /// <returns>A list of column names to order by.</returns>
    public static List<string> GetOrderByColumns<T>()
    {
        return typeof(T).GetProperties()
            .Where(p => p.GetCustomAttribute<OrderByAttribute>() != null)
            .OrderBy(p => p.GetCustomAttribute<OrderByAttribute>()?.Order ?? int.MaxValue)
            .Select(p => p.Name)
            .ToList();
    }

    /// <summary>
    ///     Retrieves the partition by expression from the model type's attributes.
    /// </summary>
    /// <typeparam name="T">The model type to inspect.</typeparam>
    /// <returns>The partition expression or null if not specified.</returns>
    public static string? GetPartitionByExpression<T>()
    {
        return typeof(T).GetCustomAttribute<PartitionByAttribute>()?.PartitionExpression;
    }

    /// <summary>
    ///     Retrieves the property settings from the model type's attributes.
    /// </summary>
    /// <typeparam name="T">The model type to inspect.</typeparam>
    /// <returns>A string of settings or empty string if not specified.</returns>
    public static string? GetPropertySettings<T>()
    {
        SettingsAttribute? attribute = typeof(T).GetCustomAttribute<SettingsAttribute>();
        return attribute?.Settings.Length > 0 ? string.Join(", ", attribute.Settings) : null;
    }

    /// <summary>
    ///     Maps a .NET type to its corresponding ClickHouse type.
    /// </summary>
    /// <param name="type">The .NET type to map.</param>
    /// <returns>The ClickHouse type as a string.</returns>
    /// <exception cref="NotSupportedException">Thrown when the type is not supported.</exception>
    private static string MapToClickHouseType(Type type)
    {
        if (type == typeof(int)) return "Int32";
        if (type == typeof(long)) return "Int64";
        if (type == typeof(double)) return "Float64";
        if (type == typeof(string)) return "String";
        if (type == typeof(bool)) return "UInt8"; // Note: ClickHouse uses UInt8 for boolean (0=false, 1=true) as it lacks a native Boolean type.
        if (type == typeof(DateTime)) return "DateTime";
        if (type == typeof(DateOnly)) return "Date";
        if (type == typeof(Guid)) return "UUID";
        if (Nullable.GetUnderlyingType(type) != null)
            return $"Nullable({MapToClickHouseType(Nullable.GetUnderlyingType(type)!)})";
        throw new NotSupportedException($"Type {type.Name} is not supported for ClickHouse mapping.");
    }
}