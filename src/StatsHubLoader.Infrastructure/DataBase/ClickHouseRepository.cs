using System.Reflection;
using ClickHouse.Client.ADO;
using ClickHouse.Client.Copy;
using ClickHouse.Client.Utility;
using StatsHubLoader.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace StatsHubLoader.Infrastructure.DataBase;

public class ClickHouseRepository<T>(ClickHouseConnection connection) : IRepository<T>
{
    private string _tableName = connection.Database + '.' + typeof(T).Name;

    public async Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken)
    {
        if (entities == null || !entities.Any())
            return;

        PropertyInfo[] properties = typeof(T).GetProperties();

        using ClickHouseBulkCopy bulkCopy = new(connection)
        {
            DestinationTableName = _tableName,
            ColumnNames = properties.Select(p => p.Name).ToArray(),
            BatchSize = 10000
        };

        await bulkCopy.InitAsync();

        IEnumerable<object?[]> values = entities.Select(entity =>
            properties.Select(p => p.GetValue(entity)).ToArray()
        );
        
        await bulkCopy.WriteToServerAsync(values, cancellationToken);
    }

    public Task UpdateAsync(T entity, CancellationToken cancellationToken)
    {
        // Заглушка: обновление или вставка записи
        throw new NotImplementedException();
    }

}