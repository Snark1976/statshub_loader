using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClients;

namespace StatsHubLoader.Application.Collectors.Wildberries;

public class WbStocksCollector(IRepository<WbOrder> repository, IWbApiClient wbApiClient,  ILogger<WbStocksCollector> logger)
    : IStatsCollector
{
    public async Task CollectAsync(SellerTask sellerTask, IRateLimiterProvider limiterProvider , CancellationToken cancellationToken)
    {
        await CollectDataAsync(sellerTask, limiterProvider, cancellationToken);
        await ProcessDataAsync(cancellationToken);
        await SaveToDatabaseAsync(cancellationToken);
    }

    private async Task CollectDataAsync(SellerTask sellerTask, IRateLimiterProvider limiterProvider , CancellationToken cancellationToken)
    {
        List<CardDto> cards = await wbApiClient.FetchCardsAsync(
            authToken: sellerTask.ApiKey,
            limiterProvider:  limiterProvider,
            cancellationToken: cancellationToken
            );
        logger.LogInformation("Загружено {cardsCount} карточек", cards.Count );
    }

    private async Task ProcessDataAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Processing orders...");
        // Заглушка: обработка данных
        await Task.CompletedTask;
    }

    private async Task SaveToDatabaseAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Saving orders to DataBase...");
        // Заглушка: сохранение в DataBase
        await Task.CompletedTask;
    }
}