using Microsoft.Extensions.DependencyInjection;
using StatsHubLoader.Application.Collectors.Wildberries;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

public class StatsCollectorFactory(IServiceProvider serviceProvider) : IStatsCollectorFactory
{
    public IStatsCollector[] CreateCollectors(string marketplace, string taskType)
    {
        return (marketplace, taskType) switch
        {
            ("Wildberries", "Base") => [serviceProvider.GetService<WbOrdersCollector>()!],
            ("Wildberries", "Pro") => [serviceProvider.GetService<WbOrdersCollector>()!],
            _ => throw new NotSupportedException($"Task {taskType} for {marketplace} is not supported.")
        };
    }
}