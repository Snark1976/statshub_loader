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
    /// Collects sales data from the Wildberries API, processes it, and saves it to the database.
    /// </summary>
    /// <param name="wbApiClient">The API client for interacting with Wildberries.</param>
    /// <param name="repository">The repository for database operations with question entities.</param>
    /// <param name="logger">The logger instance for logging question collection operations.</param>
    public class WbSalesCollector(
        IWbApiClient wbApiClient,
        IRepository<Sale> repository,
        ILogger<WbSalesCollector> logger
    ) : WbCollectorBase(logger)
    {
        private List<SalesReportDTO> _sales = null!;
        private List<SubjectDto> _subjects = null!;
        private List<CardDto> _cards = null!;
        private List<Sale> _processedSales = [];

        /// <summary>
        /// Fetches sales-related data (cards, subjects, sales report) from the Wildberries API.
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
                _sales = await wbApiClient.FetchSalesReportAsync(from, authToken, limiterProvider, cancellationToken);
                logger.LogInformation("Fetched {Count} answered questions.", _sales.Count);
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
            _processedSales = _sales
                .Select(salesReportDTO =>
                {
                    if (!cards.TryGetValue(salesReportDTO.NmId, out CardDto? card))
                        return null;
                    return new Sale()
                    {
                        SellerId = authToken.SellerId,
                        SellerName = authToken.SellerName,
                        FinishedPrice = salesReportDTO.FinishedPrice,
                        PriceWithDisc = salesReportDTO.PriceWithDisc,
                        SaleID = salesReportDTO.SaleID,
                        OblastOkrugName = salesReportDTO.OblastOkrugName,
                        RegionName = salesReportDTO.RegionName,
                        Barcode = salesReportDTO.Barcode,
                        Spp = salesReportDTO.Spp,
                        ForPay = salesReportDTO.ForPay,
                        CountryName = salesReportDTO.CountryName,
                        TechSize = salesReportDTO.TechSize,
                        WarehouseName = salesReportDTO.WarehouseName,
                        Date = salesReportDTO.Date,
                        NmId = salesReportDTO.NmId,
                        StatusCustom = string.Empty,
                        TagCustom = string.Empty,
                        VendorCode = card.VendorCode,
                        BrandName = salesReportDTO.Brand,
                        Parent = parentSubjects.GetValueOrDefault(card.SubjectName) ?? string.Empty,
                        Subject = card.SubjectName,
                        NmIdNameFormula = $"{salesReportDTO.NmId} ({card.VendorCode})",
                        BarcodeTechSizeFormula = $"{salesReportDTO.Barcode} ({salesReportDTO.TechSize})",
                    };
                })
                .Where(question => question is not null)
                .Cast<Sale>()
                .ToList();
            logger.LogInformation("Collected {Count} sales.", _processedSales.Count);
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
            if (_processedSales.Count == 0)
            {
                logger.LogInformation("No fresh questions to save for SellerId: {SellerId}", authToken.SellerId);
                return;
            }

            try
            {
                await repository.AddRangeAsync(_processedSales, cancellationToken);

                logger.LogInformation("Successfully saved {Count} questions for SellerId: {SellerId}", _processedSales.Count, authToken.SellerId);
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
            Sale pattern = new() { SellerId = authToken.SellerId };
            List<Sale> questions = await repository.GetEntitiesAsync(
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
