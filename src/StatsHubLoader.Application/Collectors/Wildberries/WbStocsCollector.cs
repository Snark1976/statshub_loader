using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Entities.DbModels;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClients;

namespace StatsHubLoader.Application.Collectors.Wildberries;

public class WbStocksCollector(IWbApiClient wbApiClient,  ILogger<WbStocksCollector> logger)
    : WbCollectorBase(logger)
{
    private List<CardDto> _cards = null!;
    private List<BalanceInStockDto> _stocks = null!;
    private List<SubjectDto> _subjects = null!;
    
    protected override async Task CollectDataAsync(
        WbAuthTokenInfo authToken,
        IRateLimiterProvider limiterProvider,
        CancellationToken cancellationToken)
    {
        Task cardsTask = Task.Run(async () =>
        {
            _cards = await wbApiClient.FetchCardsAsync(authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} cards.", _cards.Count);
        }, cancellationToken);

        Task stocksTask = Task.Run(async () =>
        {
            _stocks = await wbApiClient.FetchBalancesInStocksAsync(authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} stocks.", _stocks.Count);
        }, cancellationToken);

        Task subjectsTask = Task.Run(async () =>
        {
            _subjects = await wbApiClient.FetchSubjectsAsync(authToken, limiterProvider, cancellationToken);
            logger.LogInformation("Fetched {Count} subjects.", _subjects.Count);
        }, cancellationToken);

        await Task.WhenAll(cardsTask, stocksTask, subjectsTask);
    }
    
    protected override Task ProcessDataAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
    {
        FrozenDictionary<string, string> parentSubjects = 
            _subjects.ToDictionary(k => k.SubjectName, v => v.ParentName).ToFrozenDictionary();
        FrozenDictionary<int, CardDto> cards =
            _cards.ToDictionary(k => k.NmID).ToFrozenDictionary();
        List<BalanceInStock?> stocks = _stocks.Select(s =>
        {
            if (!cards.TryGetValue(s.NmId, out CardDto? card))
                return null;
            return new BalanceInStock(
                SellerId: authToken.SellerId,
                SellerName: authToken.SellerName,
                NmId: s.NmId,
                Warehouse: s.WarehouseName,
                Barcode: s.Barcode,
                Quantity: s.Quantity,
                InWayToClient: s.InWayToClient,
                InWayFromClient:  s.InWayFromClient,
                QuantityFull:  s.QuantityFull,
                TechSize:  s.TechSize,
                VendorCode: card.VendorCode,
                Brand:  card.Brand,
                Subject: card.SubjectName,
                PhotoUri: card.Photos.FirstOrDefault()?.Square ?? string.Empty,
                Parent: parentSubjects.GetValueOrDefault(card.SubjectName) ?? string.Empty,
                NmIdNameFormula: $"{s.NmId} ({card.VendorCode})",
                BarcodeSizeFormula: $"{s.Barcode} ({s.TechSize})",
                StatusCustom: string.Empty, 
                TagCustom: string.Empty
            );
        }).Where(bis => bis is not null).ToList();
        logger.LogInformation("Collected {Count} stocks.", stocks.Count);
        return Task.CompletedTask;
    }
}