using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.DTO;

[PublicAPI]
public record QuestionsDataDto(
    [property: JsonPropertyName("countUnanswered")]
    int CountUnanswered,
    [property: JsonPropertyName("countArchive")]
    int CountArchive,
    [property: JsonPropertyName("questions")]
    IReadOnlyList<QuestionDto> Questions
);

[PublicAPI]
public record QuestionDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("createdDate")]
    DateTime CreatedDate,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("answer")] AnswerToQuestionDto? Answer,
    [property: JsonPropertyName("productDetails")]
    ProductDetailsDto ProductDetails,
    [property: JsonPropertyName("wasViewed")]
    bool WasViewed,
    [property: JsonPropertyName("isWarned")]
    bool IsWarned
);

[PublicAPI]
public record QuestionsDto(
    [property: JsonPropertyName("data")] QuestionsDataDto DataDto,
    [property: JsonPropertyName("error")] bool Error,
    [property: JsonPropertyName("errorText")]
    string ErrorText,
    [property: JsonPropertyName("additionalErrors")]
    object AdditionalErrors
);

[PublicAPI]
public record AnswerToQuestionDto(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("createDate")]
    DateTime CreateDate,
    [property: JsonPropertyName("editable")]
    bool Editable
);