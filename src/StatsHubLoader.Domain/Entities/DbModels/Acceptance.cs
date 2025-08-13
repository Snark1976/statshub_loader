using JetBrains.Annotations;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Domain.Entities.DbModels;

[PublicAPI]
[TableEngine("ReplacingMergeTree(UpdatedAt)")]
public record Acceptance : IDbModel
{
    [OrderBy(1)]
    [SelectKey(ComparisonOperator.Equal)]
    public Guid SellerId { get; init; } // Seller ID (Stock.seller_id)

    public string SellerName { get; init; } = string.Empty; // Seller name (Stock.sellerName)

    [OrderBy(2)]
    public int NmId { get; init; } // Article ID (NmId.nmId)

    public int Count { get; init; } // Кол-во товара	AcceptanceReport.count
    
    public DateOnly CreateDate { get; init; } // Дата создания поставки	AcceptanceReport.giCreateDate
    
    public int IncomeId { get; init; }// ID Поставки	AcceptanceReport.incomeId
    
    [OrderBy(3)]
    [SelectKey(ComparisonOperator.MoreOrEqual)]
    public DateOnly AcceptanceDate { get; init; } // Дата	AcceptanceReport.shkCreateDate
    
    [ClickHouseColumn("Decimal(18, 2)")]
    public decimal Total { get; init; } // Суммарная стоимость приёмки	AcceptanceReport.total

    public string VendorCode { get; init; } = string.Empty; // Vendor code (NmId.vendorCode)

    public string Brand { get; init; } = string.Empty; // Brand (NmId.brandName)

    public string Subject { get; init; } = string.Empty; // Subcategory (NmId.subjectName)

    public string PhotoUri { get; init; } = string.Empty; // Photo URL (NmId.photo)

    public string Parent { get; init; } = string.Empty; // Category (NmId.categoryName)

    public string NmIdNameFormula { get; init; } = string.Empty; // Formatted NmId and VendorCode

    public string StatusCustom { get; init; } = string.Empty; // Custom status

    public string TagCustom { get; init; } = string.Empty; // Custom tag
    
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;
}