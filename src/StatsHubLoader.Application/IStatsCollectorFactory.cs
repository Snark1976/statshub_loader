using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

public interface IStatsCollectorFactory
{
    IStatsCollector[] CreateCollectors(string marketplace, string taskType);
}