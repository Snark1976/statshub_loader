using ClickHouse.Client.ADO;
using StatsHubLoader.Application;
using StatsHubLoader.Application.Collectors.Wildberries;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http;
using StatsHubLoader.Infrastructure.DataBase;
using StatsHubLoader.Infrastructure.DistributedCache;
using StatsHubLoader.Infrastructure.MessagingQueue;

namespace StatsHubLoader.Worker;

public static class Program
{
    public static void Main(string[] args)
    {
        CreateHostBuilder(args).Build().Run();
    }

    private static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureAppConfiguration((hostContext, config) =>
            {
                config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                config.AddJsonFile($"appsettings.{hostContext.HostingEnvironment.EnvironmentName}.json", optional: true, reloadOnChange: true);
                config.AddEnvironmentVariables();
            })
            .ConfigureServices((hostContext, services) =>
            {
                services.AddSingleton<RabbitMqConfiguration>();
                services.AddSingleton<IMessageConsumer, RabbitMqConsumer>();
                
                services.AddSingleton<RedisConnectionFactory>();
                services.AddSingleton<ICache, RedisCache>();

                services.AddScoped<ClickHouseConnection>(_ => 
                    new ClickHouseConnection(hostContext.Configuration.GetValue<string>("ClickHouse:ConnectionString")));
                services.AddScoped(typeof(IRepository<>), typeof(ClickHouseRepository<>));
                
                services.AddSingleton<WorkerConfiguration>();
                services.AddHostedService<Worker>();
                
                services.AddSingleton<IDistributedLockFactory, DistributedLockFactory>();
                services.AddSingleton<IStatsCollectorFactory, StatsCollectorFactory>();
                services.AddTransient<IStatsCollector, WbOrdersCollector>();

                // Register HTTP-related services
                services.AddHttpServices();
            })
        ;
}