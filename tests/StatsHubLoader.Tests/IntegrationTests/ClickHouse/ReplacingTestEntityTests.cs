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
    public class ReplacingTestEntityTests : IClassFixture<ClickHouseFixture>, IDisposable
    {
        private readonly ClickHouseConnection _connection;
        private readonly ClickHouseRepository<ReplacingTestEntity> _replacingRepository;
        private readonly ClickHouseMigrationService<ReplacingTestEntity> _replacingMigrationService;

        public ReplacingTestEntityTests(ClickHouseFixture clickHouseFixture)
        {
            ClickHouseContainer clickHouseContainer = clickHouseFixture.Container;

            WaitUntilClickHouseIsReady(clickHouseContainer).GetAwaiter().GetResult();

            string connectionString = 
                $"Host={clickHouseContainer.Hostname};Port={clickHouseContainer.GetMappedPublicPort(8123)};Username=default;Password=default;";

            _connection = new ClickHouseConnection(connectionString);

            _replacingMigrationService = new ClickHouseMigrationService<ReplacingTestEntity>(
                _connection, NullLoggerFactory.Instance.CreateLogger<ClickHouseMigrationService<ReplacingTestEntity>>());
            _replacingRepository = new ClickHouseRepository<ReplacingTestEntity>(_connection, new QueryBuilderFactory());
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
            await _replacingMigrationService.ApplyAllMigrationsAsync();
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
            cmd.CommandText = $"DROP TABLE IF EXISTS {DbModelHelper.GetTableName<ReplacingTestEntity>()}";
            await cmd.ExecuteNonQueryAsync();
        }

        private int GetTableRowCount()
        {
            string tableName = DbModelHelper.GetTableName<ReplacingTestEntity>();
            using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {tableName}";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private async Task<List<ReplacingTestEntity>> GetReplacingEntitiesByNmId(int nmId)
        {
            string tableName = DbModelHelper.GetTableName<ReplacingTestEntity>();
            await using ClickHouseCommand? cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT SellerId, NmId, Price, LastChangeDate, Date FROM {tableName} WHERE NmId = {{nmId:Int32}}";
            cmd.AddParameter("nmId", nmId);
            await using DbDataReader reader = await cmd.ExecuteReaderAsync();
            List<ReplacingTestEntity> entities = [];
            while (await reader.ReadAsync())
            {
                entities.Add(new ReplacingTestEntity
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
        public async Task AddRangeAsync_WithDuplicateKeys_ShouldOverwriteExistingInReplacing()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            Guid sellerId = Guid.NewGuid();

            ReplacingTestEntity entity1 = new()
            {
                SellerId = sellerId,
                NmId = 77,
                Price = 100m,
                LastChangeDate = now.AddHours(-1),
                Date = now.Date
            };

            ReplacingTestEntity entity2 = new()
            {
                SellerId = sellerId,
                NmId = 77,
                Price = 200m,
                LastChangeDate = now,
                Date = now.Date
            };

            await _replacingRepository.AddRangeAsync([entity1], CancellationToken.None);

            // Act
            await _replacingRepository.AddRangeAsync([entity2], CancellationToken.None);
            await OptimizeTable(); // Принудительное слияние
            List<ReplacingTestEntity> results = await GetReplacingEntitiesByNmId(77);

            // Assert
            Assert.Single(results); // Ожидаем только одну запись после слияния
            Assert.Equal(200m, results[0].Price); // Проверяем, что осталась запись с более поздним LastChangeDate
            Assert.Equal(1, GetTableRowCount()); // Только одна запись в таблице
        }

        [Fact]
        public async Task AddRangeAsync_WithValueReplacementInReplacing_ShouldUpdateWithNewerVersion()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            Guid sellerId = Guid.NewGuid();

            ReplacingTestEntity entity1 = new()
            {
                SellerId = sellerId,
                NmId = 88,
                Price = 300m,
                LastChangeDate = now.AddHours(-1),
                Date = now.Date
            };

            ReplacingTestEntity entity2 = new()
            {
                SellerId = sellerId,
                NmId = 88,
                Price = 500m,
                LastChangeDate = now,
                Date = now.Date
            };

            await _replacingRepository.AddRangeAsync([entity1], CancellationToken.None);

            // Act
            await _replacingRepository.AddRangeAsync([entity2], CancellationToken.None);
            await OptimizeTable(); // Принудительное слияние
            List<ReplacingTestEntity> results = await GetReplacingEntitiesByNmId(88);

            // Assert
            Assert.Single(results); // Ожидаем только одну запись после слияния
            Assert.Equal(500m, results[0].Price); // Проверяем, что новая версия заменила старую
            Assert.Equal(now.ToString("G"), results[0].LastChangeDate.ToString("G")); // Проверяем, что дата обновления соответствует новой записи
            Assert.Equal(1, GetTableRowCount()); // Только одна запись в таблице
        }

        [Fact]
        public async Task AddRangeAsync_WithNonMatchingKeys_ShouldNotOverwrite()
        {
            // Arrange
            DateTime now = DateTime.UtcNow;
            Guid sellerId = Guid.NewGuid();

            ReplacingTestEntity entity1 = new()
            {
                SellerId = sellerId,
                NmId = 99,
                Price = 600m,
                LastChangeDate = now,
                Date = now.Date
            };

            ReplacingTestEntity entity2 = new()
            {
                SellerId = sellerId,
                NmId = 100, // Разный NmId
                Price = 700m,
                LastChangeDate = now.AddHours(1),
                Date = now.Date
            };

            await _replacingRepository.AddRangeAsync([entity1], CancellationToken.None);

            // Act
            await _replacingRepository.AddRangeAsync([entity2], CancellationToken.None);
            await OptimizeTable(); // Принудительное слияние
            List<ReplacingTestEntity> results1 = await GetReplacingEntitiesByNmId(99);
            List<ReplacingTestEntity> results2 = await GetReplacingEntitiesByNmId(100);

            // Assert
            Assert.Single(results1); // Ожидаем одну запись для NmId = 99
            Assert.Equal(600m, results1[0].Price); // Старая запись осталась
            Assert.Single(results2); // Ожидаем одну запись для NmId = 100
            Assert.Equal(700m, results2[0].Price); // Новая запись добавлена
            Assert.Equal(2, GetTableRowCount()); // Две записи в таблице
        }

        /// <summary>
        /// Performs an optimize operation on the ReplacingTestEntities table to force a merge.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        private async Task OptimizeTable()
        {
            await using ClickHouseCommand cmd = _connection.CreateCommand();
            cmd.CommandText = "OPTIMIZE TABLE OtherTableName FINAL";
            await cmd.ExecuteNonQueryAsync();
        }
    }
}