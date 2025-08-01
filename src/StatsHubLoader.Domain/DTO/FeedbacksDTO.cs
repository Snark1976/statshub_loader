using System.Text.Json.Serialization;

namespace StatsHubLoader.Domain.DTO;
public record AnswerDTO(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("editable")] bool? Editable
);

public record FeedbackDataDTO(
    [property: JsonPropertyName("countUnanswered")] int? CountUnanswered,
    [property: JsonPropertyName("countArchive")] int? CountArchive,
    [property: JsonPropertyName("feedbacks")] IReadOnlyList<RootFeedbackDTO> Feedbacks
);

public record FeedbackDTO(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("pros")] string Pros,
    [property: JsonPropertyName("cons")] string Cons,
    [property: JsonPropertyName("productValuation")] int? ProductValuation,
    [property: JsonPropertyName("createdDate")] DateTime? CreatedDate,
    [property: JsonPropertyName("answer")] AnswerDTO Answer,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("productDetails")] ProductDetailsDTO ProductDetails,
    [property: JsonPropertyName("video")] VideoDTO Video,
    [property: JsonPropertyName("wasViewed")] bool? WasViewed,
    [property: JsonPropertyName("photoLinks")] IReadOnlyList<PhotoLinkDTO> PhotoLinks,
    [property: JsonPropertyName("userName")] string UserName,
    [property: JsonPropertyName("matchingSize")] string MatchingSize,
    [property: JsonPropertyName("isAbleSupplierFeedbackValuation")] bool? IsAbleSupplierFeedbackValuation,
    [property: JsonPropertyName("supplierFeedbackValuation")] int? SupplierFeedbackValuation,
    [property: JsonPropertyName("isAbleSupplierProductValuation")] bool? IsAbleSupplierProductValuation,
    [property: JsonPropertyName("supplierProductValuation")] int? SupplierProductValuation,
    [property: JsonPropertyName("isAbleReturnProductOrders")] bool? IsAbleReturnProductOrders,
    [property: JsonPropertyName("returnProductOrdersDate")] DateTime? ReturnProductOrdersDate,
    [property: JsonPropertyName("bables")] IReadOnlyList<string> Bables,
    [property: JsonPropertyName("lastOrderShkId")] long? LastOrderShkId,
    [property: JsonPropertyName("lastOrderCreatedAt")] DateTime? LastOrderCreatedAt,
    [property: JsonPropertyName("color")] string Color,
    [property: JsonPropertyName("subjectId")] int? SubjectId,
    [property: JsonPropertyName("subjectName")] string SubjectName,
    [property: JsonPropertyName("parentFeedbackId")] object ParentFeedbackId,
    [property: JsonPropertyName("childFeedbackId")] string ChildFeedbackId
);

public record PhotoLinkDTO(
    [property: JsonPropertyName("fullSize")] string FullSize,
    [property: JsonPropertyName("miniSize")] string MiniSize
);

public record ProductDetailsDTO(
    [property: JsonPropertyName("imtId")] int? ImtId,
    [property: JsonPropertyName("nmId")] int? NmId,
    [property: JsonPropertyName("productName")] string ProductName,
    [property: JsonPropertyName("supplierArticle")] string SupplierArticle,
    [property: JsonPropertyName("supplierName")] string SupplierName,
    [property: JsonPropertyName("brandName")] string BrandName,
    [property: JsonPropertyName("size")] string? Size
);

public record RootFeedbackDTO(
    [property: JsonPropertyName("data")] FeedbackDataDTO Data,
    [property: JsonPropertyName("error")] bool? Error,
    [property: JsonPropertyName("errorText")] string ErrorText,
    [property: JsonPropertyName("additionalErrors")] object AdditionalErrors
);

public record VideoDTO(
    [property: JsonPropertyName("previewImage")] string PreviewImage,
    [property: JsonPropertyName("link")] string Link,
    [property: JsonPropertyName("durationSec")] int? DurationSec
);

