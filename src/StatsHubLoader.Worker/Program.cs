using ClickHouse.Client.ADO;
using Microsoft.AspNetCore.Builder;
using Microsoft.OpenApi.Models;
using StatsHubLoader.Application;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.DataBase;
using StatsHubLoader.Infrastructure.DistributedCache;
using StatsHubLoader.Infrastructure.Http;
using StatsHubLoader.Infrastructure.MessagingQueue;
using StatsHubLoader.Worker.Endpoints;

namespace StatsHubLoader.Worker;

public static class Program
{
    public static async Task Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        builder.Configuration
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables();

        builder.Services.AddSingleton<RabbitMqConfiguration>();
        builder.Services.AddSingleton<IMessageConsumer, RabbitMqConsumer>();
        
        builder.Services.AddSingleton<RedisConnectionFactory>();
        builder.Services.AddSingleton<ICache, RedisCache>();

        builder.Services.AddScoped<ClickHouseConnection>(_ => 
            new ClickHouseConnection(builder.Configuration.GetValue<string>("ClickHouse:ConnectionString")));
        builder.Services.AddScoped<IQueryBuilderFactory, QueryBuilderFactory>();
        builder.Services.AddScoped(typeof(IRepository<>), typeof(ClickHouseRepository<>));
        builder.Services.AddScoped<ClickHouseMigrationService<IDbModel>>();
        
        builder.Services.AddHttpClientServices();
        builder.Services.AddApplicationServices();
        
        builder.Services.AddSingleton<WorkerConfiguration>();
        builder.Services.AddHostedService<Worker>();
        
        // Добавление сваггера для отладки кода в режиме разработки
        if (builder.Environment.IsDevelopment())
        {
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "StatsHubLoader Debug API", Version = "v1" });
            });

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowAll", policy =>
                {
                    policy.AllowAnyOrigin()
                          .AllowAnyMethod()
                          .AllowAnyHeader();
                });
            });
        }
        


        WebApplication app = builder.Build();
        
        // Применение миграций при старте приложения
        using (IServiceScope scope = app.Services.CreateScope())
        {
            ClickHouseMigrationService<IDbModel> migrationService = scope.ServiceProvider.GetRequiredService<ClickHouseMigrationService<IDbModel>>();
            
            await migrationService.ApplyAllMigrationsAsync();
        }

        // Добавление сваггера для отладки кода в режиме разработки
        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
            app.UseSwagger();
            app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "StatsHubLoader Debug API v1"));
            app.UseRouting();
            app.UseCors("AllowAll");
            app.MapDebugEndpoints();
        }

        await app.RunAsync();
    }
}