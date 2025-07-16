namespace StatsHubLoader.Domain.Interfaces;

public interface IStatsCollectorFactory
{
    IStatsCollector[] CreateCollectors(string marketplace, string taskType);
}