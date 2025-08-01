using System.Data.Common;
using System.Reflection;
using ClickHouse.Client.ADO;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.Exceptions;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.DataBase;

/// <summary>
/// Service responsible for managing database migrations for ClickHouse tables.
/// </summary>
/// <typeparam name="TModel">The model type constraint, must implement IDbModel.</typeparam>
/// <param name="connection">The ClickHouse database connection.</param>
/// <param name="logger">The logger instance for diagnostic purposes.</param>
public class ClickHouseMigrationService<TModel>(ClickHouseConnection connection, ILogger<ClickHouseMigrationService<TModel>> logger) 
    where TModel : IDbModel
{
    private readonly ClickHouseConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly ILogger<ClickHouseMigrationService<TModel>> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Applies migrations for all types implementing TModel in the specified assembly.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a migration fails for a specific type.</exception>
    public async Task ApplyAllMigrationsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting migration for all {TModel} types...", typeof(TModel).Name);
        Assembly assembly = typeof(TModel).Assembly;
        
        // Create database if it doesn't exist using a temporary connection without database
        string databaseName = GetDatabaseNameFromConnection();
        await CreateDatabaseIfNotExistsAsync(databaseName, cancellationToken);
        
        List<Type> modelTypes = assembly.GetTypes()
            .Where(t => typeof(TModel).IsAssignableFrom(t) && t is { IsInterface: false, IsAbstract: false })
            .ToList();

        if (modelTypes.Count == 0)
        {
            _logger.LogWarning("No {TModel} types found in assembly {AssemblyName}.", typeof(TModel).Name, assembly.GetName().Name);
            return;
        }

        _logger.LogDebug("Found {Count} {TModel} types: {Types}", 
            modelTypes.Count, typeof(TModel), string.Join(", ", modelTypes.Select(t => t.Name)));

        foreach (Type type in modelTypes)
        {
            try
            {
                await ApplyMigrationsAsync(type, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to apply migrations for type {TypeName}.", type.Name);
                throw new InvalidOperationException($"Migration failed for type {type.Name}.", ex);
            }
        }

        _logger.LogInformation("All migrations applied successfully.");
    }

    /// <summary>
    /// Applies migrations for the specified model type by creating or updating the table schema.
    /// </summary>
    /// <typeparam name="T">The model type implementing TModel.</typeparam>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task ApplyMigrationsAsync<T>(CancellationToken cancellationToken = default) where T : TModel
    {
        _logger.LogInformation("Applying migrations for type {TypeName}...", typeof(T).Name);
        string tableName = DbModelHelper.GetTableName<T>();
        List<(string Name, string Type)> modelColumns = DbModelHelper.GetModelColumns<T>();


        bool tableExists = await TableExistsAsync(tableName, cancellationToken);
        if (!tableExists)
        {
            await CreateTableAsync<T>(tableName, modelColumns, cancellationToken);
            _logger.LogInformation("Table {TableName} created successfully.", tableName);
            return;
        }

        List<(string Name, string Type)> existingColumns = await GetTableColumnsAsync(tableName, cancellationToken);
        await ValidateAndUpdateSchemaAsync(tableName, modelColumns, existingColumns, cancellationToken);
        _logger.LogInformation("Schema for table {TableName} validated and updated.", tableName);
    }

    /// <summary>
    /// Applies migrations for the specified model type by creating or updating the table schema.
    /// </summary>
    /// <param name="type">The type implementing TModel.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async Task ApplyMigrationsAsync(Type type, CancellationToken cancellationToken)
    {
        if (!typeof(TModel).IsAssignableFrom(type) || type.IsInterface || type.IsAbstract)
        {
            _logger.LogWarning("Type {TypeName} is not a valid {TModel} implementation.", type.Name, typeof(TModel).Name);
            return;
        }

        MethodInfo method = GetType().GetMethod(nameof(ApplyMigrationsAsync))!.MakeGenericMethod(type);
        await (Task)method.Invoke(this, [cancellationToken])!;
    }

    /// <summary>
    /// Checks if the specified table exists in the database.
    /// </summary>
    /// <param name="tableName">The name of the table to check.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>True if the table exists, false otherwise.</returns>
    private async Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken)
    {
        await using ClickHouseCommand cmd = _connection.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM system.tables WHERE name = '{tableName}'";
        _logger.LogDebug("Checking if table {TableName} exists...", tableName);
        int count = Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
        bool exists = count > 0;
        _logger.LogDebug("Table {TableName} exists: {Exists}", tableName, exists);
        return exists;
    }

    /// <summary>
    /// Creates a new table in the database based on the provided schema.
    /// </summary>
    /// <typeparam name="T">The model type implementing TModel.</typeparam>
    /// <param name="tableName">The name of the table to create.</param>
    /// <param name="columns">The list of column definitions.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no columns are defined.</exception>
    private async Task CreateTableAsync<T>(
        string tableName, 
        List<(string Name, string Type)> columns, 
        CancellationToken cancellationToken)
    {
        if (columns.Count == 0)
            throw new InvalidOperationException($"No columns defined for table {tableName}.");

        List<string> columnDefs = columns.Select(c => $"{c.Name} {c.Type}").ToList();
        
        string engine = DbModelHelper.GetTableEngine<T>();
        
        List<string> orderByColumns = DbModelHelper.GetOrderByColumns<T>();
        string orderBy = orderByColumns.Count != 0 
            ? $"ORDER BY ({string.Join(", ", orderByColumns)})" 
            : throw new InvalidOperationException($"Sorting is not set (no OrderBy attributes) for table `{tableName}`.");
        
        string? partitionBy = DbModelHelper.GetPartitionByExpression<T>();
        string? settings = DbModelHelper.GetPropertySettings<T>();
        
        string sql = $"""
            CREATE TABLE IF NOT EXISTS {tableName} (
                {string.Join(", ", columnDefs)}
            ) ENGINE = {engine}
            {orderBy}
            {(!string.IsNullOrEmpty(partitionBy) ? $"PARTITION BY {partitionBy}" : "")}
            {(!string.IsNullOrEmpty(settings) ? $"SETTINGS {settings}" : "")}
            """;
        
        await using ClickHouseCommand cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        _logger.LogDebug("Executing CREATE TABLE: {Sql}", sql);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
        _logger.LogInformation("Table {TableName} created successfully.", tableName);
    }

    /// <summary>
    /// Retrieves the column definitions from the specified table.
    /// </summary>
    /// <param name="tableName">The name of the table to query.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A list of tuples containing column names and their types.</returns>
    private async Task<List<(string Name, string Type)>> GetTableColumnsAsync(string tableName, 
        CancellationToken cancellationToken)
    {
        await using ClickHouseCommand cmd = _connection.CreateCommand();
        cmd.CommandText = $"SELECT name, type FROM system.columns WHERE table = '{tableName}'";
        _logger.LogDebug("Fetching columns for table {TableName}...", tableName);

        List<(string Name, string Type)> columns = [];
        await using DbDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            string name = reader.GetString(0);
            string type = reader.GetString(1);
            columns.Add((name, type));
        }
        _logger.LogDebug("Found columns for table {TableName}: {Columns}", tableName, 
            string.Join(", ", columns.Select(c => $"{c.Name}:{c.Type}")));
        return columns;
    }

    /// <summary>
    /// Validates and updates the schema of an existing table based on the model.
    /// </summary>
    /// <param name="tableName">The name of the table to validate.</param>
    /// <param name="modelColumns">The list of expected column definitions from the model.</param>
    /// <param name="existingColumns">The list of existing column definitions in the table.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="SchemaMismatchException">Thrown when a schema mismatch is detected (e.g., incompatible types).</exception>
    private async Task ValidateAndUpdateSchemaAsync(
        string tableName, 
        List<(string Name, string Type)> modelColumns, 
        List<(string Name, string Type)> existingColumns, 
        CancellationToken cancellationToken)
    {
        _logger.LogDebug("Validating schema for table {TableName}...", tableName);

        List<string> mismatches = [];
        foreach ((string Name, string Type) modelCol in modelColumns)
        {
            (string Name, string Type) existingCol = existingColumns.FirstOrDefault(c => c.Name == modelCol.Name);
            if (existingCol == default)
            {
                // Добавление нового столбца
                await AddColumnAsync(tableName, modelCol.Name, modelCol.Type, cancellationToken);
                continue;
            }

            // Нормализация и проверка совместимости типов
            string normalizedModelType = modelCol.Type.ToUpperInvariant();
            string normalizedExistingType = existingCol.Type.ToUpperInvariant();
            if (!AreTypesCompatible(normalizedModelType, normalizedExistingType))
            {
                mismatches.Add($"Column {modelCol.Name} type mismatch: expected {modelCol.Type}, found {existingCol.Type}");
            }
            _logger.LogDebug("Column {ColumnName} type validated: {Type}", modelCol.Name, modelCol.Type);
        }

        if (mismatches.Count != 0)
        {
            _logger.LogError("Schema mismatch for table {TableName}: {Mismatches}", tableName, string.Join(", ", mismatches));
            throw new SchemaMismatchException(tableName, mismatches);
        }

        // Логируем лишние столбцы
        List<(string Name, string Type)> extraColumns = existingColumns
            .Where(ec => modelColumns.All(mc => mc.Name != ec.Name))
            .ToList();
        if (extraColumns.Count != 0)
        {
            _logger.LogWarning("Extra columns found in table {TableName}: {Columns}", 
                tableName, string.Join(", ", extraColumns.Select(c => c.Name)));
        }
    }

    /// <summary>
    /// Adds a new column to an existing table.
    /// </summary>
    /// <param name="tableName">The name of the table to modify.</param>
    /// <param name="columnName">The name of the column to add.</param>
    /// <param name="columnType">The type of the column to add.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async Task AddColumnAsync(string tableName, string columnName, string columnType, CancellationToken cancellationToken)
    {
        await using ClickHouseCommand cmd = _connection.CreateCommand();
        cmd.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnType}";
        _logger.LogDebug("Executing ALTER TABLE to add column: {ColumnName} {ColumnType}", columnName, columnType);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
        _logger.LogInformation("Added column {ColumnName} to table {TableName}.", columnName, tableName);
    }

    /// <summary>
    /// Checks if two ClickHouse types are compatible.
    /// </summary>
    /// <param name="modelType">The expected type from the model.</param>
    /// <param name="existingType">The existing type in the database.</param>
    /// <returns>True if types are compatible, false otherwise.</returns>
    private static bool AreTypesCompatible(string modelType, string existingType)
    {
        while (true)
        {
            // Нормализация типов
            modelType = modelType.ToUpperInvariant();
            existingType = existingType.ToUpperInvariant();

            // Прямое соответствие или синонимы
            if (modelType == existingType) return true;
            if (!modelType.StartsWith("NULLABLE(") || !existingType.StartsWith("NULLABLE(")) return false;
            modelType = modelType[9..^1];
            existingType = existingType[9..^1];
        }
    }

    /// <summary>
    /// Extracts the database name from the connection string.
    /// </summary>
    /// <returns>The database name as a string.</returns>
    private string GetDatabaseNameFromConnection()
    {
        string connectionString = _connection.ConnectionString;
        const string databasePrefix = "Database=";
        int startIndex = connectionString.IndexOf(databasePrefix, StringComparison.Ordinal) + databasePrefix.Length;
        int endIndex = connectionString.IndexOf(';', startIndex);
        if (endIndex == -1) endIndex = connectionString.Length;
        return connectionString.Substring(startIndex, endIndex - startIndex);
    }
    
    /// <summary>
    /// Creates the specified database if it does not exist using a temporary connection.
    /// </summary>
    /// <param name="databaseName">The name of the database to create.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="Exception">Thrown when the database creation fails.</exception>
    private async Task CreateDatabaseIfNotExistsAsync(string databaseName, CancellationToken cancellationToken)
    {
        try
        {
            // Create a temporary connection without specifying the database
            string originalConnectionString = _connection.ConnectionString;
            string tempConnectionString = BuildConnectionStringWithoutDatabase(originalConnectionString);

            await using ClickHouseConnection tempConnection = new ClickHouseConnection(tempConnectionString);
            await tempConnection.OpenAsync(cancellationToken);

            await using ClickHouseCommand cmd = tempConnection.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE IF NOT EXISTS {databaseName}";
            await cmd.ExecuteNonQueryAsync(cancellationToken);
            _logger.LogInformation("Database {DatabaseName} created or already exists.", databaseName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create database {DatabaseName}.", databaseName);
            throw;
        }
    }

    /// <summary>
    /// Builds a connection string without the Database parameter.
    /// </summary>
    /// <param name="originalConnectionString">The original connection string.</param>
    /// <returns>A new connection string without the Database parameter.</returns>
    private static string BuildConnectionStringWithoutDatabase(string originalConnectionString)
    {
        Dictionary<string, string> parameters = originalConnectionString.Split(';')
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Split('='))
            .Where(p => p.Length == 2)
            .ToDictionary(p => p[0].Trim(), p => p[1].Trim());

        string tempConnectionString = $"Host={parameters["Host"]};Port={parameters["Port"]};Database=default;Username={parameters["Username"]}";
        if (parameters.TryGetValue("Password", out string? value))
        {
            tempConnectionString += $";Password={value}";
        }

        return tempConnectionString;
    }
}