using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.DTO
{
    public record PaidStorageDTO(
        [property: JsonPropertyName("date")] string Date,
        [property: JsonPropertyName("logWarehouseCoef")] int LogWarehouseCoef,
        [property: JsonPropertyName("officeId")] int OfficeId,
        [property: JsonPropertyName("warehouse")] string Warehouse,
        [property: JsonPropertyName("warehouseCoef")] double WarehouseCoef,
        [property: JsonPropertyName("giId")] int GiId,
        [property: JsonPropertyName("chrtId")] int ChrtId,
        [property: JsonPropertyName("size")] string Size,
        [property: JsonPropertyName("barcode")] string Barcode,
        [property: JsonPropertyName("subject")] string Subject,
        [property: JsonPropertyName("brand")] string Brand,
        [property: JsonPropertyName("vendorCode")] string VendorCode,
        [property: JsonPropertyName("nmId")] int NmId,
        [property: JsonPropertyName("volume")] decimal Volume,
        [property: JsonPropertyName("calcType")] string CalcType,
        [property: JsonPropertyName("warehousePrice")] double WarehousePrice,
        [property: JsonPropertyName("barcodesCount")] int BarcodesCount,
        [property: JsonPropertyName("palletPlaceCode")] int PalletPlaceCode,
        [property: JsonPropertyName("palletCount")] decimal PalletCount,
        [property: JsonPropertyName("originalDate")] string OriginalDate,
        [property: JsonPropertyName("loyaltyDiscount")] decimal LoyaltyDiscount,
        [property: JsonPropertyName("tariffFixDate")] string TariffFixDate,
        [property: JsonPropertyName("tariffLowerDate")] string TariffLowerDate
    );


}
