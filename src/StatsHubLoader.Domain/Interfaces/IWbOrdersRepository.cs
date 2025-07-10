using StatsHubLoader.Domain.Entities;

namespace StatsHubLoader.Domain.Interfaces;

public interface IWbOrdersRepository : IRepository<WbOrder>
{
    Task UpdateStatusAsync(string srid, string newStatus, CancellationToken cancellationToken);
}