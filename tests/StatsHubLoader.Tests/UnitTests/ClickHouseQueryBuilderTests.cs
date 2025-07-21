using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;
using StatsHubLoader.Infrastructure.DataBase;
using StatsHubLoader.Domain.Attributes;

namespace StatsHubLoader.Tests.UnitTests
{
    public class ClickHouseQueryBuilderTests
    {
        [Fact]
        public void Build_SimpleUpdate_GeneratesCorrectSql()
        {
            // Arrange
            var builder = new ClickHouseQueryBuilder()
                .Table("Products")
                .Update(new Dictionary<string, object>
                {
                    {"Name", "Test Product"},
                    {"Price", 19.99m}
                })
                .Where("Id = {0}", 1);

            // Act
            var sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Products` UPDATE `Name` = 'Test Product', `Price` = 19.99 WHERE Id = 1", sql);
        }

        [Fact]
        public void Build_UpdateWithNullValue_GeneratesCorrectSql()
        {
            // Arrange
            var builder = new ClickHouseQueryBuilder()
                .Table("Users")
                .Update(new Dictionary<string, object>
                {
                    {"Name", null},
                    {"Age", 30}
                })
                .Where("Id = {0}", 5);

            // Act
            var sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Users` UPDATE `Name` = NULL, `Age` = 30 WHERE Id = 5", sql);
        }

        [Fact]
        public void Build_UpdateWithSpecialCharacters_EscapesProperly()
        {
            // Arrange
            var builder = new ClickHouseQueryBuilder()
                .Table("Order-Items")
                .Update(new Dictionary<string, object>
                {
                    {"Item-Name", "Test's Item"},
                    {"Price", 9.99m}
                })
                .Where("Id = {0}", 10);

            // Act
            var sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Order-Items` UPDATE `Item-Name` = 'Test''s Item', `Price` = 9.99 WHERE Id = 10", sql);
        }

        [Fact]
        public void Build_UpdateWithMultipleWhereConditions_GeneratesCorrectSql()
        {
            // Arrange
            var builder = new ClickHouseQueryBuilder()
                .Table("Products")
                .Update(new Dictionary<string, object>
                {
                    {"Stock", 50}
                })
                .Where("Category = {0}", "Electronics")
                .Where("Price > {0}", 100);

            // Act
            var sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Products` UPDATE `Stock` = 50 WHERE Category = 'Electronics' AND Price > 100", sql);
        }

        [Fact]
        public void Build_UpdateWithDifferentOperators_GeneratesCorrectSql()
        {
            // Arrange
            var builder = new ClickHouseQueryBuilder()
                .Table("Users")
                .Update(new Dictionary<string, object>
                {
                    {"Status", "Active"}
                })
                .Where("Age >= {0}", 18)
                .Where("Age <= {0}", 65)
                .Where("Name != {0}", "Admin");

            // Act
            var sql = builder.Build();

            // Assert
            Assert.Equal("ALTER TABLE `Users` UPDATE `Status` = 'Active' WHERE Age >= 18 AND Age <= 65 AND Name != 'Admin'", sql);
        }
    }
}