using System.Text.Json.Serialization;

namespace StatsHubLoader.Domain.DTO;


public record SubjectsPageDto(
    [property: JsonPropertyName("data")] IReadOnlyList<SubjectDto> Subjects,
    [property: JsonPropertyName("error")] bool Error,
    [property: JsonPropertyName("errorText")] string ErrorText,
    [property: JsonPropertyName("additionalErrors")] object AdditionalErrors
);

public record SubjectDto(
    [property: JsonPropertyName("subjectID")] int SubjectId,
    [property: JsonPropertyName("parentID")] int ParentId,
    [property: JsonPropertyName("subjectName")] string SubjectName,
    [property: JsonPropertyName("parentName")] string ParentName
);
