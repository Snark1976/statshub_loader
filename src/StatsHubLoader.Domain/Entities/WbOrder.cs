namespace StatsHubLoader.Domain.Entities;

public record WbOrder
{
    public required string Srid { get; init; }
    public DateTime Date { get; init; }
    public DateTime? DateWithoutTime { get; init; }
    public DateTime LastChangeDate { get; init; }
    public required string WarehouseId { get; init; }
    public string? CountryId { get; init; }
    public required string OblastOkrugName { get; init; }
    public required string RegionName { get; init; }
    public required string SupplierArticle { get; init; }
    public int? NmId { get; init; }
    public string? TechSizeId { get; init; }
    public required string Barcode { get; init; }
    public int? IncomeId { get; init; }
    public bool IsSupply { get; init; }
    public bool IsRealization { get; init; }
    public decimal TotalPrice { get; init; }
    public int DiscountPercent { get; init; }
    public int Spp { get; init; }
    public decimal FinishedPrice { get; init; }
    public decimal PriceWithDisc { get; init; }
    public bool IsCancel { get; init; }
    public DateTime CancelDate { get; init; }
    public DateTime? CancelDateWithoutTime { get; init; }
    public string? Sticker { get; init; }
    public string? GNumber { get; init; }
    public required string SellerId { get; init; }
    public string? SellerName { get; init; }
    public string? WarehouseName { get; init; }
    public string? TechSizeName { get; init; }
    public string? CountryName { get; init; }
}