using System.Data.Common;
using ClickHouse.Client.ADO;
using ClickHouse.Client.Utility;
using StatsHubLoader.Infrastructure.DataBase;
using StatsHubLoader.Infrastructure.DataBase.Attributes;
using StatsHubLoader.Infrastructure.DataBase.Enums;
using StatsHubLoader.Tests.Infrastructure;
using Testcontainers.ClickHouse;
using Xunit;

namespace StatsHubLoader.Tests.IntegrationTests.ClickHouse
{
    public class ClickHouseRepositoryIntegrationTests : IClassFixture<ClickHouseFixture>, IDisposable
    {
        private readonly ClickHouseConnection _connection;
        private readonly ClickHouseRepository<TestEntity> _repository;

        public ClickHouseRepositoryIntegrationTests(ClickHouseFixture  clickHouseFixture)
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

            _repository = new ClickHouseRepository<TestEntity>(_connection);
            CreateTestTable();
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


        public void Dispose()
        {
            // Удаляем тестовую таблицу после выполнения тестов
            DropTestTable();
            _connection.Close();
            _connection.Dispose();
            GC.SuppressFinalize(this);
        }

        // Тестовая модель
        private class TestEntity
        {
            [UpdateKey(ComparisonOperator.Equal)]
            [DeleteKey(ComparisonOperator.Equal)]
            public int Id { get; init; }
            public string? Name { get; init; }
            public DateTime CreatedAt { get; init; }
        }

