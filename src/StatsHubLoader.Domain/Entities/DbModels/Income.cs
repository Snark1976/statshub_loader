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
    public record OrderDto : IDbModel
    {
        [SelectKey(ComparisonOperator.Equal)]
        [OrderBy(1)]
        public Guid SellerId { get; init; } // Seller ID 

        public string SellerName { get; init; } = string.Empty; // Seller name

        public int IncomeId { get; init; } //ID Поставки	Income.incomeId

        public string Barcode { get; init; } = string.Empty; //Баркод	Income.barcode

        public int Quantity { get; init; } //Кол-во поставленного товара	Income.quantity

        public double TotalPrice { get; init; } //Стоимость поставок	Income.totalPrice

        public string Status { get; init; } = string.Empty; //Статус поставки	Income.status

        public string TechSize { get; init; } = string.Empty; //Размер	Income.techSize

        public string WarehouseName { get; init; } = string.Empty; // Склад	Income.warehouseNameName
        
        public DateTime Date { get; init; } //Дата	Income.lastChangeDate

        public int NmId { get; init; } //Артикул	NmID.nmId
        
        public string VendorCode { get; init; } = string.Empty; //Имя артикула

        public string Subject { get; init; } = string.Empty; // Subcategory (NmID.subjectName)

        public string Parent { get; init; } = string.Empty; // Category (NmID.categoryName)

        public string NmIdNameFormula { get; init; } = string.Empty; //Артикул (Имя артикула)

        public string BarcodeTechSizeFormula { get; init; } = string.Empty;  //Баркод (Размер)

        public string Brand { get; init; } = string.Empty; //Бренд	NmID.brandName

        public string TagCustom { get; init; } = string.Empty; // Custom tag

        public string StatusCustom { get; init; } = string.Empty; // Custom status

    }
}
