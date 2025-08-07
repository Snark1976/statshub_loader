using JetBrains.Annotations;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Domain.Entities.DbModels;

[PublicAPI]
[TableEngine("ReplacingMergeTree(UpdatedAt)")]
public record AdStat : IDbModel
{
    [OrderBy(1)]
    [SelectKey(ComparisonOperator.Equal)]
    [DeleteKey(ComparisonOperator.Equal)]
    public Guid SellerId { get; init; } // ACCESS_ACCESS_ACCESS	SQL.seller_id
    
    public string SellerName { get; init; } = string.Empty; // Селлер	SQL.sellerName
    
    [OrderBy(3)]
    [SelectKey(ComparisonOperator.Equal)]
    [DeleteKey(ComparisonOperator.Equal)]
    public int AdId { get; init; } // ID Кампании	SQL.advert_id
    
    [OrderBy(2)]
    [SelectKey(ComparisonOperator.More)]
    [DeleteKey(ComparisonOperator.Equal)]
    public DateTime Date { get; init; } // Дата	SQL.date
    
    public string AdName { get; init; } = string.Empty; // Кампания	SQL.advert_name
    
    public int Status { get; init; } // Статус кампании	SQL.status
    
    public int Type { get; init; } // Тип кампании	SQL.campaign_type
    
    public int Views { get; init; } // Просмотры	SQL.views
    
    public int Clicks { get; init; } // Клики	SQL.clicks
    
    public int Orders { get; init; } // Заказы	SQL.orders
    
    public int Atbs { get; init; } // Добавлений в корзину	SQL.atbs
    
    public int SumPrice { get; init; } // Сумма заказов	SQL.sum_price
    
    [ClickHouseColumn("Decimal(18, 2)")]
    public decimal Sum { get; init; } // Расходы (Статистика)	SQL.sum
    
    [DeleteKey(ComparisonOperator.Equal)]
    [OrderBy(4)]
    public int NmId { get; init; } // Артикул	NmId.nmId
    
    public string StatusCustom { get; init; } = string.Empty; // Custom status

    public string TagCustom { get; init; } = string.Empty; // Custom tag
    
    public string VendorCode { get; init; } = string.Empty; // Vendor code (NmId.vendorCode)
    
    public string Brand { get; init; } = string.Empty; // Brand (NmId.brandName)
    
    public string Subject { get; init; } = string.Empty; // Subcategory (NmId.subjectName)

    public string Parent { get; init; } = string.Empty; // Category (NmId.categoryName)
    
    public string PhotoUri { get; init; } = string.Empty; // Photo URL (NmId.photo)
    
    public string NmIdNameFormula { get; init; } = string.Empty; // Formatted NmId and VendorCode
    
    public string NmIdUriFormula { get; init; } = string.Empty; // Артикул (URL)	Формула
    
    public string AdIdAdNameFormula { get; init; } = string.Empty; // ID Кампании (Кампания)	Формула
    
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;
}