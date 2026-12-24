namespace api_dotnet.Domain.Dtos;

public sealed class OwnerDetailDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public Owner.Address OwnerAddress { get; set; } = new();
    public List<OwnerPetDto> Pets { get; set; } = [];
}

// A pet as listed under its owner. It leaves out the owner, which would loop back.
public sealed class OwnerPetDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Species { get; set; } = "";
    public string? Breed { get; set; }
    public DateTime BirthDate { get; set; }
}
