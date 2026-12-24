using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace api_dotnet.Domain.Dtos;

public sealed class LabReportRequest
{
    [Range(1, int.MaxValue)]
    public int PetId { get; init; }

    // Accepts the name that the read endpoints return ("CBC") as well as the number.
    [EnumDataType(typeof(LabTestType))]
    [JsonConverter(typeof(JsonStringEnumConverter<LabTestType>))]
    public LabTestType TestType { get; init; } = LabTestType.Unknown;

    // Omitted dates: "now" for a new report, unchanged for an existing one.
    public DateTimeOffset? CollectedAt { get; init; }
    public DateTimeOffset? ReportedAt { get; init; }

    [MaxLength(128)]
    public string? LabName { get; init; }

    [MaxLength(32)]
    public string? Status { get; init; }
}
