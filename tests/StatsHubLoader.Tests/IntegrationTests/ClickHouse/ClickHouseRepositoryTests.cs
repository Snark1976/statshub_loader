using System.Data.Common;
using ClickHouse.Client.ADO;
using ClickHouse.Client.Utility;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StatsHubLoader.Infrastructure.DataBase;
using StatsHubLoader.Tests.Infrastructure;
using Testcontainers.ClickHouse;
using Xunit;

namespace StatsHubLoader.Tests.IntegrationTests.ClickHouse
{
    public class ClickHouseRepositoryTests : IClassFixture<ClickHouseFixture>, IDisposable
    {
        private readonly ClickHouseConnection _connection;
        private readonly ClickHouseRepository<TestEntity> _repository;
        private readonly ClickHouseMigrationService<TestEntity> _migrationService;

        public ClickHouseRepositoryTests(ClickHouseFixture clickHouseFixture)
        {
            ClickHouseContainer clickHouseContainer = clickHouseFixture.Container;

            WaitUntilClickHouseIsReady(clickHouseContainer).GetAwaiter().GetResult();

            string connectionString = 
                $"Host={clickHouseContainer.Hostname};Port={clickHouseContainer.GetMappedPublicPort(8123)};Username=default;Password=default;";

            _connection = new ClickHouseConnection(connectionString);

            for (int i = 0; i < 5; i++)
            {
                try
                {
                    _connection.Open();
                    break;
                }
                catch (HttpRequestException) when (i < 4)
                {
                    Thread.Sleep(1000);
                }
            }

            _migrationService = new ClickHouseMigrationService<TestEntity>(
                _connection, NullLoggerFactory.Instance.CreateLogger<ClickHouseMigrationService<TestEntity>>());
            _repository = new ClickHouseRepository<TestEntity>(_connection, new QueryBuilderFactory());
            ApplyMigrations().GetAwaiter().GetResult();
        }

        private static async Task WaitUntilClickHouseIsReady(ClickHouseContainer container, int retries = 10, int delayMs = 1000)
        {
            HttpClient httpClient = new();
            ushort port = container.GetMappedPublicPort(8123);
            string url = $"http://{container.Hostname}:{port}/ping";

            for (int i = 0; i < retries; i++)
            {
                try
                {
                    HttpResponseMessage response = await httpClient.GetAsync(url);
                    if (response.IsSuccessStatusCode)
                        return;
                }
                catch
                {
                    // ignore
                }

                await Task.Delay(delayMs);
            }

            throw new Exception("ClickHouse did not become ready in time.");
        }

        private async Task ApplyMigrations()
        {
            await _migrationService.ApplyAllMigrationsAsync();
        }

        public void Dispose()
        {
            DropTestTable().GetAwaiter().GetResult();
            _connection.Close();
            _connection.Dispose();
            GC.SuppressFinalize(this);
        }

        private async Task DropTestTable()
        {
            await using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = $"DROP TABLE IF EXISTS {DbModelHelper.GetTableName<TestEntity>()}";
            await cmd.ExecuteNonQueryAsync();
        }

        private int GetTableRowCount()
        {
            string tableName = DbModelHelper.GetTableName<TestEntity>();
            using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {tableName}";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private async Task<TestEntity?> GetEntityByNmId(int nmId)
        {
            string tableName = DbModelHelper.GetTableName<TestEntity>();
            await using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT SellerId, NmId, Price, LastChangeDate, Date FROM {tableName} WHERE NmId = {{nmId:Int32}}";
            cmd.AddParameter("nmId", nmId);
            cmd.AddParameter("date", DateTime.UtcNow.Date); // Используем дату без времени для соответствия OrderBy
            await using DbDataReader reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new TestEntity
                {
                    SellerId = reader.GetGuid(0),
                    NmId = reader.GetInt32(1),
                    Price = reader.GetDecimal(2),
                    LastChangeDate = reader.GetDateTime(3),
                    Date = reader.GetDateTime(4)
                };
            }
            return null;
        }

