using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record BalanceInStockDto(
    [property: JsonPropertyName("lastChangeDate")]
    string LastChangeDate,
    [property: JsonPropertyName("warehouseName")]
    string WarehouseName,
    [property: JsonPropertyName("supplierArticle")]
    string SupplierArticle,
    [property: JsonPropertyName("nmId")] int NmId,
    [property: JsonPropertyName("barcode")]
    string Barcode,
    [property: JsonPropertyName("quantity")]
    int Quantity,
    [property: JsonPropertyName("inWayToClient")]
    int InWayToClient,
    [property: JsonPropertyName("inWayFromClient")]
    int InWayFromClient,
    [property: JsonPropertyName("quantityFull")]
    int QuantityFull,
    [property: JsonPropertyName("category")]
    string Category,
    [property: JsonPropertyName("subject")]
    string Subject,
    [property: JsonPropertyName("brand")] string Brand,
    [property: JsonPropertyName("techSize")]
    string TechSize,
    [property: JsonPropertyName("Price")] int Price,
    [property: JsonPropertyName("Discount")]
    int Discount,
    [property: JsonPropertyName("isSupply")]
    bool IsSupply,
    [property: JsonPropertyName("isRealization")]
    bool IsRealization,
    [property: JsonPropertyName("SCCode")] string ScCode
);