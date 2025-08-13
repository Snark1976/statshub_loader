using Microsoft.Extensions.DependencyInjection;
using StatsHubLoader.Application.Collectors.Wildberries;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddSingleton<IDistributedLockFactory, DistributedLockFactory>();

        services.AddScoped<IStatsCollectorFactory, StatsCollectorFactory>();

        services.AddKeyedScoped<IStatsCollector, WbStocksCollector>("wbStocks");
        services.AddKeyedScoped<IStatsCollector, WbQuestionsCollector>("wbQuestions");
        services.AddKeyedScoped<IStatsCollector, WbFeedbacksCollector>("wbFeedbacks");
        services.AddKeyedScoped<IStatsCollector, WbSalesCollector>("wbSales");
        services.AddKeyedScoped<IStatsCollector, WbOrdersCollector>("wbOrders");
        services.AddKeyedScoped<IStatsCollector, WbIncomesCollector>("wbIncomes");
        services.AddKeyedScoped<IStatsCollector, WbAdvertStatsCollector>("wbAdvertStats");
        services.AddKeyedScoped<IStatsCollector, WbAcceptanceCollector>("wbAcceptance");

        return services;
    }
}