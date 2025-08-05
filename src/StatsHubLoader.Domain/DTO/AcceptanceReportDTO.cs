using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.DTO
{
    public record AcceptanceReportDTO(
        [property: JsonPropertyName("count")] int Count,
        [property: JsonPropertyName("giCreateDate")] string GiCreateDate,
        [property: JsonPropertyName("incomeId")] int IncomeId,
        [property: JsonPropertyName("nmID")] int NmID,
        [property: JsonPropertyName("shkCreateDate")] string ShkCreateDate,
        [property: JsonPropertyName("subjectName")] string SubjectName,
        [property: JsonPropertyName("total")] double Total
    );

}
