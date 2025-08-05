using JetBrains.Annotations;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Domain.Entities.DbModels;

[PublicAPI]
public record Sale : IDbModel
{
    [SelectKey(ComparisonOperator.Equal)]
    [OrderBy(1)]
    public Guid SellerId { get; init; } // Seller ID 

    public string SellerName { get; init; } = string.Empty; // Seller name
   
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

    [OrderBy(2)]
    public DateTime Date { get; init; } //Дата sale.date

    public string BrandName { get; init; } = string.Empty; //Бренд Sale.brandName

    [OrderBy(3)]
    public int NmId { get; init; } //Артикул Sale.nmId

    public string Subject { get; init; } = string.Empty; // Subcategory (NmID.subjectName)

    public string Parent { get; init; } = string.Empty; // Category (NmID.categoryName)


    public string VendorCode { get; init; } = string.Empty; //Имя артикула
    
    public string TagCustom { get; init; } = string.Empty; // Custom tag
    
    public string StatusCustom { get; init; } = string.Empty; // Custom status

    public string NmIdNameFormula { get; init; } = string.Empty; //Артикул (Имя артикула)
   
    public string BarcodeTechSizeFormula { get; init; } = string.Empty;  //Баркод (Размер)
}
