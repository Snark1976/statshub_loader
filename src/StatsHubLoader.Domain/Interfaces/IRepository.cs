namespace StatsHubLoader.Domain.Interfaces;

public interface IRepository<T>
{
    /// <summary>
    ///     Performs a bulk insertion of entities into the ClickHouse database asynchronously.
    /// </summary>
    /// <param name="entities">The collection of entities to insert. Can be null or empty.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the bulk copy operation fails.</exception>
    Task AddRangeAsync(ICollection<T> entities, CancellationToken cancellationToken);

    /// <summary>
    ///     Retrieves all entities of type T with pagination, optional pattern-based filtering, and custom WHERE clause.
    /// </summary>
    /// <param name="pattern">An optional pattern entity to filter results based on SelectKey attributes.</param>
    /// <param name="whereClause">An optional custom WHERE clause to append to the query.</param>
    /// <param name="orderByClause">Optional custom ORDER BY clause to override default sorting defined by [OrderBy] attributes (e.g., "CreatedAt DESC").</param>
    /// <param name="pageNumber">The page number (1-based).</param>
    /// <param name="pageSize">The number of items per page.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A list of entities matching the criteria.</returns>
    /// <exception cref="ArgumentException">Thrown if pageNumber or pageSize is invalid.</exception>
    Task<List<T>> GetEntitiesAsync(
        T? pattern = default,
        string? whereClause = null,
        string? orderByClause = null,
        int pageNumber = 1,
        int pageSize = 1000,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///     Updates entities in the ClickHouse database asynchronously.
    /// </summary>
    /// <param name="updatePattern">The update pattern to update.</param>
    /// <param name="whereClause">An optional custom WHERE clause to append to the query.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="updatePattern" /> is null.</exception>
    Task UpdateAsync(T updatePattern, string? whereClause = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Asynchronously deletes entities from the ClickHouse database that match the key properties of the specified pattern.
    /// </summary>
    /// <param name="deletePattern">The delete pattern to delete.</param>
    /// <param name="whereClause">An optional custom WHERE clause to append to the query.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="deletePattern" /> is null.</exception>
    Task DeleteAsync(T? deletePattern, string? whereClause = null, CancellationToken cancellationToken = default);
}