using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record IncomeDto(
    [property: JsonPropertyName("incomeId")]
    int IncomeId,
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("date")] DateTime Date,
    [property: JsonPropertyName("lastChangeDate")]
    DateTime LastChangeDate,
    [property: JsonPropertyName("supplierArticle")]
    string SupplierArticle,
    [property: JsonPropertyName("techSize")]
    string TechSize,
    [property: JsonPropertyName("barcode")]
    string Barcode,
    [property: JsonPropertyName("quantity")]
    int Quantity,
    [property: JsonPropertyName("totalPrice")]
    int TotalPrice,
    [property: JsonPropertyName("dateClose")]
    DateTime DateClose,
    [property: JsonPropertyName("warehouseName")]
    string WarehouseName,
    [property: JsonPropertyName("nmId")] int NmId,
    [property: JsonPropertyName("status")] string Status
);