namespace StatsHubLoader.Infrastructure.Http.WbClient;

/// <summary>
///     HTTP client for interacting with the Wildberries API.
/// </summary>
public partial class WbApiClient(IHttpClientFactory httpClientFactory) : IWbApiClient
{
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("MarketplaceApiClient");
    private readonly TimeZoneInfo _moscowZone = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");


    // Реализация каждого метода выгрузки вынесена в отдельный файл
}