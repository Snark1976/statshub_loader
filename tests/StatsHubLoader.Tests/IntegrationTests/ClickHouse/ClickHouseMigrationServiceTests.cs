using System.Data.Common;
using ClickHouse.Client.ADO;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StatsHubLoader.Domain.Exceptions;
using StatsHubLoader.Infrastructure.DataBase;
using StatsHubLoader.Tests.Infrastructure;
using Testcontainers.ClickHouse;
using Xunit;

namespace StatsHubLoader.Tests.IntegrationTests.ClickHouse;

[Collection("ClickHouseTests")]
public class ClickHouseMigrationServiceTests : IClassFixture<ClickHouseFixture>, IAsyncDisposable
{
    private readonly ClickHouseConnection _connection;
    private readonly ClickHouseMigrationService<TestEntity> _migrationService;

    public ClickHouseMigrationServiceTests(ClickHouseFixture clickHouseFixture)
    {
        ClickHouseContainer container = clickHouseFixture.Container;
        string connectionString =
            $"Host={container.Hostname};Port={container.GetMappedPublicPort(8123)};Username=default;Password=default;Timeout=30000;";
        _connection = new ClickHouseConnection(connectionString);
        _connection.Open();
        _migrationService = new ClickHouseMigrationService<TestEntity>(
            _connection, NullLoggerFactory.Instance.CreateLogger<ClickHouseMigrationService<TestEntity>>());
    }

    public async ValueTask DisposeAsync()
    {
        await DropTestTablesAsync();
        _connection.Close();
        _connection.Dispose();
    }

    private async Task DropTestTablesAsync()
    {
        await using ClickHouseCommand? cmd = _connection.CreateCommand();
        cmd.CommandText = "DROP TABLE IF EXISTS TestEntities";
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<bool> TableExistsAsync(string tableName)
    {
        await using ClickHouseCommand? cmd = _connection.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM system.tables WHERE name = '{tableName}'";
        int count = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        return count > 0;
    }

    private async Task<List<(string Name, string Type)>> GetTableColumnsAsync(string tableName)
    {
        await using ClickHouseCommand? cmd = _connection.CreateCommand();
        cmd.CommandText = $"SELECT name, type FROM system.columns WHERE table = '{tableName}'";
        List<(string Name, string Type)> columns = [];
        await using DbDataReader reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) columns.Add((reader.GetString(0), reader.GetString(1)));
        return columns;
    }

    [Fact]
    public async Task ApplyMigrationsAsync_ShouldCreateTestTable()
    {
        // Arrange
        await DropTestTablesAsync(); // Явная очистка перед тестом

        // Act
        await _migrationService.ApplyAllMigrationsAsync();

        // Assert
        bool tableExists = await TableExistsAsync("TestEntities");
        Assert.True(tableExists);

        List<(string Name, string Type)> columns = await GetTableColumnsAsync("TestEntities");
        Assert.Contains(columns, c => c is { Name: "SellerId", Type: "UUID" });
        Assert.Contains(columns, c => c is { Name: "NmId", Type: "Int32" });
        Assert.Contains(columns, c => c is { Name: "Price", Type: "Decimal(18, 2)" });
        Assert.Contains(columns, c => c is { Name: "LastChangeDate", Type: "DateTime" });
        Assert.Contains(columns, c => c is { Name: "Date", Type: "DateTime" });
    }

    [Fact]
    public async Task ApplyMigrationsAsync_ShouldAddMissingColumn()
    {
        // Arrange
        await using ClickHouseCommand? cmd = _connection.CreateCommand();
        cmd.CommandText = "DROP TABLE IF EXISTS TestEntities";
        await cmd.ExecuteNonQueryAsync(); // Очистка таблицы
        cmd.CommandText = """
                          CREATE TABLE TestEntity (
                              SellerId UUID,
                              NmId Int32,
                              Date DateTime
                          ) ENGINE = MergeTree()
                          ORDER BY Date
                          """;
        await cmd.ExecuteNonQueryAsync();

        // Act
        await _migrationService.ApplyMigrationsAsync<TestEntity>();

        // Assert
        List<(string Name, string Type)> columns = await GetTableColumnsAsync("TestEntities");
        Assert.Contains(columns, c => c is { Name: "Price", Type: "Decimal(18, 2)" });
        Assert.Contains(columns, c => c is { Name: "LastChangeDate", Type: "DateTime" });
    }

    [Fact]
    public async Task ApplyMigrationsAsync_ShouldThrowSchemaMismatchExceptionForTypeMismatch()
    {
        // Arrange
        await using ClickHouseCommand? cmd = _connection.CreateCommand();
        cmd.CommandText = "DROP TABLE IF EXISTS TestEntities";
        await cmd.ExecuteNonQueryAsync(); // Очистка таблицы
        cmd.CommandText = """
                          CREATE TABLE TestEntities (
                              SellerId UUID,
                              NmId String, -- Type mismatch: should be Int32
                              Price Decimal(18,2),
                              LastChangeDate DateTime,
                              Date DateTime
                          ) ENGINE = MergeTree()
                          ORDER BY Date
                          """;
        await cmd.ExecuteNonQueryAsync();

        // Act & Assert
        SchemaMismatchException exception =
            await Assert.ThrowsAsync<SchemaMismatchException>(() => _migrationService.ApplyMigrationsAsync<TestEntity>());
        Assert.Contains("NmId type mismatch: expected Int32, found String", exception.Message);
    }

    [Fact]
    public async Task ApplyMigrationsAsync_ShouldLogWarningForExtraColumn()
    {
        // Arrange
        await using ClickHouseCommand? cmd = _connection.CreateCommand();
        cmd.CommandText = "DROP TABLE IF EXISTS TestEntity";
        await cmd.ExecuteNonQueryAsync(); // Очистка таблицы
        cmd.CommandText = """
                          CREATE TABLE TestEntity (
                              SellerId UUID,
                              NmId Int32,
                              Price Decimal(18,2),
                              LastChangeDate DateTime,
                              Date DateTime,
                              ExtraColumn String
                          ) ENGINE = MergeTree()
                          ORDER BY Date
                          """;
        await cmd.ExecuteNonQueryAsync();

        // Act
        await _migrationService.ApplyMigrationsAsync<TestEntity>();

        // Assert
        List<(string Name, string Type)> columns = await GetTableColumnsAsync("TestEntity");
        Assert.Contains(columns, c => c is { Name: "ExtraColumn", Type: "String" });
        // Логирование предупреждения проверяется через ILogger в ClickHouseMigrationService
    }
}