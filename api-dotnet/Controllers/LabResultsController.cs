using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using api_dotnet.Data;
using api_dotnet.Domain;
using api_dotnet.Domain.Dtos;

namespace api_dotnet.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LabResultsController : ControllerBase
{
    private readonly CareflowDb _context;

    public LabResultsController(CareflowDb context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<LabResultWithReportDto>>> GetLabResults()
    {
        var results = await _context.LabResults
            .Include(lr => lr.Report)
            .ThenInclude(r => r.Pet)
            .AsNoTracking()
            .Select(lr => new LabResultWithReportDto
            {
                Id = lr.Id,
                LabReportId = lr.LabReportId,
                AnalyteCode = lr.AnalyteCode,
                AnalyteName = lr.AnalyteName,
                ValueNumeric = lr.ValueNumeric,
                ValueText = lr.ValueText,
                Units = lr.Units,
                RefLow = lr.RefLow,
                RefHigh = lr.RefHigh,
                Flag = lr.Flag,
                Status = DetermineStatus(lr.ValueNumeric, lr.RefLow, lr.RefHigh, lr.Flag),
                PetName = lr.Report.Pet.Name,
                TestType = lr.Report.TestType.ToString(),
                ReportedAt = lr.Report.ReportedAt
            })
            .OrderByDescending(lr => lr.ReportedAt)
            .ToListAsync();

        return Ok(results);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<LabResultWithReportDto>> GetLabResult(int id)
    {
        var result = await _context.LabResults
            .Include(lr => lr.Report)
            .ThenInclude(r => r.Pet)
            .AsNoTracking()
            .Where(lr => lr.Id == id)
            .Select(lr => new LabResultWithReportDto
            {
                Id = lr.Id,
                LabReportId = lr.LabReportId,
                AnalyteCode = lr.AnalyteCode,
                AnalyteName = lr.AnalyteName,
                ValueNumeric = lr.ValueNumeric,
                ValueText = lr.ValueText,
                Units = lr.Units,
                RefLow = lr.RefLow,
                RefHigh = lr.RefHigh,
                Flag = lr.Flag,
                Status = DetermineStatus(lr.ValueNumeric, lr.RefLow, lr.RefHigh, lr.Flag),
                PetName = lr.Report.Pet.Name,
                TestType = lr.Report.TestType.ToString(),
                ReportedAt = lr.Report.ReportedAt
            })
            .FirstOrDefaultAsync();

        if (result == null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    [HttpGet("report/{reportId}")]
    public async Task<ActionResult<IEnumerable<LabResultDto>>> GetLabResultsByReport(int reportId)
    {
        var results = await _context.LabResults
            .AsNoTracking()
            .Where(lr => lr.LabReportId == reportId)
            .Select(lr => new LabResultDto
            {
                Id = lr.Id,
                LabReportId = lr.LabReportId,
                AnalyteCode = lr.AnalyteCode,
                AnalyteName = lr.AnalyteName,
                ValueNumeric = lr.ValueNumeric,
                ValueText = lr.ValueText,
                Units = lr.Units,
                RefLow = lr.RefLow,
                RefHigh = lr.RefHigh,
                Flag = lr.Flag,
                Status = DetermineStatus(lr.ValueNumeric, lr.RefLow, lr.RefHigh, lr.Flag)
            })
            .OrderBy(lr => lr.AnalyteName)
            .ToListAsync();

        return Ok(results);
    }

    [HttpGet("abnormal")]
    public async Task<ActionResult<IEnumerable<LabResultWithReportDto>>> GetAbnormalResults()
    {
        var results = await _context.LabResults
            .Include(lr => lr.Report)
            .ThenInclude(r => r.Pet)
            .AsNoTracking()
            .Where(lr => lr.Flag != null && lr.Flag != "")
            .Select(lr => new LabResultWithReportDto
            {
                Id = lr.Id,
                LabReportId = lr.LabReportId,
                AnalyteCode = lr.AnalyteCode,
                AnalyteName = lr.AnalyteName,
                ValueNumeric = lr.ValueNumeric,
                ValueText = lr.ValueText,
                Units = lr.Units,
                RefLow = lr.RefLow,
                RefHigh = lr.RefHigh,
                Flag = lr.Flag,
                Status = DetermineStatus(lr.ValueNumeric, lr.RefLow, lr.RefHigh, lr.Flag),
                PetName = lr.Report.Pet.Name,
                TestType = lr.Report.TestType.ToString(),
                ReportedAt = lr.Report.ReportedAt
            })
            .OrderByDescending(lr => lr.ReportedAt)
            .ToListAsync();

        return Ok(results);
    }

    [HttpPost]
    public async Task<ActionResult<LabResultWithReportDto>> PostLabResult(LabResultRequest request)
    {
        var report = await _context.LabReports
            .Include(r => r.Pet)
            .FirstOrDefaultAsync(r => r.Id == request.LabReportId);
        if (report == null)
        {
            return BadRequest("Cannot add a result to a lab report that does not exist.");
        }

        var result = new LabResult { LabReportId = report.Id };
        Apply(request, result);

        _context.LabResults.Add(result);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetLabResult), new { id = result.Id }, new LabResultWithReportDto
        {
            Id = result.Id,
            LabReportId = result.LabReportId,
            AnalyteCode = result.AnalyteCode,
            AnalyteName = result.AnalyteName,
            ValueNumeric = result.ValueNumeric,
            ValueText = result.ValueText,
            Units = result.Units,
            RefLow = result.RefLow,
            RefHigh = result.RefHigh,
            Flag = result.Flag,
            Status = DetermineStatus(result.ValueNumeric, result.RefLow, result.RefHigh, result.Flag),
            PetName = report.Pet.Name,
            TestType = report.TestType.ToString(),
            ReportedAt = report.ReportedAt
        });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> PutLabResult(int id, LabResultRequest request)
    {
        var result = await _context.LabResults.FindAsync(id);
        if (result == null)
        {
            return NotFound();
        }

        if (!await _context.LabReports.AnyAsync(report => report.Id == request.LabReportId))
        {
            return BadRequest("Cannot move a result to a lab report that does not exist.");
        }

        result.LabReportId = request.LabReportId;
        Apply(request, result);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteLabResult(int id)
    {
        var result = await _context.LabResults.FindAsync(id);
        if (result == null)
        {
            return NotFound();
        }

        _context.LabResults.Remove(result);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    private static void Apply(LabResultRequest request, LabResult result)
    {
        result.AnalyteCode = request.AnalyteCode ?? "";
        result.AnalyteName = request.AnalyteName;
        result.ValueNumeric = request.ValueNumeric;
        result.ValueText = request.ValueText;
        result.Units = request.Units;
        result.RefLow = request.RefLow;
        result.RefHigh = request.RefHigh;
        result.Flag = request.Flag;
    }

    private static string DetermineStatus(decimal? value, decimal? refLow, decimal? refHigh, string? flag)
    {
        if (!string.IsNullOrEmpty(flag))
        {
            return flag switch
            {
                "H" => "High",
                "L" => "Low",
                "A" => "Abnormal",
                "C" => "Critical",
                _ => "Flagged"
            };
        }

        if (value.HasValue && refLow.HasValue && refHigh.HasValue)
        {
            if (value < refLow) return "Low";
            if (value > refHigh) return "High";
            return "Normal";
        }

        return "Unknown";
    }
}