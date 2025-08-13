using Microsoft.Extensions.DependencyInjection;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

public class StatsCollectorFactory(IServiceProvider serviceProvider) : IStatsCollectorFactory
{
    public IStatsCollector[] CreateCollectors(string marketplace, string taskType)
    {
        return (marketplace, taskType) switch
        {
            ("Wildberries", "Base") => CreateWbBaseCollectors(),
            ("Wildberries", "Pro") => CreateWbProCollectors(),
            ("Test", "Test") => CreateTestCollectors(),
            _ => throw new NotSupportedException($"Task {taskType} for {marketplace} is not supported.")
        };
    }

    private IStatsCollector[] CreateWbProCollectors()
    {
        return
        [
            CreateCollector("wbStocks"),
            CreateCollector("wbQuestions"),
            CreateCollector("wbFeedbacks")
        ];
    }

    private IStatsCollector[] CreateWbBaseCollectors()
    {
        return
        [
            CreateCollector("wbStocks"),
            CreateCollector("wbQuestions"),
            CreateCollector("wbFeedbacks"),
            CreateCollector("wbSales"),
            CreateCollector("wbOrders"),
            CreateCollector("wbIncomes"),
            CreateCollector("wbAdvertStats"),
            CreateCollector("wbAcceptance")
            
        ];
    }

    private IStatsCollector[] CreateTestCollectors()
    {
        return
        [
            CreateCollector("wbAcceptance")
        ];
    }

    private IStatsCollector CreateCollector(string key)
    {
        return serviceProvider.GetKeyedService<IStatsCollector>(key)
               ?? throw new InvalidOperationException($"The collector with the key \"{key}\" was not found");
    }
}