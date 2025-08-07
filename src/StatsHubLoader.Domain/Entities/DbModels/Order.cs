using JetBrains.Annotations;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;
using StatsHubLoader.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.Entities.DbModels
{
    [PublicAPI]
    public record Order : IDbModel
    {
        [SelectKey(ComparisonOperator.Equal)]
        [OrderBy(1)]
        public Guid SellerId { get; init; } // Seller ID 

        public string SellerName { get; init; } = string.Empty; // Seller name

        [OrderBy(2)]
        public DateTime Date { get; init; } //Дата Order.date

        public string WarehouseName { get; init; } = string.Empty; //Склад	Order.warehouseName

        public string CountryName { get; init; } = string.Empty; //Страна	Order.countryName

        public string OblastOkrugName { get; init; } = string.Empty; //Область	Order.oblastOkrugName

        public string RegionName { get; init; } = string.Empty; //Регион	Order.regionName

        [OrderBy(3)]
        public int NmId { get; init; } //Артикул	NmID.nmId

        [ClickHouseColumn("FixedString(30)")]
        public string Barcode { get; init; } = string.Empty; //Баркод	Order.barcode
       
        public string Brand { get; init; } = string.Empty; //Бренд	NmID.brandName

        [ClickHouseColumn("FixedString(30)")]
        public string TechSize { get; init; } = string.Empty; //Размер	Order.techSizeName
        
        public double Spp { get; init; } //СПП	Order.spp

        public double FinishedPrice { get; init; } //Заказы с СПП	Order.finishedPrice

        public double PriceWithDisc { get; init; } //Заказы без СПП	Order.priceWithDisc

        public bool IsCancel { get; init; } //Отмена	Order.isCancel

        public string Subject { get; init; } = string.Empty; // Subcategory (NmID.subjectName)

        public string Parent { get; init; } = string.Empty; // Category (NmID.categoryName)

        public string VendorCode { get; init; } = string.Empty; //Имя артикула

        public string TagCustom { get; init; } = string.Empty; // Custom tag

        public string StatusCustom { get; init; } = string.Empty; // Custom status

        public string NmIdNameFormula { get; init; } = string.Empty; //Артикул (Имя артикула)

        public string BarcodeTechSizeFormula { get; init; } = string.Empty;  //Баркод (Размер)
    }
}
