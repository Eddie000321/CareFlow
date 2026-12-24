using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using api_dotnet.Data;
using api_dotnet.Domain;
using api_dotnet.Domain.Dtos;

namespace api_dotnet.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OwnersController : ControllerBase
{
    private readonly CareflowDb _context;

    public OwnersController(CareflowDb context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Owner>>> GetOwners()
    {
        var owners = await _context.Owners
            .AsNoTracking()
            .OrderBy(o => o.Name)
            .ToListAsync();

        return Ok(owners);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OwnerDetailDto>> GetOwner(int id)
    {
        var owner = await _context.Owners
            .Include(o => o.Pets)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id);

        if (owner is null)
        {
            return NotFound();
        }

        return Ok(new OwnerDetailDto
        {
            Id = owner.Id,
            Name = owner.Name,
            Phone = owner.Phone,
            Email = owner.Email,
            OwnerAddress = owner.OwnerAddress,
            Pets = owner.Pets
                .OrderBy(p => p.Name)
                .Select(p => new OwnerPetDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Species = p.Species,
                    Breed = p.Breed,
                    BirthDate = p.BirthDate
                })
                .ToList()
        });
    }

    [HttpPost]
    public async Task<ActionResult<Owner>> PostOwner(OwnerRequest request)
    {
        var owner = new Owner
        {
            Name = request.Name,
            Phone = request.Phone,
            Email = request.Email,
            OwnerAddress = request.OwnerAddress
        };

        _context.Owners.Add(owner);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetOwner), new { id = owner.Id }, owner);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> PutOwner(int id, OwnerRequest request)
    {
        var owner = await _context.Owners.FindAsync(id);
        if (owner is null)
        {
            return NotFound();
        }

        owner.Name = request.Name;
        owner.Phone = request.Phone;
        owner.Email = request.Email;
        owner.OwnerAddress = request.OwnerAddress;
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteOwner(int id)
    {
        var owner = await _context.Owners
            .Include(o => o.Pets)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (owner is null)
        {
            return NotFound();
        }

        if (owner.Pets.Count > 0)
        {
            return BadRequest("Cannot delete an owner with existing pets. Reassign or archive pets first.");
        }

        _context.Owners.Remove(owner);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}
