using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Transport;

[ApiController]
[Route("api/transport/accidents")]
[Authorize]
[RequireRoles("TRANSPORT_MANAGER", "ADMIN", "SUPER_ADMIN")]
public class AccidentsController : ControllerBase
{
    private readonly AppDbContext _db;
    public AccidentsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken ct)
    {
        var query = _db.Accidents.AsQueryable();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<AccidentStatus>(status, ignoreCase: true, out var st))
            query = query.Where(a => a.Status == st);
        var accidents = await query.OrderByDescending(a => a.AccidentDate).ThenByDescending(a => a.CreatedAt).ToListAsync(ct);
        return Ok(accidents.Select(ToDto));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AccidentRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.BusId, out var busId)) return BadRequest(new { message = "Bus is required." });
        var busExists = await _db.Buses.AnyAsync(b => b.Id == busId, ct);
        if (!busExists) return BadRequest(new { message = "Bus not found." });
        if (dto.AccidentDate == default) return BadRequest(new { message = "Accident date is required." });
        if (string.IsNullOrWhiteSpace(dto.Location)) return BadRequest(new { message = "Location is required." });

        Guid? driverId = null;
        if (!string.IsNullOrWhiteSpace(dto.DriverId))
        {
            if (!Guid.TryParse(dto.DriverId, out var did)) return BadRequest(new { message = "Invalid driver." });
            driverId = did;
        }

        var count = await _db.Accidents.CountAsync(ct);
        var accidentNumber = $"ACC-{DateTime.UtcNow:yyyy}-{(count + 1):D4}";
        while (await _db.Accidents.AnyAsync(a => a.AccidentNumber == accidentNumber, ct))
            accidentNumber = $"ACC-{DateTime.UtcNow:yyyy}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";

        var accident = new Accident
        {
            Id = Guid.NewGuid(),
            AccidentNumber = accidentNumber,
            BusId = busId,
            DriverId = driverId,
            AccidentDate = dto.AccidentDate,
            AccidentTime = dto.AccidentTime?.Trim(),
            Location = dto.Location.Trim(),
            Description = dto.Description?.Trim(),
            AccidentType = dto.AccidentType?.Trim(),
            InjuryInfo = dto.InjuryInfo?.Trim(),
            PropertyDamage = dto.PropertyDamage?.Trim(),
            EstimatedCost = dto.EstimatedCost,
            PoliceReport = dto.PoliceReport?.Trim(),
            EvidenceUrl = dto.EvidenceUrl?.Trim(),
            Status = AccidentStatus.REPORTED,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Accidents.Add(accident);
        await _db.SaveChangesAsync(ct);

        // Mark bus as accident damaged if it was available
        var bus = await _db.Buses.FindAsync(new object[] { busId }, ct);
        if (bus is not null && (bus.OperationalStatus ?? "AVAILABLE") == "AVAILABLE")
        {
            bus.OperationalStatus = "ACCIDENT_DAMAGED";
            bus.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        return Ok(ToDto(accident));
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] AccidentUpdateRequest dto, CancellationToken ct)
    {
        var accident = await _db.Accidents.FindAsync(new object[] { id }, ct);
        if (accident is null) return NotFound(new { message = "Accident not found." });

        if (dto.Status is not null)
        {
            if (!Enum.TryParse<AccidentStatus>(dto.Status, ignoreCase: true, out var st))
                return BadRequest(new { message = "Invalid status." });
            accident.Status = st;
        }
        if (dto.Description is not null) accident.Description = dto.Description.Trim();
        if (dto.InjuryInfo is not null) accident.InjuryInfo = string.IsNullOrWhiteSpace(dto.InjuryInfo) ? null : dto.InjuryInfo.Trim();
        if (dto.PropertyDamage is not null) accident.PropertyDamage = string.IsNullOrWhiteSpace(dto.PropertyDamage) ? null : dto.PropertyDamage.Trim();
        if (dto.EstimatedCost.HasValue) accident.EstimatedCost = dto.EstimatedCost;
        if (dto.PoliceReport is not null) accident.PoliceReport = string.IsNullOrWhiteSpace(dto.PoliceReport) ? null : dto.PoliceReport.Trim();
        if (dto.EvidenceUrl is not null) accident.EvidenceUrl = string.IsNullOrWhiteSpace(dto.EvidenceUrl) ? null : dto.EvidenceUrl.Trim();
        if (dto.InvestigationResult is not null) accident.InvestigationResult = string.IsNullOrWhiteSpace(dto.InvestigationResult) ? null : dto.InvestigationResult.Trim();
        if (dto.Resolution is not null) accident.Resolution = string.IsNullOrWhiteSpace(dto.Resolution) ? null : dto.Resolution.Trim();
        accident.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(accident));
    }

    private object ToDto(Accident a) => new
    {
        a.Id, a.AccidentNumber, a.BusId, a.DriverId, a.AccidentDate, a.AccidentTime,
        a.Location, a.Description, a.AccidentType, a.InjuryInfo, a.PropertyDamage,
        a.EstimatedCost, a.PoliceReport, a.EvidenceUrl,
        Status = a.Status.ToString(), a.InvestigationResult, a.Resolution,
        a.InvestigatorId, a.CreatedAt, a.UpdatedAt,
        bus = a.Bus != null ? new { a.Bus.Id, a.Bus.Name, a.Bus.PlateNumber, a.Bus.SideNumber } : null,
        driver = a.Driver != null ? new { a.Driver.Id, a.Driver.FullName, a.Driver.DriverNumber } : null
    };
}

public class AccidentRequest
{
    public string? BusId { get; set; }
    public string? DriverId { get; set; }
    public DateOnly AccidentDate { get; set; }
    public string? AccidentTime { get; set; }
    public string? Location { get; set; }
    public string? Description { get; set; }
    public string? AccidentType { get; set; }
    public string? InjuryInfo { get; set; }
    public string? PropertyDamage { get; set; }
    public decimal? EstimatedCost { get; set; }
    public string? PoliceReport { get; set; }
    public string? EvidenceUrl { get; set; }
}

public class AccidentUpdateRequest
{
    public string? Status { get; set; }
    public string? Description { get; set; }
    public string? InjuryInfo { get; set; }
    public string? PropertyDamage { get; set; }
    public decimal? EstimatedCost { get; set; }
    public string? PoliceReport { get; set; }
    public string? EvidenceUrl { get; set; }
    public string? InvestigationResult { get; set; }
    public string? Resolution { get; set; }
}
