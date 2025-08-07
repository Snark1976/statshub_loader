using JetBrains.Annotations;
using StatsHubLoader.Domain.Attributes;
using StatsHubLoader.Domain.Enums;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Domain.Entities.DbModels;

/// <summary>
/// Represents seller question data mapped to a database table
/// Uses attributes from StatsHubLoader.Domain for schema definition.
/// </summary>
[PublicAPI]
[TableEngine("ReplacingMergeTree(LastChangeDate)")]
public record Feedback : IDbModel
{
    [SelectKey(ComparisonOperator.Equal)]
    [OrderBy(1)]
    public Guid SellerId { get; init; } // Seller ID (Feedback.seller_id)

    public string SellerName { get; init; } = string.Empty; // Seller name (Feedback.sellerName)

    public string FeedbackId { get; init; } = string.Empty; // ID Отзыва Feedback.id
    
    public string FeedbackUserName { get; init; } = string.Empty; // Имя Feedback.userName

    public string Text { get; init; } = string.Empty; // Текст	Feedback.text
    
    [OrderBy(2)]
    public DateTime CreatedAt { get; init; } // Дата	Feedback.createdDate
    
    public string? Answer { get; init; } = string.Empty; // Ответ	Feedback.answer
    
    public bool WasViewed { get; init; } // Просмотрено ли	Feedback.wasViewed
    
    public string MatchingSize { get; init; } = string.Empty; // Подошел ли размер	Feedback.matchingSize
    
    public int ProductValuation { get; init; } // Оценка	Feedback.productValuation
    
    public string Size { get; init; } = string.Empty; // Размер	Feedback.size
    
    public string Bables { get; init; } = string.Empty; // Теги покупателя	Feedback.bables

    [OrderBy(3)]
    public int NmId { get; init; } // Article ID (NmId.nmId)

    public string VendorCode { get; init; } = string.Empty; // Vendor code (NmId.vendorCode)

    public string Brand { get; init; } = string.Empty; // Brand (NmId.brandName)
    
    public string NmIdNameFormula { get; init; } = string.Empty; // Formatted NmId and VendorCode

    public string StatusCustom { get; init; } = string.Empty; // Custom status

    public string TagCustom { get; init; } = string.Empty; // Custom tag

    public string Subject { get; init; } = string.Empty; // Subcategory (NmId.subjectName)

    public string Parent { get; init; } = string.Empty; // Category (NmId.categoryName)

    public string PhotoUri { get; init; } = string.Empty; // Photo URL (NmId.photo)
    
    public DateTime UpdatedAt { get; init; } = DateTime.Now;
}