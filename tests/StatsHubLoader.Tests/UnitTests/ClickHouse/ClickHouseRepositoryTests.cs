using ClickHouse.Client.ADO;
using StatsHubLoader.Infrastructure.DataBase;
using System.Data;
using Xunit;

namespace StatsHubLoader.Tests.Infrastructure
{
    public class ClickHouseRepositoryIntegrationTests : IDisposable
    {
        private readonly ClickHouseConnection _connection;
        private readonly ClickHouseRepository<TestEntity> _repository;
        private const string ConnectionString = "Host=localhost;Port=18123;Database=default;User=default;Password=changeme";

        public ClickHouseRepositoryIntegrationTests()
        {
            _connection = new ClickHouseConnection(ConnectionString);
            _connection.Open();
            _repository = new ClickHouseRepository<TestEntity>(_connection);

            // Создаем тестовую таблицу
            CreateTestTable();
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
        public class TestEntity
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public DateTime CreatedAt { get; set; }
        }

        private void CreateTestTable()
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS TestEntity (
                    Id Int32,
                    Name String,
                    CreatedAt DateTime
                ) ENGINE = MergeTree()
                ORDER BY Id";
            cmd.ExecuteNonQuery();
        }

        private void DropTestTable()
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "DROP TABLE IF EXISTS TestEntity";
            cmd.ExecuteNonQuery();
        }

        private int GetTableRowCount()
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM TestEntity";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }


        [Fact]
        public async Task AddRangeAsync_ShouldInsertMultipleEntitiesIntoClickHouse()
        {
            // Arrange
            var initialCount = GetTableRowCount();
            var entities = new List<TestEntity>
            {
                new TestEntity { Id = 2, Name = "Test1", CreatedAt = DateTime.UtcNow },
                new TestEntity { Id = 3, Name = "Test2", CreatedAt = DateTime.UtcNow },
                new TestEntity { Id = 4, Name = "Test3", CreatedAt = DateTime.UtcNow }
            };

            // Act
            await _repository.AddRangeAsync(entities, CancellationToken.None);

            // Assert
            var newCount = GetTableRowCount();
            Assert.Equal(initialCount + entities.Count, newCount);
        }

        [Fact]
        public async Task AddRangeAsync_ShouldNotFailWithEmptyCollection()
        {
            // Arrange
            var initialCount = GetTableRowCount();
            var emptyEntities = Enumerable.Empty<TestEntity>();

            // Act
            await _repository.AddRangeAsync(emptyEntities, CancellationToken.None);

            // Assert
            var newCount = GetTableRowCount();
            Assert.Equal(initialCount, newCount);
        }

    }
}