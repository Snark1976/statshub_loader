using System.Text.Json;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

// ReSharper disable InconsistentNaming

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record CardDto(
    [property: JsonPropertyName("nmID")] int NmId,
    [property: JsonPropertyName("imtID")] int ImtId,
    [property: JsonPropertyName("nmUUID")] string NmUuid,
    [property: JsonPropertyName("subjectID")]
    int SubjectId,
    [property: JsonPropertyName("subjectName")]
    string SubjectName,
    [property: JsonPropertyName("vendorCode")]
    string VendorCode,
    [property: JsonPropertyName("brand")] string Brand,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")]
    string Description,
    [property: JsonPropertyName("needKiz")]
    bool NeedKiz,
    [property: JsonPropertyName("photos")] IReadOnlyList<PhotoDto> Photos,
    [property: JsonPropertyName("dimensions")]
    DimensionsDto DimensionsDto,
    [property: JsonPropertyName("characteristics")]
    IReadOnlyList<CharacteristicDto> Characteristics,
    [property: JsonPropertyName("sizes")] IReadOnlyList<SizeDto> Sizes,
    [property: JsonPropertyName("createdAt")]
    DateTime CreatedAt,
    [property: JsonPropertyName("updatedAt")]
    DateTime UpdatedAt
);

[PublicAPI]
public record CharacteristicDto(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("value")] JsonElement Value
);

[PublicAPI]
public record CursorDto(
    [property: JsonPropertyName("updatedAt")]
    string UpdatedAt,
    [property: JsonPropertyName("nmID")] int NmID,
    [property: JsonPropertyName("total")] int Total
);

[PublicAPI]
public record DimensionsDto(
    [property: JsonPropertyName("width")] int Width,
    [property: JsonPropertyName("height")] int Height,
    [property: JsonPropertyName("length")] int Length,
    [property: JsonPropertyName("weightBrutto")]
    float WeightBrutto,
    [property: JsonPropertyName("isValid")]
    bool IsValid
);

[PublicAPI]
public record PhotoDto(
    [property: JsonPropertyName("big")] string Big,
    [property: JsonPropertyName("c246x328")]
    string C246x328,
    [property: JsonPropertyName("c516x688")]
    string C516x688,
    [property: JsonPropertyName("hq")] string Hq,
    [property: JsonPropertyName("square")] string Square,
    [property: JsonPropertyName("tm")] string Tm
);

[PublicAPI]
public record PageWithCardsDto(
    [property: JsonPropertyName("cards")] IReadOnlyList<CardDto> Cards,
    [property: JsonPropertyName("cursor")] CursorDto CursorDto
);

[PublicAPI]
public record SizeDto(
    [property: JsonPropertyName("chrtID")] int ChrtID,
    [property: JsonPropertyName("techSize")]
    string TechSize,
    [property: JsonPropertyName("wbSize")] string WbSize,
    [property: JsonPropertyName("skus")] IReadOnlyList<string> Skus
);