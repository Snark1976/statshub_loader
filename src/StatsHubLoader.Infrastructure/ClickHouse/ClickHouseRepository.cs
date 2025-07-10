using ClickHouse.Client.ADO;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.ClickHouse;

public class ClickHouseRepository<T>(ClickHouseConnection connection) : IRepository<T>
{
    private readonly ClickHouseConnection _connection = connection;

    public Task AddAsync(T entity, CancellationToken cancellationToken)
    {
        // Заглушка: добавление одной записи
        throw new NotImplementedException();
    }

    public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken)
    {
        // Заглушка: добавление набора записей
        throw new NotImplementedException();
    }

    public Task UpsertAsync(T entity, CancellationToken cancellationToken)
    {
        // Заглушка: обновление или вставка записи
        throw new NotImplementedException();
    }
}