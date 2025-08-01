using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.DTO
{
    internal class OrdersDTO;

    public record OrderDTO(
        [property: JsonPropertyName("date")] DateTime Date,
        [property: JsonPropertyName("lastChangeDate")] DateTime LastChangeDate,
        [property: JsonPropertyName("warehouseName")] string WarehouseName,
        [property: JsonPropertyName("warehouseType")] string WarehouseType,
        [property: JsonPropertyName("countryName")] string CountryName,
        [property: JsonPropertyName("oblastOkrugName")] string OblastOkrugName,
        [property: JsonPropertyName("regionName")] string RegionName,
        [property: JsonPropertyName("supplierArticle")] string SupplierArticle,
        [property: JsonPropertyName("nmId")] int NmId,
        [property: JsonPropertyName("barcode")] string Barcode,
        [property: JsonPropertyName("category")] string Category,
        [property: JsonPropertyName("subject")] string Subject,
        [property: JsonPropertyName("brand")] string Brand,
        [property: JsonPropertyName("techSize")] string TechSize,
        [property: JsonPropertyName("incomeID")] int IncomeID,
        [property: JsonPropertyName("isSupply")] bool IsSupply,
        [property: JsonPropertyName("isRealization")] bool IsRealization,
        [property: JsonPropertyName("totalPrice")] decimal TotalPrice,
        [property: JsonPropertyName("discountPercent")] int DiscountPercent,
        [property: JsonPropertyName("spp")] decimal Spp,
        [property: JsonPropertyName("finishedPrice")] decimal FinishedPrice,
        [property: JsonPropertyName("priceWithDisc")] decimal PriceWithDisc,
        [property: JsonPropertyName("isCancel")] bool IsCancel,
        [property: JsonPropertyName("cancelDate")] DateTime CancelDate,
        [property: JsonPropertyName("sticker")] string Sticker,
        [property: JsonPropertyName("gNumber")] string GNumber,
        [property: JsonPropertyName("srid")] string Srid
    );


}
