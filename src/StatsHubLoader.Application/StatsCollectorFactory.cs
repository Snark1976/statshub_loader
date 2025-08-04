using Microsoft.Extensions.DependencyInjection;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

public class StatsCollectorFactory(IServiceProvider serviceProvider) : IStatsCollectorFactory
{
    public IStatsCollector[] CreateCollectors(string marketplace, string taskType)
    {
        return (marketplace, taskType) switch
        {
            ("Wildberries", "Base") =>CreateWbBaseCollectors() ,
            ("Wildberries", "Pro") => CreateWbProCollectors(),
            _ => throw new NotSupportedException($"Task {taskType} for {marketplace} is not supported.")
        };
    }

    private IStatsCollector[] CreateWbProCollectors() =>
    [
        CreateCollector("wbStocks"),
        CreateCollector("wbQuestions"),
    ];
    
    private IStatsCollector[] CreateWbBaseCollectors() =>
    [
        CreateCollector("wbStocks"),
        CreateCollector("wbQuestions"),
    ];

    private IStatsCollector CreateCollector(string key) =>
        serviceProvider.GetKeyedService<IStatsCollector>(key) 
        ?? throw new InvalidOperationException($"The collector with the key \"{key}\" was not found");
}