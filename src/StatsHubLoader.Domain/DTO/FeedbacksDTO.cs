using System.Text.Json.Serialization;

namespace StatsHubLoader.Domain.DTO;
public record Answer(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("editable")] bool? Editable
);

public record FeedbackData(
    [property: JsonPropertyName("countUnanswered")] int? CountUnanswered,
    [property: JsonPropertyName("countArchive")] int? CountArchive,
    [property: JsonPropertyName("feedbacks")] IReadOnlyList<Feedback> Feedbacks
);

public record Feedback(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("pros")] string Pros,
    [property: JsonPropertyName("cons")] string Cons,
    [property: JsonPropertyName("productValuation")] int? ProductValuation,
    [property: JsonPropertyName("createdDate")] DateTime? CreatedDate,
    [property: JsonPropertyName("answer")] Answer Answer,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("productDetails")] ProductDetails ProductDetails,
    [property: JsonPropertyName("video")] Video Video,
    [property: JsonPropertyName("wasViewed")] bool? WasViewed,
    [property: JsonPropertyName("photoLinks")] IReadOnlyList<PhotoLink> PhotoLinks,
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

public record PhotoLink(
    [property: JsonPropertyName("fullSize")] string FullSize,
    [property: JsonPropertyName("miniSize")] string MiniSize
);

public record ProductDetails(
    [property: JsonPropertyName("imtId")] int? ImtId,
    [property: JsonPropertyName("nmId")] int? NmId,
    [property: JsonPropertyName("productName")] string ProductName,
    [property: JsonPropertyName("supplierArticle")] string SupplierArticle,
    [property: JsonPropertyName("supplierName")] string SupplierName,
    [property: JsonPropertyName("brandName")] string BrandName,
    [property: JsonPropertyName("size")] string? Size
);

public record FeedbackDTO(
    [property: JsonPropertyName("data")] FeedbackData Data,
    [property: JsonPropertyName("error")] bool? Error,
    [property: JsonPropertyName("errorText")] string ErrorText,
    [property: JsonPropertyName("additionalErrors")] object AdditionalErrors
);

public record Video(
    [property: JsonPropertyName("previewImage")] string PreviewImage,
    [property: JsonPropertyName("link")] string Link,
    [property: JsonPropertyName("durationSec")] int? DurationSec
);

