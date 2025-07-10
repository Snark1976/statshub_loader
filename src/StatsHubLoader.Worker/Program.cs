using StatsHubLoader.Application;
using StatsHubLoader.Application.Subtasks.Wildberries;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure;
using StatsHubLoader.Infrastructure.Http;
using StatsHubLoader.Infrastructure.RabbitMQ;
using StatsHubLoader.Infrastructure.Redis;
using StackExchange.Redis;
using ClickHouse.Client.ADO;
using StatsHubLoader.Infrastructure.ClickHouse;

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
                services.AddSingleton<ICache>(sp =>
                {
                    RedisConnectionFactory factory = sp.GetRequiredService<RedisConnectionFactory>();
                    IConnectionMultiplexer connection = factory.GetConnectionAsync().GetAwaiter().GetResult();
                    return new RedisCache(connection);
                });
                services.AddSingleton<IDistributedLockFactory, RedisDistributedLockFactory>();

                services.AddSingleton<ClickHouseConfiguration>();
                services.AddScoped<ClickHouseConnection>(sp => 
                    new ClickHouseConnection(sp.GetRequiredService<ClickHouseConfiguration>().ConnectionString));
                
                services.AddSingleton<WorkerConfiguration>();
                services.AddHostedService<Worker>();
                
                services.AddSingleton<IStatsCollectorFactory, StatsCollectorFactory>();
                services.AddTransient<IStatsCollector, WbOrdersCollector>();
                
                services.AddScoped(typeof(IRepository<>), typeof(ClickHouseRepository<>));

                services.AddHttpClient("MarketplaceApi")
                    .AddHttpMessageHandler<CustomHttpHandler>();
                
                services.AddTransient<CustomHttpHandler>();
            })
        ;
}