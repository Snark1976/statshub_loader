using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Tests.Infrastructure;

/// <summary>
///     Marker interface for test models that participate in database migrations.
/// </summary>
public interface ITestDbModel : IDbModel
{
}