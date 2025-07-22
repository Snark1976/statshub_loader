using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.DataBase;
using Xunit;

namespace StatsHubLoader.Tests.UnitTests.ClickHouse
{
    public class ClickHouseQueryBuilderTests
    {
        [Fact]
        public void Build_SimpleUpdate_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Products")
                .Update(new Dictionary<string, object>
                {
                    {"Name", "Test Product"},
                    {"Price", 19.99m}
                })
                .Where("Id = {0}", 1);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Products` UPDATE `Name` = 'Test Product', `Price` = 19.99 WHERE Id = 1", sql);
        }

        [Fact]
        public void Build_UpdateWithNullValue_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Users")
                .Update(new Dictionary<string, object>
                {
                    {"Name", null!},
                    {"Age", 30}
                })
                .Where("Id = {0}", 5);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Users` UPDATE `Name` = NULL, `Age` = 30 WHERE Id = 5", sql);
        }

        [Fact]
        public void Build_UpdateWithSpecialCharacters_EscapesProperly()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Order-Items")
                .Update(new Dictionary<string, object>
                {
                    {"Item-Name", "Test's Item"},
                    {"Price", 9.99m}
                })
                .Where("Id = {0}", 10);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Order-Items` UPDATE `Item-Name` = 'Test''s Item', `Price` = 9.99 WHERE Id = 10", sql);
        }

        [Fact]
        public void Build_UpdateWithMultipleWhereConditions_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Products")
                .Update(new Dictionary<string, object>
                {
                    {"Stock", 50}
                })
                .Where("Category = {0}", "Electronics")
                .Where("Price > {0}", 100);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Products` UPDATE `Stock` = 50 WHERE Category = 'Electronics' AND Price > 100", sql);
        }

        [Fact]
        public void Build_UpdateWithDifferentOperators_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Users")
                .Update(new Dictionary<string, object>
                {
                    {"Status", "Active"}
                })
                .Where("Age >= {0}", 18)
                .Where("Age <= {0}", 65)
                .Where("Name != {0}", "Admin");

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Users` UPDATE `Status` = 'Active' WHERE Age >= 18 AND Age <= 65 AND Name != 'Admin'", sql);
        }

        [Fact]
        public void Build_SimpleDelete_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Products")
                .Delete()
                .Where("Id = {0}", 1);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Products` DELETE WHERE Id = 1", sql);
        }

        [Fact]
        public void Build_DeleteWithMultipleConditions_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Users")
                .Delete()
                .Where("LastLogin < {0}", DateTime.Parse("2023-01-01"))
                .Where("IsActive = {0}", false);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Users` DELETE WHERE LastLogin < '2023-01-01 00:00:00' AND IsActive = 0", sql);
        }

        [Fact]
        public void Build_DeleteWithoutWhere_ThrowsException()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Logs")
                .Delete();

            // Act & Assert
            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => builder.Build());
            Assert.Contains("WHERE", ex.Message);
        }

        [Fact]
        public void Build_DeleteWithSpecialCharactersInTableName_EscapesProperly()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("User-Logs")
                .Delete()
                .Where("Id = {0}", 100);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `User-Logs` DELETE WHERE Id = 100", sql);
        }

        [Fact]
        public void Build_DeleteWithComplexWhere_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Table("Orders")
                .Delete()
                .Where("(Status = {0} OR Status = {1})", "Completed", "Cancelled")
                .Where("CreatedAt < {0}", DateTime.Parse("2022-01-01"));

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Orders` DELETE WHERE (Status = 'Completed' OR Status = 'Cancelled') AND CreatedAt < '2022-01-01 00:00:00'", sql);
        }

        [Fact]
        public void Build_SimpleSelect_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Select("Id, Name, Price")
                .From("Products");

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("SELECT `Id`, `Name`, `Price` FROM `Products`", sql);
        }

        [Fact]
        public void Build_SelectWithWhere_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Select("*")
                .From("Users")
                .Where("Age > {0}", 18);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("SELECT * FROM `Users` WHERE Age > 18", sql);
        }

        [Fact]
        public void Build_SelectWithMultipleWhere_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Select("Id, Name")
                .From("Orders")
                .Where("Status = {0}", "Completed")
                .Where("CreatedAt > {0}", DateTime.Parse("2023-01-01"));

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("SELECT `Id`, `Name` FROM `Orders` WHERE Status = 'Completed' AND CreatedAt > '2023-01-01 00:00:00'", sql);
        }

        [Fact]
        public void Build_SelectWithSpecialCharacters_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Select("Id, `Full Name`, `Order-Total`")
                .From("User-Orders")
                .Where("`Order-Date` > {0}", DateTime.Parse("2023-01-01"));

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("SELECT `Id`, `Full Name`, `Order-Total` FROM `User-Orders` WHERE `Order-Date` > '2023-01-01 00:00:00'", sql);
        }

        [Fact]
        public void Build_SelectWithoutFrom_ThrowsException()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Select("Id, Name");

            // Act & Assert
            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => builder.Build());
            Assert.Contains("Table name must be specified", ex.Message);
        }

        [Fact]
        public void Build_SelectWithoutColumns_ThrowsException()
        {
            // Arrange
            ClickHouseQueryBuilder builder = new();

            // Act & Assert
            ArgumentException ex1 = Assert.Throws<ArgumentException>(() => builder.Select(""));
            Assert.Equal("Columns cannot be empty. (Parameter 'columns')", ex1.Message);

            ArgumentException ex2 = Assert.Throws<ArgumentException>(() => builder.Select("   "));
            Assert.Equal("Columns cannot be empty. (Parameter 'columns')", ex2.Message);

            ArgumentException ex3 = Assert.Throws<ArgumentException>(() => builder.Select(",,,"));
            Assert.Equal("Columns cannot be empty. (Parameter 'columns')", ex3.Message);
        }

        [Fact]
        public void Build_SelectWithComplexExpressions_GeneratesCorrectSql()
        {
            // Arrange
            IQueryBuilder builder = new ClickHouseQueryBuilder()
                .Select("COUNT(*) as Total, Category")
                .From("Products")
                .Where("Price > {0}", 100)
                .Where("Stock > 0")
                .Where("(IsActive = {0} OR Discount > {1})", true, 0.1m);

            // Act
            string sql = builder.Build();

            // Assert
            Assert.Equal("SELECT `COUNT(*) as Total`, `Category` FROM `Products` WHERE Price > 100 AND Stock > 0 AND (IsActive = 1 OR Discount > 0.1)", sql);
        }
    }
}