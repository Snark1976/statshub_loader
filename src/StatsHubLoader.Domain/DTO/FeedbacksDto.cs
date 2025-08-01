using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record AnswerDto(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("editable")] bool? Editable
);

[PublicAPI]
public record FeedbackDataDto(
    [property: JsonPropertyName("countUnanswered")] int? CountUnanswered,
    [property: JsonPropertyName("countArchive")] int? CountArchive,
    [property: JsonPropertyName("feedbacks")] IReadOnlyList<FeedbackDto> Feedbacks
);

[PublicAPI]
public record FeedbackDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("pros")] string Pros,
    [property: JsonPropertyName("cons")] string Cons,
    [property: JsonPropertyName("productValuation")] int? ProductValuation,
    [property: JsonPropertyName("createdDate")] DateTime? CreatedDate,
    [property: JsonPropertyName("answer")] AnswerDto Answer,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("productDetails")] ProductDetailsDto ProductDetails,
    [property: JsonPropertyName("video")] VideoDto Video,
    [property: JsonPropertyName("wasViewed")] bool? WasViewed,
    [property: JsonPropertyName("photoLinks")] IReadOnlyList<PhotoLinkDto> PhotoLinks,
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

[PublicAPI]
public record PhotoLinkDto(
    [property: JsonPropertyName("fullSize")] string FullSize,
    [property: JsonPropertyName("miniSize")] string MiniSize
);

[PublicAPI]
public record ProductDetailsDto(
    [property: JsonPropertyName("imtId")] int? ImtId,
    [property: JsonPropertyName("nmId")] int? NmId,
    [property: JsonPropertyName("productName")] string ProductName,
    [property: JsonPropertyName("supplierArticle")] string SupplierArticle,
    [property: JsonPropertyName("supplierName")] string SupplierName,
    [property: JsonPropertyName("brandName")] string BrandName,
    [property: JsonPropertyName("size")] string? Size
);

[PublicAPI]
public record RootFeedbackDto(
    [property: JsonPropertyName("data")] FeedbackDataDto Data,
    [property: JsonPropertyName("error")] bool? Error,
    [property: JsonPropertyName("errorText")] string ErrorText,
    [property: JsonPropertyName("additionalErrors")] object AdditionalErrors
);

[PublicAPI]
public abstract record VideoDto(
    [property: JsonPropertyName("previewImage")] string PreviewImage,
    [property: JsonPropertyName("link")] string Link,
    [property: JsonPropertyName("durationSec")] int? DurationSec
);

