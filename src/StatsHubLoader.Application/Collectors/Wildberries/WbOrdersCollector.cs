using Microsoft.Extensions.Logging;
using StatsHubLoader.Domain.DTO;
using StatsHubLoader.Domain.Entities;
using StatsHubLoader.Domain.Entities.DbModels;
using StatsHubLoader.Domain.Interfaces;
using StatsHubLoader.Infrastructure.Http.WbClient;
using System.Collections.Frozen;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace StatsHubLoader.Application.Collectors.Wildberries
{

    /// <summary>
    /// Collects order data from the Wildberries API, processes it, and saves it to the database.
    /// </summary>
    /// <param name="wbApiClient">The API client for interacting with Wildberries.</param>
    /// <param name="repository">The repository for database operations with question entities.</param>
    /// <param name="logger">The logger instance for logging question collection operations.</param>
    public class WbOrdersCollector(
        IWbApiClient wbApiClient,
        IRepository<Order> repository,
        ILogger<WbOrdersCollector> logger
    ) : WbCollectorBase(logger)
    {
        private List<OrderDto> _orders = null!;
        private List<SubjectDto> _subjects = null!;
        private List<CardDto> _cards = null!;
        private List<Order> _processedOrders = [];

        /// <summary>
        /// Fetches Orders-related data (cards, subjects, Orders report) from the Wildberries API.
        /// </summary>
        /// <param name="authToken">The authentication token information for the seller.</param>
        /// <param name="limiterProvider">The rate limiter provider to control API request frequency.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        protected override async Task CollectDataAsync(
            WbAuthTokenInfo authToken,
            IRateLimiterProvider limiterProvider,
            CancellationToken cancellationToken)
        {
            Task salesTask = Task.Run(async () =>
            {
                DateTime from = await GetDateFromAsync(authToken);
                _orders = await wbApiClient.FetchOrdersAsync(from, authToken, limiterProvider, cancellationToken);
                logger.LogInformation("Fetched {Count} orders.", _orders.Count);
            }, cancellationToken);

            Task cardsTask = Task.Run(async () =>
            {
                _cards = await wbApiClient.FetchCardsAsync(authToken, limiterProvider, cancellationToken);
                logger.LogInformation("Fetched {Count} cards.", _cards.Count);
            }, cancellationToken);

            Task subjectsTask = Task.Run(async () =>
            {
                _subjects = await wbApiClient.FetchSubjectsAsync(authToken, limiterProvider, cancellationToken);
                logger.LogInformation("Fetched {Count} subjects.", _subjects.Count);
            }, cancellationToken);

            await Task.WhenAll(salesTask, cardsTask, subjectsTask);
        }

        /// <summary>
        /// Processes fetched question data, combining it with card and subject information into question entities.
        /// </summary>
        /// <param name="authToken">The authentication token information for the seller.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        protected override Task ProcessDataAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
        {
            FrozenDictionary<string, string> parentSubjects =
                _subjects.ToDictionary(k => k.SubjectName, v => v.ParentName).ToFrozenDictionary();
            FrozenDictionary<int, CardDto> cards =
                _cards.ToDictionary(k => k.NmID).ToFrozenDictionary();
            _processedOrders = _orders
                .Select(ordersDto =>
                {
                    if (!cards.TryGetValue(ordersDto.NmId, out CardDto? card))
                        return null;
                    return new Order()
                    {
                        SellerId = authToken.SellerId,
                        SellerName = authToken.SellerName,
                        Date = ordersDto.Date,
                        WarehouseName = ordersDto.WarehouseName,
                        CountryName = ordersDto.CountryName,
                        OblastOkrugName = ordersDto.OblastOkrugName,
                        RegionName = ordersDto.RegionName,
                        NmId = ordersDto.NmId,
                        Barcode = ordersDto.Barcode,
                        Brand = ordersDto.Brand,
                        TechSize = ordersDto.TechSize,
                        Spp = ordersDto.Spp,
                        FinishedPrice = ordersDto.FinishedPrice,
                        PriceWithDisc = ordersDto.PriceWithDisc,
                        IsCancel = ordersDto.IsCancel,
                        Subject = card.SubjectName,
                        Parent = parentSubjects.GetValueOrDefault(card.SubjectName) ?? string.Empty,
                        VendorCode = card.VendorCode,
                        TagCustom = string.Empty,
                        StatusCustom = string.Empty,
                        NmIdNameFormula = $"{ordersDto.NmId} ({card.VendorCode})",
                        BarcodeTechSizeFormula = $"{ordersDto.Barcode} ({ordersDto.TechSize})",
                    };
                })
                .Where(question => question is not null)
                .Cast<Order>()
                .ToList();
            logger.LogInformation("Collected {Count} sales.", _processedOrders.Count);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Saves processed question entities to the database.
        /// </summary>
        /// <param name="authToken">The authentication token information for the seller.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        protected override async Task SaveToDatabaseAsync(WbAuthTokenInfo authToken, CancellationToken cancellationToken)
        {
            if (_processedOrders.Count == 0)
            {
                logger.LogInformation("No fresh questions to save for SellerId: {SellerId}", authToken.SellerId);
                return;
            }

            try
            {
                await repository.AddRangeAsync(_processedOrders, cancellationToken);

                logger.LogInformation("Successfully saved {Count} questions for SellerId: {SellerId}", _processedOrders.Count, authToken.SellerId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error saving questions for SellerId: {SellerId}", authToken.SellerId);
                throw;
            }
        }

        /// <summary>
        /// Retrieves the date of the most recent question for the seller to determine the starting point for fetching new questions.
        /// </summary>
        /// <param name="authToken">The authentication token information for the seller.</param>
        /// <returns>A task that returns the date of the most recent question or one year ago if none exists.</returns>
        private async Task<DateTime> GetDateFromAsync(WbAuthTokenInfo authToken)
        {
            Order pattern = new() { SellerId = authToken.SellerId };
            List<Order> questions = await repository.GetEntitiesAsync(
                pattern: pattern,
                orderByClause: "Date DESC",
                pageNumber: 1,
                pageSize: 1,
                cancellationToken: CancellationToken.None
            );
            return questions.FirstOrDefault()?.Date ?? DateTime.Now.AddYears(-1);
        }
    }
}
