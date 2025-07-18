using ClickHouse.Client.ADO;
using StatsHubLoader.Infrastructure.DataBase;
using System.Data;
using Xunit;
using StatsHubLoader.Tests.Infrastructure;
using Testcontainers.ClickHouse;

namespace StatsHubLoader.Tests.IntegrationTests
{
    public class ClickHouseRepositoryIntegrationTests : IDisposable
    {
        private readonly ClickHouseConnection _connection;
        private readonly ClickHouseRepository<TestEntity> _repository;
        private readonly ClickHouseContainer _clickHouseContainer;

        public ClickHouseRepositoryIntegrationTests()
        {
            (_clickHouseContainer, _, _) = TestContainersSetup.StartContainersAsync().GetAwaiter().GetResult();

            WaitUntilClickHouseIsReady(_clickHouseContainer).GetAwaiter().GetResult();

            string connectionString = $"Host={_clickHouseContainer.Hostname};Port={_clickHouseContainer.GetMappedPublicPort(8123)};Username=default;Password=default;";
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
            var httpClient = new HttpClient();
            var port = container.GetMappedPublicPort(8123);
            var url = $"http://{container.Hostname}:{port}/ping";

            for (int i = 0; i < retries; i++)
            {
                try
                {
                    var response = await httpClient.GetAsync(url);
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