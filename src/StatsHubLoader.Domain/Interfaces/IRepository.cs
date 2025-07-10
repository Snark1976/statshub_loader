namespace StatsHubLoader.Domain.Interfaces;

public interface IRepository<T>
{
    Task AddAsync(T entity, CancellationToken cancellationToken);
    Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken);
    Task UpsertAsync(T entity, CancellationToken cancellationToken);
}