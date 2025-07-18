namespace StatsHubLoader.Domain.Interfaces;

public interface IRepository<T>
{
    Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken);
    Task UpdateAsync(T entity, CancellationToken cancellationToken);
    
}