using System.ComponentModel.DataAnnotations;

namespace api_dotnet.Domain.Dtos;

public sealed class LabResultRequest
{
    [Range(1, int.MaxValue)]
    public int LabReportId { get; init; }

    [MaxLength(64)]
    public string? AnalyteCode { get; init; }

    [Required]
    [MaxLength(128)]
    public string AnalyteName { get; init; } = string.Empty;

    public decimal? ValueNumeric { get; init; }
    public string? ValueText { get; init; }

    [MaxLength(32)]
    public string? Units { get; init; }

    public decimal? RefLow { get; init; }
    public decimal? RefHigh { get; init; }

    [MaxLength(8)]
    public string? Flag { get; init; }
}
