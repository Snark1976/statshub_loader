using ClickHouse.Client.ADO;
using StatsHubLoader.Infrastructure.DataBase;
using StatsHubLoader.Tests.Infrastructure;
using Testcontainers.ClickHouse;
using Xunit;

namespace StatsHubLoader.Tests.IntegrationTests.ClickHouse
{
    public class ClickHouseRepositoryIntegrationTests : IDisposable
    {
        private readonly ClickHouseConnection _connection;
        private readonly ClickHouseRepository<TestEntity> _repository;

        public ClickHouseRepositoryIntegrationTests()
        {
            (ClickHouseContainer clickHouseContainer, _, _) = TestContainersSetup.StartContainersAsync().GetAwaiter().GetResult();

            WaitUntilClickHouseIsReady(clickHouseContainer).GetAwaiter().GetResult();

            string connectionString = $"Host={clickHouseContainer.Hostname};Port={clickHouseContainer.GetMappedPublicPort(8123)};Username=default;Password=default;";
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
        public class TestEntity
        {
            public int Id { get; set; }
            public required string Name { get; set; }
            public DateTime CreatedAt { get; set; }
        }

        private void CreateTestTable()
        {
            using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS TestEntity (
                  Id Int32,
                  Name String,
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
            IEnumerable<TestEntity> emptyEntities = [];

            // Act
            await _repository.AddRangeAsync(emptyEntities, CancellationToken.None);

            // Assert
            int newCount = GetTableRowCount();
            Assert.Equal(initialCount, newCount);
        }

    }
}