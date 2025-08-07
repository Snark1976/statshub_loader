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
public record Question : IDbModel
{
    [SelectKey(ComparisonOperator.Equal)]
    [OrderBy(1)]
    public Guid SellerId { get; init; } // Seller ID (Question.seller_id)

    public string SellerName { get; init; } = string.Empty; // Seller name (Question.sellerName)

    public string QuestionId { get; init; } = string.Empty; // ID Вопроса	Question.id

    public string Text { get; init; } = string.Empty; // Текст	Question.text
    
    [OrderBy(2)]
    public DateTime CreatedAt { get; init; } // Дата	Question.createdDate
    
    public string? Answer { get; init; } = string.Empty;// Ответ	Question.answer
    
    public bool WasViewed { get; init; } // Просмотрено ли	Question.wasViewed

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
}