        private void CreateTestTable()
        {
            using ClickHouseCommand? cmd = _connection.CreateCommand();

            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS TestEntity (
                  Id Int32,
                  Name Nullable(String),
                  CreatedAt DateTime
                ) ENGINE = MergeTree()
                ORDER BY Id
                """;
            cmd.ExecuteNonQuery();
        }



        private void DropTestTable()
        {
            using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = "DROP TABLE IF EXISTS TestEntity";
            cmd.ExecuteNonQuery();
        }

        private int GetTableRowCount()
        {
            using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM TestEntity";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private async Task<TestEntity?> GetEntityById(int id)
        {
            await using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT Id, Name, CreatedAt FROM TestEntity WHERE Id = {id:Int32}";
            cmd.AddParameter("id", id);
            await using DbDataReader reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new TestEntity
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    CreatedAt = reader.GetDateTime(2)
                };
            }
            return null;
        }
        [Fact]
        public async Task AddRangeAsync_ShouldInsertMultipleEntitiesIntoClickHouse()
        {
            // Arrange
            int initialCount = GetTableRowCount();
            List<TestEntity> entities =
            [
                new() { Id = 2, Name = "Test1", CreatedAt = DateTime.UtcNow },
                new() { Id = 3, Name = "Test2", CreatedAt = DateTime.UtcNow },
                new() { Id = 4, Name = "Test3", CreatedAt = DateTime.UtcNow }
            ];

            // Act
            await _repository.AddRangeAsync(entities, CancellationToken.None);

            // Assert
            int newCount = GetTableRowCount();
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

            // Assert
            int newCount = GetTableRowCount();
            Assert.Equal(initialCount, newCount);
        }


        [Fact]
        public async Task UpdateAsync_ShouldUpdateExistingEntity()
        {
            // Arrange
            TestEntity entity = new()
            {
                Id = 10,
                Name = "Original Name",
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            };

            // Вставляем тестовую запись
            await _repository.AddRangeAsync([entity], CancellationToken.None);

            TestEntity updatedEntity = new()
            {
                Id = 10, // Тот же ID для обновления
                Name = "Updated Name",
                CreatedAt = DateTime.UtcNow
            };

            // Act
            await _repository.UpdateAsync(updatedEntity, CancellationToken.None);
            await Task.Delay(200);
            // Assert
            TestEntity? result = await GetEntityById(10);
            Assert.NotNull(result);
            Assert.Equal("Updated Name", result.Name);
        }

        [Fact]
        public async Task UpdateAsync_WithNonExistentId_ShouldNotThrow()
        {
            // Arrange
            TestEntity nonExistentEntity = new()
            {
                Id = 999, // Несуществующий ID
                Name = "Test",
                CreatedAt = DateTime.UtcNow
            };

            // Act & Assert
            Exception? exception = await Record.ExceptionAsync(() =>
                _repository.UpdateAsync(nonExistentEntity, CancellationToken.None));

            Assert.Null(exception);
        }

        [Fact]
        public async Task UpdateAsync_ShouldUpdateOnlySpecifiedFields()
        {
            // Arrange
            TestEntity originalEntity = new()
            {
                Id = 20,
                Name = "Original",
                CreatedAt = DateTime.UtcNow.AddDays(-2)
            };
            await _repository.AddRangeAsync([originalEntity], CancellationToken.None);

            TestEntity updatedEntity = new()
            {
                Id = 20,
                Name = "Updated", // Только это поле обновляем
                CreatedAt = originalEntity.CreatedAt // Оставляем без изменений
            };

            // Act
            await _repository.UpdateAsync(updatedEntity, CancellationToken.None);
            await Task.Delay(200);

            // Assert
            TestEntity? result = await GetEntityById(20);
            Assert.NotNull(result);
            Assert.Equal("Updated", result.Name);
        }

        [Fact]
        public async Task UpdateAsync_WithNullValue_ShouldSetFieldToNullOrEmpty()
        {
            // Arrange
            TestEntity entity = new()
            {
                Id = 30,
                Name = "Not Null",
                CreatedAt = DateTime.UtcNow
            };
            await _repository.AddRangeAsync([entity], CancellationToken.None);

            TestEntity updatedEntity = new()
            {
                Id = 30,
                Name = null,
                CreatedAt = entity.CreatedAt
            };

            // Act
            await _repository.UpdateAsync(updatedEntity, CancellationToken.None);
            await Task.Delay(500); // Увеличиваем задержку

            // Assert
            TestEntity? result = await GetEntityById(30);
            Assert.NotNull(result);

            // Принимаем как NULL, так и пустую строку как допустимые варианты
            Assert.True(string.IsNullOrEmpty(result.Name),
                $"Expected NULL or empty string, but got '{result.Name}'");
        }

        [Fact]
        public async Task UpdateAsync_WithCancellationToken_ShouldCancelOperation()
        {
            // Arrange
            TestEntity entity = new()
            {
                Id = 40,
                Name = "Test",
                CreatedAt = DateTime.UtcNow
            };
            await _repository.AddRangeAsync([entity], CancellationToken.None);

            using CancellationTokenSource cts = new();
            await cts.CancelAsync(); // Немедленная отмена

            // Act & Assert
            await Assert.ThrowsAsync<TaskCanceledException>(() =>
                _repository.UpdateAsync(entity, cts.Token));
        }




        [Fact]
        public async Task DeleteAsync_ShouldRemoveEntityFromDatabase()
        {
            // Arrange
            TestEntity entity = new()
            {
                Id = 50,
                Name = "To be deleted",
                CreatedAt = DateTime.UtcNow
            };

            // Вставляем тестовую запись
            await _repository.AddRangeAsync([entity], CancellationToken.None);
            int initialCount = GetTableRowCount();

            // Act
            await _repository.DeleteAsync(entity, CancellationToken.None);
            await Task.Delay(200); // Даем время на выполнение

            // Assert
            int newCount = GetTableRowCount();
            Assert.Equal(initialCount - 1, newCount);

            TestEntity? result = await GetEntityById(50);
            Assert.Null(result);
        }

        [Fact]
        public async Task DeleteAsync_WithDeleteKeyAttribute_ShouldUseCorrectKey()
        {
            // Arrange
            TestEntity entity1 = new() { Id = 51, Name = "Test1" };
            TestEntity entity2 = new() { Id = 52, Name = "Test2" };
            await _repository.AddRangeAsync([entity1, entity2], CancellationToken.None);

            // Act - удаляем только entity1
            await _repository.DeleteAsync(entity1, CancellationToken.None);
            await Task.Delay(200);

            // Assert
            TestEntity? remainingEntity = await GetEntityById(52);
            Assert.NotNull(remainingEntity);
            Assert.Equal(52, remainingEntity.Id);
        }

        [Fact]
        public async Task DeleteAsync_WithNonExistentEntity_ShouldNotThrow()
        {
            // Arrange
            TestEntity nonExistentEntity = new() { Id = 999 };

            // Act & Assert
            Exception? exception = await Record.ExceptionAsync(() =>
                _repository.DeleteAsync(nonExistentEntity, CancellationToken.None));

            Assert.Null(exception);
        }

        [Fact]
        public async Task DeleteAsync_WithNullEntity_ShouldThrowArgumentNullException()
        {
            // Act & Assert
            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                _repository.DeleteAsync(null!, CancellationToken.None));
        }

        [Fact]
        public async Task DeleteAsync_WithCancellationToken_ShouldCancelOperation()
        {
            // Arrange
            TestEntity entity = new() { Id = 53 };
            using CancellationTokenSource cts = new();
            await cts.CancelAsync(); // Немедленная отмена

            // Act & Assert
            await Assert.ThrowsAsync<TaskCanceledException>(() =>
                _repository.DeleteAsync(entity, cts.Token));
        }

        [Fact]
        public async Task DeleteAsync_ShouldUseCorrectTableName()
        {
            // Arrange
            TestEntity entity = new() { Id = 54 };
            await _repository.AddRangeAsync([entity], CancellationToken.None);

            // Act
            await _repository.DeleteAsync(entity, CancellationToken.None);
            await Task.Delay(200);

            // Assert
            TestEntity? result = await GetEntityById(54);
            Assert.Null(result);
        }

    }
}