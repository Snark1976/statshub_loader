namespace StatsHubLoader.Domain.Interfaces;

public interface IRepository<T>
{
    /// <summary>
    /// Массовая вставка данных в ClickHouse
    /// </summary>
    /// <param name="entities">Коллекция сущностей для вставки</param>
    /// <param name="cancellationToken">Токен отмены операции</param>
    Task AddRangeAsync(ICollection<T> entities, CancellationToken cancellationToken);
    
    /// <summary>
    /// Обновление сущности в ClickHouse
    /// </summary>
    /// <param name="entity">Сущность для обновления</param>
    /// <param name="cancellationToken">Токен отмены операции</param>
    Task UpdateAsync(T entity, CancellationToken cancellationToken);
    
    /// <summary>
    /// Удаляет сущность из базы данных по ключу
    /// </summary>
    /// <param name="deletePattern">Сущность для удаления</param>
    /// <param name="cancellationToken">Токен отмены</param>
    Task DeleteAsync(T deletePattern, CancellationToken cancellationToken);
}