        [Fact]
        public async Task AddRangeAsync_ShouldInsertMultipleEntitiesIntoClickHouse()
        {
            int initialCount = GetTableRowCount();
            DateTime now = DateTime.UtcNow;
            List<TestEntity> entities =
            [
                new() { SellerId = Guid.NewGuid(), NmId = 2, Price = 100.50m, LastChangeDate = now, Date = now },
                new() { SellerId = Guid.NewGuid(), NmId = 3, Price = 200.75m, LastChangeDate = now, Date = now },
                new() { SellerId = Guid.NewGuid(), NmId = 4, Price = 300.25m, LastChangeDate = now, Date = now }
            ];

            await _repository.AddRangeAsync(entities, CancellationToken.None);

            int newCount = GetTableRowCount();
            Assert.Equal(initialCount + entities.Count, newCount);
        }

        [Fact]
        public async Task AddRangeAsync_ShouldNotFailWithEmptyCollection()
        {
            int initialCount = GetTableRowCount();
            ICollection<TestEntity> emptyEntities = [];

            await _repository.AddRangeAsync(emptyEntities, CancellationToken.None);

            int newCount = GetTableRowCount();
            Assert.Equal(initialCount, newCount);
        }

        [Fact]
        public async Task UpdateAsync_ShouldUpdateExistingEntity()
        {
            DateTime now = DateTime.UtcNow;
            TestEntity entity = new()
            {
                SellerId = Guid.NewGuid(),
                NmId = 10,
                Price = 100.00m,
                LastChangeDate = now.AddDays(-1),
                Date = now.AddDays(-1)
            };

            await _repository.AddRangeAsync([entity], CancellationToken.None);

            TestEntity updatedEntity = new()
            {
                SellerId = entity.SellerId,
                NmId = 10,
                Price = 150.00m,
                LastChangeDate = now,
                Date = entity.Date
            };

            await _repository.UpdateAsync(updatedEntity, CancellationToken.None);
            await Task.Delay(200);

            TestEntity? result = await GetEntityByNmId(10);
            Assert.NotNull(result);
            Assert.Equal(150.00m, result.Price);
        }

        [Fact]
        public async Task UpdateAsync_WithNonExistentId_ShouldNotThrow()
        {
            DateTime now = DateTime.UtcNow;
            TestEntity nonExistentEntity = new()
            {
                SellerId = Guid.NewGuid(),
                NmId = 999,
                Price = 999.99m,
                LastChangeDate = now,
                Date = now
            };

            Exception? exception = await Record.ExceptionAsync(() =>
                _repository.UpdateAsync(nonExistentEntity, CancellationToken.None));

            Assert.Null(exception);
        }

        [Fact]
        public async Task DeleteAsync_ShouldRemoveEntityFromDatabase()
        {
            DateTime now = DateTime.UtcNow;
            TestEntity entity = new()
            {
                SellerId = Guid.NewGuid(),
                NmId = 50,
                Price = 500.00m,
                LastChangeDate = now,
                Date = now
            };

            await _repository.AddRangeAsync([entity], CancellationToken.None);
            int initialCount = GetTableRowCount();

            await _repository.DeleteAsync(entity, CancellationToken.None);
            await Task.Delay(200);

            int newCount = GetTableRowCount();
            Assert.Equal(initialCount - 1, newCount);

            TestEntity? result = await GetEntityByNmId(50);
            Assert.Null(result);
        }

        [Fact]
        public async Task DeleteAsync_WithNonExistentEntity_ShouldNotThrow()
        {
            DateTime now = DateTime.UtcNow;
            TestEntity nonExistentEntity = new()
            {
                SellerId = Guid.NewGuid(),
                NmId = 999,
                Price = 999.99m,
                LastChangeDate = now,
                Date = now
            };

            Exception? exception = await Record.ExceptionAsync(() =>
                _repository.DeleteAsync(nonExistentEntity, CancellationToken.None));

            Assert.Null(exception);
        }

        [Fact]
        public async Task DeleteAsync_WithNullEntity_ShouldThrowArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                _repository.DeleteAsync(null!, CancellationToken.None));
        }
    }
}