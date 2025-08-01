using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.DTO;


public record QuestionsData(
    [property: JsonPropertyName("countUnanswered")] int CountUnanswered,
    [property: JsonPropertyName("countArchive")] int CountArchive,
    [property: JsonPropertyName("questions")] IReadOnlyList<QuestionDTO> Questions
);


public record QuestionDTO(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("createdDate")] string CreatedDate,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("answer")] object Answer,
    [property: JsonPropertyName("productDetails")] ProductDetailsDTO ProductDetails,
    [property: JsonPropertyName("wasViewed")] bool WasViewed,
    [property: JsonPropertyName("isWarned")] bool IsWarned
);

public record QuestionsDTO(
    [property: JsonPropertyName("data")] QuestionsData Data,
    [property: JsonPropertyName("error")] bool Error,
    [property: JsonPropertyName("errorText")] string ErrorText,
    [property: JsonPropertyName("additionalErrors")] object AdditionalErrors
);


