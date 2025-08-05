using JetBrains.Annotations;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Domain.Entities.DbModels;

[PublicAPI]
public record Sale : IDbModel
{
    public double FinishedPrice { get; init; } //Выручка с СПП Sale.finishedPrice
    public double PriceWithDisc { get; init; } //Выручка без СПП Sale.priceWithDisc

    [ClickHouseColumn("FixedString(15)")]
    public string SaleID { get; init; } = string.Empty; //ID Продажи Sale.SaleID

    public string OblastOkrugName { get; init; } = string.Empty; //Область Sale.oblastOkrugName
    public string RegionName { get; init; } = string.Empty; //Регион Sale.regionName

    [ClickHouseColumn("FixedString(30)")]
    public string Barcode { get; init; } = string.Empty; //Баркод Sale.barcode

    public double Spp { get; init; } //СПП Sale.spp
    public double ForPay { get; init; }//Перечислено продавцу Sale.forPay
    public string CountryName { get; init; } = string.Empty; //Страна Sale.countryName

    public string TechSize { get; init; } = string.Empty; //Размер Sale.techSize
    public string WarehouseName { get; init; } = string.Empty; //Склад Sale.warehouseName
    [OrderBy(1)]
    public DateTime Date { get; init; } //Дата sale.date

    public string Brand { get; init; } = string.Empty; //Бренд Sale.brandName
    public int NmId { get; init; } //Артикул Sale.nmId


}
