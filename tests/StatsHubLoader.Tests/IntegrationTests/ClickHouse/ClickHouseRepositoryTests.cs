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

        private async Task<List<TestEntity>> GetEntitiesByNmId(int nmId)
        {
            string tableName = DbModelHelper.GetTableName<TestEntity>();
            await using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT SellerId, NmId, Price, LastChangeDate, Date FROM {tableName} WHERE NmId = {{nmId:Int32}}";
            cmd.AddParameter("nmId", nmId);
            await using DbDataReader reader = await cmd.ExecuteReaderAsync();
            List<TestEntity> entities = [];
            while (await reader.ReadAsync())
            {
                entities.Add(new TestEntity
                {
                    SellerId = reader.GetGuid(0),
                    NmId = reader.GetInt32(1),
                    Price = reader.GetDecimal(2),
                    LastChangeDate = reader.GetDateTime(3),
                    Date = reader.GetDateTime(4)
                });
            }
            return entities;
        }

        [Fact]
        public async Task AddRangeAsync_ShouldInsertMultipleEntitiesIntoClickHouse()
        {
            // Arrange
            int initialCount = GetTableRowCount();
            DateTime now = DateTime.UtcNow;
            List<TestEntity> entities = [
                new() { SellerId = Guid.NewGuid(), NmId = 2, Price = 100.50m, LastChangeDate = now, Date = now },
                new() { SellerId = Guid.NewGuid(), NmId = 3, Price = 200.75m, LastChangeDate = now, Date = now },
                new() { SellerId = Guid.NewGuid(), NmId = 4, Price = 300.25m, LastChangeDate = now, Date = now }
            ];

            // Act
            await _repository.AddRangeAsync(entities, CancellationToken.None);
            int newCount = GetTableRowCount();

            // Assert
            Assert.Equal(initialCount + entities.Count, newCount);
        }

        [Fact]
        public async Task AddRangeAsync_ShouldNotFailWithEmptyCollection()
        {
            // Arrange
            int initialCount = GetTableRowCount();
            ICollection<TestEntity> emptyEntities = [];

            // Act
            await _repository.AddRangeAsync(emptyEntities, CancellationToken.None);
            int newCount = GetTableRowCount();

            // Assert
            Assert.Equal(initialCount, newCount);
        }

        [Fact]
        public async Task UpdateAsync_ShouldUpdateExistingEntity()
        {
            // Arrange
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

            // Act
            await _repository.UpdateAsync(updatedEntity, cancellationToken: CancellationToken.None);
            await Task.Delay(200);
            List<TestEntity> results = await GetEntitiesByNmId(10);

            // Assert
            Assert.Single(results);
            Assert.Equal(150.00m, results[0].Price);
        }

        [Fact]
        public async Task UpdateAsync_WithNonExistentId_ShouldNotThrow()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            TestEntity nonExistentEntity = new()
            {
                SellerId = Guid.NewGuid(),
                NmId = 999,
                Price = 999.99m,
                LastChangeDate = now,
                Date = now
            };

            // Act
            Exception? exception = await Record.ExceptionAsync(() =>
                _repository.UpdateAsync(nonExistentEntity, cancellationToken: CancellationToken.None));

            // Assert
            Assert.Null(exception);
        }

        [Fact]
        public async Task UpdateAsync_WithCustomWhereClause_ShouldUpdateMatchingRows()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            TestEntity entity1 = new() { SellerId = Guid.NewGuid(), NmId = 11, Price = 100.00m, LastChangeDate = now, Date = now };
            TestEntity entity2 = new() { SellerId = Guid.NewGuid(), NmId = 12, Price = 200.00m, LastChangeDate = now, Date = now };
            await _repository.AddRangeAsync([entity1, entity2], CancellationToken.None);

            TestEntity updatePattern = new() { NmId = 12, Price = 300.00m, LastChangeDate = now,  Date = now };
            const string whereClause = "Price < 150";

            // Act
            await _repository.UpdateAsync(updatePattern, whereClause, CancellationToken.None);
            await Task.Delay(200);
            List<TestEntity> results1 = await GetEntitiesByNmId(11);
            List<TestEntity> results2 = await GetEntitiesByNmId(12);

            // Assert
            Assert.Single(results1);
            Assert.Equal(300.00m, results1[0].Price); // Обновлено, так как Price < 150
            Assert.Single(results2);
            Assert.Equal(200.00m, results2[0].Price); // Не обновлено, так как Price >= 150
        }

        [Fact]
        public async Task DeleteAsync_ShouldRemoveEntityFromDatabase()
        {
            // Arrange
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

            // Act
            await _repository.DeleteAsync(entity, cancellationToken: CancellationToken.None);
            await Task.Delay(200);
            int newCount = GetTableRowCount();
            List<TestEntity> results = await GetEntitiesByNmId(50);

            // Assert
            Assert.Equal(initialCount - 1, newCount);
            Assert.Empty(results);
        }

        [Fact]
        public async Task DeleteAsync_WithNonExistentEntity_ShouldNotThrow()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            TestEntity nonExistentEntity = new()
            {
                SellerId = Guid.NewGuid(),
                NmId = 999,
                Price = 999.99m,
                LastChangeDate = now,
                Date = now
            };

            // Act
            Exception? exception = await Record.ExceptionAsync(() =>
                _repository.DeleteAsync(nonExistentEntity, cancellationToken: CancellationToken.None));

            // Assert
            Assert.Null(exception);
        }

        [Fact]
        public async Task DeleteAsync_WithCustomWhereClause_ShouldRemoveMatchingRows()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            TestEntity entity1 = new() { SellerId = Guid.NewGuid(), NmId = 51, Price = 100.00m, LastChangeDate = now, Date = now };
            TestEntity entity2 = new() { SellerId = Guid.NewGuid(), NmId = 52, Price = 600.00m, LastChangeDate = now, Date = now };
            await _repository.AddRangeAsync([entity1, entity2], CancellationToken.None);
            int initialCount = GetTableRowCount();
            TestEntity deletePattern = new() { NmId = 51 };
            string whereClause = "Price < 500.00";

            // Act
            await _repository.DeleteAsync(deletePattern, whereClause, CancellationToken.None);
            await Task.Delay(200);
            int newCount = GetTableRowCount();
            List<TestEntity> results1 = await GetEntitiesByNmId(51);
            List<TestEntity> results2 = await GetEntitiesByNmId(52);

            // Assert
            Assert.Equal(initialCount - 1, newCount); // Удалён только entity1
            Assert.Empty(results1); // Удалён, так как Price < 500
            Assert.Single(results2); // Не удалён, так как Price >= 500
        }

        [Fact]
        public async Task DeleteAsync_WithNullEntity_ShouldThrowArgumentNullException()
        {
            // Arrange
            // (No specific arrangement needed)

            // Act & Assert
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _repository.DeleteAsync(null!, cancellationToken: CancellationToken.None));
        }
        
        [Fact]
        public async Task AddRangeAsync_WithDuplicateKeys_ShouldAddDuplicates()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            Guid sellerId = Guid.NewGuid();

            TestEntity entity1 = new()
            {
                SellerId = sellerId,
                NmId = 77,
                Price = 100,
                LastChangeDate = now.AddHours(-1),
                Date = now.Date
            };

            TestEntity entity2 = new()
            {
                SellerId = sellerId,
                NmId = 77,
                Price = 200,
                LastChangeDate = now,
                Date = now.Date
            };

            await _repository.AddRangeAsync([entity1], CancellationToken.None);

            // Act
            await _repository.AddRangeAsync([entity2], CancellationToken.None);
            await Task.Delay(200);
            List<TestEntity> results = await GetEntitiesByNmId(77);
            int count = GetTableRowCount();

            // Assert
            Assert.Equal(2, count);
            Assert.Equal(2, results.Count);
            Assert.Contains(results, e => e.Price == 100);
            Assert.Contains(results, e => e.Price == 200);
        }
        
        [Fact]
        public async Task UpdateAsync_ShouldPreserveUnchangedFields()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            Guid sellerId = Guid.NewGuid();

            TestEntity original = new()
            {
                SellerId = sellerId,
                NmId = 88,
                Price = 300,
                LastChangeDate = now.AddDays(-2),
                Date = now.Date
            };

            await _repository.AddRangeAsync([original], CancellationToken.None);

            TestEntity update = new()
            {
                SellerId = sellerId,
                NmId = 88,
                Price = 999,
                LastChangeDate = now,
                Date = now.Date
            };

            // Act
            await _repository.UpdateAsync(update, cancellationToken: CancellationToken.None);
            await Task.Delay(200);
            List<TestEntity> results = await GetEntitiesByNmId(88);

            // Assert
            Assert.Single(results);
            Assert.Equal(999, results[0].Price);
            Assert.Equal(sellerId, results[0].SellerId);
        }

        [Fact]
        public async Task DeleteRangeAsync_ShouldRemoveMultipleEntities()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            List<TestEntity> entities = [
                new() { SellerId = Guid.NewGuid(), NmId = 301, Price = 1, LastChangeDate = now, Date = now },
                new() { SellerId = Guid.NewGuid(), NmId = 302, Price = 2, LastChangeDate = now, Date = now }
            ];

            await _repository.AddRangeAsync(entities, CancellationToken.None);
            int countBefore = GetTableRowCount();

            // Act
            await _repository.DeleteAsync(null, "NmId > 300", cancellationToken: CancellationToken.None);
            await Task.Delay(200);
            int countAfter = GetTableRowCount();

            // Assert
            Assert.Equal(countBefore - entities.Count, countAfter);
        }

        [Fact]
        public async Task GetEntitiesAsync_WithPatternAndWhereClause_ShouldFilterCorrectly()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            TestEntity entity1 = new() { SellerId = Guid.NewGuid(), NmId = 15, Price = 100.00m, LastChangeDate = now, Date = now };
            TestEntity entity2 = new() { SellerId = Guid.NewGuid(), NmId = 16, Price = 200.00m, LastChangeDate = now, Date = now };
            await _repository.AddRangeAsync([entity1, entity2], CancellationToken.None);

            TestEntity pattern = new() { NmId = 15 };
            string whereClause = "Price < 150.00";

            // Act
            List<TestEntity> results = await _repository.GetEntitiesAsync(pattern, whereClause, pageNumber: 1, pageSize: 10);
            await Task.Delay(200);

            // Assert
            Assert.Single(results);
            Assert.Equal(15, results[0].NmId);
            Assert.Equal(100.00m, results[0].Price);
        }

        [Fact]
        public async Task GetEntitiesAsync_WithEmptyWhereClause_ShouldReturnAllMatchingPattern()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            TestEntity entity1 = new() { SellerId = Guid.NewGuid(), NmId = 17, Price = 100.00m, LastChangeDate = now, Date = now };
            TestEntity entity2 = new() { SellerId = Guid.NewGuid(), NmId = 18, Price = 200.00m, LastChangeDate = now, Date = now };
            await _repository.AddRangeAsync([entity1, entity2], CancellationToken.None);

            TestEntity pattern = new() { NmId = 20, Date = now };

            // Act
            List<TestEntity> results = await _repository.GetEntitiesAsync(pattern, pageNumber: 1, pageSize: 10);
            await Task.Delay(200);

            // Assert
            Assert.Equal(2, results.Count);
            Assert.All(results, e => Assert.InRange( e.NmId, 17, 18));
        }

        [Fact]
        public async Task GetEntitiesAsync_WithPaginationAndFilter_ShouldReturnPagedResults()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            List<TestEntity> entities = Enumerable.Range(1, 15)
                .Select(i => new TestEntity { SellerId = Guid.NewGuid(), NmId = i, Price = i * 10.00m, LastChangeDate = now, Date = now })
                .ToList();
            await _repository.AddRangeAsync(entities, CancellationToken.None);

            TestEntity pattern = new() { NmId = 6 }; // Фильтр по максимальному NmId (смотри SelectKey для TestEntity)

            // Act
            List<TestEntity> page1 = await _repository.GetEntitiesAsync(pattern, pageNumber: 1, pageSize: 5);
            List<TestEntity> page2 = await _repository.GetEntitiesAsync(pattern, pageNumber: 2, pageSize: 5);
            await Task.Delay(200);

            // Assert
            Assert.Equal(5, page1.Count); // Первая страница
            Assert.Single(page2); // Вторая страница (только 1 запись соответствует фильтру)
            Assert.Equal(1, page1[0].NmId);
            Assert.Equal(6, page2[0].NmId);
        }
        
        
    }
}