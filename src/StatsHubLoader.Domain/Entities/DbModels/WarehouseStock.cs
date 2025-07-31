using JetBrains.Annotations;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Domain.Entities.DbModels;

/// <summary>
/// Represents stock data for a seller's warehouse, mapped to a database table.
/// Uses attributes from StatsHubLoader.Domain for schema definition.
/// </summary>
[PublicAPI]
[TableName("WarehouseStock")]
[TableEngine("MergeTree")]
public record WarehouseStock : IDbModel
{
    [ClickHouseColumn("UUID")]
    [OrderBy(1)]
    [DeleteKey(ComparisonOperator.Equal)]
    public Guid SellerId { get; init; } // Seller ID (Stock.seller_id)

    [ClickHouseColumn("String")]
    public string SellerName { get; init; } = string.Empty; // Seller name (Stock.sellerName)

    [OrderBy(2)]
    public int NmId { get; init; } // Article ID (NmID.nmId)

    public string Warehouse { get; init; } = string.Empty; // Warehouse name (Stock.warehouseName_id)

    public string Barcode { get; init; } = string.Empty; // Barcode (Stock.barcode)

    public int Quantity { get; init; } // Available stock (Stock.quantity)

    public int InWayToClient { get; init; } // In transit to client (Stock.inWayToClient)

    public int InWayFromClient { get; init; } // In transit from client (Stock.inWayFromClient)

    public int QuantityFull { get; init; } // Total stock (Stock.quantityFull)

    public string TechSize { get; init; } = string.Empty; // Size (Stock.techSizeName)

    public string VendorCode { get; init; } = string.Empty; // Vendor code (NmID.vendorCode)

    public string Brand { get; init; } = string.Empty; // Brand (NmID.brandName)

    public string Subject { get; init; } = string.Empty; // Subcategory (NmID.subjectName)

    public string PhotoUri { get; init; } = string.Empty; // Photo URL (NmID.photo)

    public string Parent { get; init; } = string.Empty; // Category (NmID.categoryName)

    public string NmIdNameFormula { get; init; } = string.Empty; // Formatted NmId and VendorCode

    public string BarcodeSizeFormula { get; init; } = string.Empty; // Formatted Barcode and TechSize

    public string StatusCustom { get; init; } = string.Empty; // Custom status

    public string TagCustom { get; init; } = string.Empty; // Custom tag
}