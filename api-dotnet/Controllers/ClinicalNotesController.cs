using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using api_dotnet.Data;
using api_dotnet.Domain;
using api_dotnet.Domain.Dtos;

namespace api_dotnet.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ClinicalNotesController : ControllerBase
{
    private readonly CareflowDb _context;

    public ClinicalNotesController(CareflowDb context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ClinicalNoteDto>>> GetClinicalNotes()
    {
        var notes = await _context.ClinicalNotes
            .Include(cn => cn.Pet)
            .AsNoTracking()
            .Select(cn => new ClinicalNoteDto
            {
                Id = cn.Id,
                PetId = cn.PetId,
                PetName = cn.Pet.Name,
                RecordedAt = cn.RecordedAt,
                Author = cn.Author,
                Content = cn.Content
            })
            .OrderByDescending(cn => cn.RecordedAt)
            .ToListAsync();

        return Ok(notes);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ClinicalNoteDto>> GetClinicalNote(int id)
    {
        var note = await _context.ClinicalNotes
            .Include(cn => cn.Pet)
            .AsNoTracking()
            .Where(cn => cn.Id == id)
            .Select(cn => new ClinicalNoteDto
            {
                Id = cn.Id,
                PetId = cn.PetId,
                PetName = cn.Pet.Name,
                RecordedAt = cn.RecordedAt,
                Author = cn.Author,
                Content = cn.Content
            })
            .FirstOrDefaultAsync();

        if (note == null)
        {
            return NotFound();
        }

        return Ok(note);
    }

    [HttpGet("pet/{petId}")]
    public async Task<ActionResult<IEnumerable<ClinicalNoteDto>>> GetClinicalNotesByPet(int petId)
    {
        var notes = await _context.ClinicalNotes
            .Include(cn => cn.Pet)
            .AsNoTracking()
            .Where(cn => cn.PetId == petId)
            .Select(cn => new ClinicalNoteDto
            {
                Id = cn.Id,
                PetId = cn.PetId,
                PetName = cn.Pet.Name,
                RecordedAt = cn.RecordedAt,
                Author = cn.Author,
                Content = cn.Content
            })
            .OrderByDescending(cn => cn.RecordedAt)
            .ToListAsync();

        return Ok(notes);
    }

    [HttpPost]
    public async Task<ActionResult<ClinicalNoteDto>> PostClinicalNote(ClinicalNoteRequest request)
    {
        var pet = await _context.Pets.FindAsync(request.PetId);
        if (pet == null)
        {
            return BadRequest("Cannot create a clinical note for a pet that does not exist.");
        }

        var note = new ClinicalNote
        {
            PetId = pet.Id,
            // PostgreSQL's timestamptz columns only accept UTC values.
            RecordedAt = request.RecordedAt?.ToUniversalTime() ?? DateTimeOffset.UtcNow,
            Author = request.Author,
            Content = request.Content
        };

        _context.ClinicalNotes.Add(note);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetClinicalNote), new { id = note.Id }, new ClinicalNoteDto
        {
            Id = note.Id,
            PetId = note.PetId,
            PetName = pet.Name,
            RecordedAt = note.RecordedAt,
            Author = note.Author,
            Content = note.Content
        });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> PutClinicalNote(int id, ClinicalNoteRequest request)
    {
        var note = await _context.ClinicalNotes.FindAsync(id);
        if (note == null)
        {
            return NotFound();
        }

        if (!await _context.Pets.AnyAsync(pet => pet.Id == request.PetId))
        {
            return BadRequest("Cannot move a clinical note to a pet that does not exist.");
        }

        note.PetId = request.PetId;
        note.RecordedAt = request.RecordedAt?.ToUniversalTime() ?? note.RecordedAt;
        note.Author = request.Author;
        note.Content = request.Content;
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteClinicalNote(int id)
    {
        var note = await _context.ClinicalNotes.FindAsync(id);
        if (note == null)
        {
            return NotFound();
        }

        _context.ClinicalNotes.Remove(note);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}
