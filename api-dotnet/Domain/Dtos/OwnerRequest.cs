using System.ComponentModel.DataAnnotations;

namespace api_dotnet.Domain.Dtos;

public sealed class OwnerRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Phone { get; init; } = string.Empty;

    [MaxLength(254)]
    public string? Email { get; init; }

    public Owner.Address OwnerAddress { get; init; } = new();
}
