using System.ComponentModel.DataAnnotations;

namespace api_dotnet.Domain.Dtos;

public sealed class ClinicalNoteRequest
{
    [Range(1, int.MaxValue)]
    public int PetId { get; init; }

    // Omitted: "now" for a new note, unchanged for an existing one.
    public DateTimeOffset? RecordedAt { get; init; }

    [MaxLength(100)]
    public string? Author { get; init; }

    [Required]
    [MaxLength(4000)]
    public string Content { get; init; } = string.Empty;
}
