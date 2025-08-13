using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record SalesReportDto(
    [property: JsonPropertyName("date")] DateTime Date,
    [property: JsonPropertyName("lastChangeDate")]
    DateTime LastChangeDate,
    [property: JsonPropertyName("warehouseName")]
    string WarehouseName,
    [property: JsonPropertyName("warehouseType")]
    string WarehouseType,
    [property: JsonPropertyName("countryName")]
    string CountryName,
    [property: JsonPropertyName("oblastOkrugName")]
    string OblastOkrugName,
    [property: JsonPropertyName("regionName")]
    string RegionName,
    [property: JsonPropertyName("supplierArticle")]
    string SupplierArticle,
    [property: JsonPropertyName("nmId")] int NmId,
    [property: JsonPropertyName("barcode")]
    string Barcode,
    [property: JsonPropertyName("category")]
    string Category,
    [property: JsonPropertyName("subject")]
    string Subject,
    [property: JsonPropertyName("brand")] string Brand,
    [property: JsonPropertyName("techSize")]
    string TechSize,
    [property: JsonPropertyName("incomeID")]
    int IncomeId,
    [property: JsonPropertyName("isSupply")]
    bool IsSupply,
    [property: JsonPropertyName("isRealization")]
    bool IsRealization,
    [property: JsonPropertyName("totalPrice")]
    int TotalPrice,
    [property: JsonPropertyName("discountPercent")]
    int DiscountPercent,
    [property: JsonPropertyName("spp")] int Spp,
    [property: JsonPropertyName("paymentSaleAmount")]
    int PaymentSaleAmount,
    [property: JsonPropertyName("forPay")] double ForPay,
    [property: JsonPropertyName("finishedPrice")]
    double FinishedPrice,
    [property: JsonPropertyName("priceWithDisc")]
    double PriceWithDisc,
    [property: JsonPropertyName("saleID")] string SaleId,
    [property: JsonPropertyName("sticker")]
    string Sticker,
    [property: JsonPropertyName("gNumber")]
    string GNumber,
    [property: JsonPropertyName("srid")] string Srid
);