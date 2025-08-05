using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.DTO
{
    public record SupplyReportDTO(
        [property: JsonPropertyName("incomeId")] int IncomeId,
        [property: JsonPropertyName("number")] string Number,
        [property: JsonPropertyName("date")] DateTime Date,
        [property: JsonPropertyName("lastChangeDate")] DateTime LastChangeDate,
        [property: JsonPropertyName("supplierArticle")] string SupplierArticle,
        [property: JsonPropertyName("techSize")] string TechSize,
        [property: JsonPropertyName("barcode")] string Barcode,
        [property: JsonPropertyName("quantity")] int Quantity,
        [property: JsonPropertyName("totalPrice")] int TotalPrice,
        [property: JsonPropertyName("dateClose")] DateTime DateClose,
        [property: JsonPropertyName("warehouseName")] string WarehouseName,
        [property: JsonPropertyName("nmId")] int NmId,
        [property: JsonPropertyName("status")] string Status
    );

}
