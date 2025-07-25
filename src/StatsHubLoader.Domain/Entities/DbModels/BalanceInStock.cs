using JetBrains.Annotations;

namespace StatsHubLoader.Domain.Entities.DbModels;

[PublicAPI]
public record BalanceInStock(
    Guid SellerId,              // ACCESS_ACCESS_ACCESS -- Stock.seller_id
    string SellerName,          // Селлер -- Stock.sellerName
    int NmId,                   // Артикул -- NmID.nmId
    string Warehouse,           // Склад -- Stock.warehouseName_id
    string Barcode,             // Баркод -- Stock.barcode
    int Quantity,               // Остатки, доступные к продаже -- Stock.quantity
    int InWayToClient,          // В пути к клиенту -- Stock.inWayToClient
    int InWayFromClient,        // В пути от клиента -- Stock.inWayFromClient
    int QuantityFull,           // Остатки всего -- Stock.quantityFull
    string TechSize,            // Размер -- Stock.techSizeName
    string VendorCode,          // Имя артикула -- NmID.vendorCode
    string Brand,               // Бренд -- NmID.brandName
    string Subject,             // Подкатегория -- NmID.subjectName
    string PhotoUri,            // Фото -- NmID.photo
    string Parent,              // Категория -- NmID.categoryName
    string NmIdNameFormula,     // $"{NmId} ({VendorCode})"
    string BarcodeSizeFormula,  // $"{Barcode} ({TechSize})" 
    string StatusCustom,        // Статус -- кастом
    string TagCustom            // Тег -- кастом
    );