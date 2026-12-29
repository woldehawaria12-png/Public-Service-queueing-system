using BusQueue.Api.Admin;
using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.OrgHead;

[ApiController]
[Route("api/orghead/buses")]
[Authorize]
[RequireRoles("ORG_HEAD", "ADMIN")]
public class OrgHeadBusesController : ControllerBase
{
    private readonly AppDbContext _db;
    public OrgHeadBusesController(AppDbContext db) => _db = db;

    private AuthUser? AuthUser => CurrentUser.From(HttpContext);
    private bool IsSuperAdmin => AuthUser?.Role == "SUPER_ADMIN";

    [HttpGet]
    public async Task<IActionResult> ListBuses(CancellationToken ct)
    {
        if (IsSuperAdmin) return Forbid();
        var buses = await _db.Buses.OrderBy(b => b.SideNumber).ToListAsync(ct);
        return Ok(buses);
    }

    [HttpGet("drivers")]
    public async Task<IActionResult> ListDrivers(CancellationToken ct)
    {
        if (IsSuperAdmin) return Forbid();
        var drivers = await _db.Drivers
            .Where(d => d.Status == DriverStatus.ACTIVE || d.Status == DriverStatus.ON_DUTY)
            .OrderBy(d => d.FullName)
            .Select(d => new { d.Id, d.FullName, d.Phone, d.DriverNumber })
            .ToListAsync(ct);
        return Ok(drivers);
    }

    [HttpPost]
    public async Task<IActionResult> CreateBus([FromBody] CreateBusRequest dto, CancellationToken ct)
    {
        if (IsSuperAdmin) return Forbid();
        if (!Enum.TryParse<BusType>(dto.BusType, ignoreCase: true, out var busType))
            busType = BusType.STANDARD;
        var bus = new Bus
        {
            Id = Guid.NewGuid(),
            Name = dto.Name.Trim(),
            SideNumber = dto.SideNumber.Trim(),
            PlateNumber = dto.PlateNumber.Trim(),
            BusType = busType,
            Direction = string.IsNullOrWhiteSpace(dto.Direction) ? null : dto.Direction.Trim().ToUpperInvariant(),
            Route = dto.Route.Trim(),
            Capacity = dto.Capacity,
            DriverFullName = dto.DriverFullName?.Trim(),
            DriverPhone = dto.DriverPhone?.Trim(),
            Active = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Buses.Add(bus);
        await _db.SaveChangesAsync(ct);
        return Ok(bus);
    }

    [HttpPatch("{id}")]
    public async Task<IActionResult> UpdateBus(Guid id, [FromBody] UpdateBusRequest dto, CancellationToken ct)
    {
        if (IsSuperAdmin) return Forbid();
        var bus = await _db.Buses.FindAsync(new object[] { id }, ct);
        if (bus is null) return NotFound(new { message = "Bus not found." });
        if (dto.Name is not null) bus.Name = dto.Name.Trim();
        if (dto.SideNumber is not null) bus.SideNumber = dto.SideNumber.Trim();
        if (dto.PlateNumber is not null) bus.PlateNumber = dto.PlateNumber.Trim();
        if (dto.BusType is not null && Enum.TryParse<BusType>(dto.BusType, ignoreCase: true, out var bt)) bus.BusType = bt;
        if (dto.Direction is not null) bus.Direction = string.IsNullOrWhiteSpace(dto.Direction) ? null : dto.Direction.Trim().ToUpperInvariant();
        if (dto.Route is not null) bus.Route = dto.Route.Trim();
        if (dto.Capacity.HasValue) bus.Capacity = dto.Capacity.Value;
        if (dto.DriverFullName is not null) bus.DriverFullName = string.IsNullOrWhiteSpace(dto.DriverFullName) ? null : dto.DriverFullName.Trim();
        if (dto.DriverPhone is not null) bus.DriverPhone = string.IsNullOrWhiteSpace(dto.DriverPhone) ? null : dto.DriverPhone.Trim();
        if (dto.Active.HasValue) bus.Active = dto.Active.Value;
        bus.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(bus);
    }
}
