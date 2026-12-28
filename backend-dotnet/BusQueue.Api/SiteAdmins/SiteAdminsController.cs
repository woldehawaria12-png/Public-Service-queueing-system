using System.ComponentModel.DataAnnotations;
using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.SiteAdmins;

[ApiController]
[Route("api/site-admins")]
[Authorize]
[RequireRoles("SUPER_ADMIN")]
public class SiteAdminsController : ControllerBase
{
    private readonly AppDbContext _db;
    public SiteAdminsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var rows = await _db.Users
            .Where(u => u.Role == UserRole.SITE_ADMIN)
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Phone,
                u.Organization,
                Status = u.Status.ToString(),
                u.AssignedBusId,
                BusName = u.AssignedBusId != null ? _db.Buses.Where(b => b.Id == u.AssignedBusId).Select(b => b.Name).FirstOrDefault() : null,
                BusSideNumber = u.AssignedBusId != null ? _db.Buses.Where(b => b.Id == u.AssignedBusId).Select(b => b.SideNumber).FirstOrDefault() : null,
                u.CreatedAt
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateSiteAdminRequest dto, CancellationToken ct)
    {
        var fullName = dto.FullName?.Trim() ?? "";
        var phone = dto.Phone?.Trim() ?? "";
        var password = dto.Password ?? "";
        if (fullName.Length == 0 || phone.Length == 0 || password.Length < 8)
            return BadRequest(new { message = "Full name, phone and password (min 8 chars) are required." });
        if (!Guid.TryParse(dto.BusId, out var busId))
            return BadRequest(new { message = "A valid bus must be selected." });

        var bus = await _db.Buses.FindAsync(new object[] { busId }, ct);
        if (bus is null) return NotFound(new { message = "Bus not found." });
        if (await _db.Users.AnyAsync(u => u.Phone == phone, ct))
            return Conflict(new { message = "An account with this phone number already exists." });

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = fullName,
            Phone = phone,
            Organization = string.IsNullOrWhiteSpace(dto.Organization) ? "ፐብሊክ ሰርቪስ ትራንስፖርት አገልግሎት" : dto.Organization.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, 10),
            Role = UserRole.SITE_ADMIN,
            Status = UserStatus.ACTIVE,
            AssignedBusId = busId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            user.Id,
            user.FullName,
            user.Phone,
            Status = user.Status.ToString(),
            user.AssignedBusId,
            BusName = bus.Name,
            BusSideNumber = bus.SideNumber,
            user.CreatedAt
        });
    }

    [HttpGet("{id:guid}/passengers")]
    public async Task<IActionResult> Passengers(Guid id, CancellationToken ct)
    {
        var admin = await _db.Users.FindAsync(new object[] { id }, ct);
        if (admin is null || admin.Role != UserRole.SITE_ADMIN) return NotFound(new { message = "Site admin not found." });

        var passengers = await _db.Users
            .Where(u => u.Role == UserRole.PASSENGER && u.AssignedSiteAdminId == id)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName, u.Phone, u.Organization, Status = u.Status.ToString(), u.CreatedAt })
            .ToListAsync(ct);

        var ids = passengers.Select(p => p.Id).ToList();
        var latestQueues = await _db.Queues
            .Where(q => ids.Contains(q.PassengerId))
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new { q.PassengerId, q.BusId, BusName = q.Bus!.Name, BusSide = q.Bus.SideNumber })
            .ToListAsync(ct);
        var busByPassenger = latestQueues
            .GroupBy(q => q.PassengerId)
            .ToDictionary(g => g.Key, g => g.First());

        var rows = passengers.Select(p => new
        {
            p.Id,
            p.FullName,
            p.Phone,
            p.Organization,
            p.Status,
            p.CreatedAt,
            BusId = busByPassenger.TryGetValue(p.Id, out var bq) ? bq.BusId : (Guid?)null,
            BusName = busByPassenger.TryGetValue(p.Id, out var bq2) ? bq2.BusName : null,
            BusSideNumber = busByPassenger.TryGetValue(p.Id, out var bq3) ? bq3.BusSide : null
        });
        return Ok(rows);
    }

    [HttpPatch("{id:guid}/passengers/{passengerId:guid}")]
    public async Task<IActionResult> ReassignPassenger(Guid id, Guid passengerId, [FromBody] ReassignPassengerRequest dto, CancellationToken ct)
    {
        var admin = await _db.Users.FindAsync(new object[] { id }, ct);
        if (admin is null || admin.Role != UserRole.SITE_ADMIN) return NotFound(new { message = "Site admin not found." });

        var passenger = await _db.Users.FindAsync(new object[] { passengerId }, ct);
        if (passenger is null || passenger.Role != UserRole.PASSENGER) return NotFound(new { message = "Passenger not found." });

        Guid? target = null;
        if (!string.IsNullOrWhiteSpace(dto.SiteAdminId))
        {
            if (!Guid.TryParse(dto.SiteAdminId, out var tid))
                return BadRequest(new { message = "Invalid siteAdminId." });
            var targetAdmin = await _db.Users.FindAsync(new object[] { tid }, ct);
            if (targetAdmin is null || targetAdmin.Role != UserRole.SITE_ADMIN)
                return NotFound(new { message = "Target site admin not found." });
            target = tid;
        }

        passenger.AssignedSiteAdminId = target;
        passenger.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { passenger.Id, passenger.AssignedSiteAdminId });
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateSiteAdminRequest dto, CancellationToken ct)
    {
        var user = await _db.Users.FindAsync(new object[] { id }, ct);
        if (user is null || user.Role != UserRole.SITE_ADMIN) return NotFound(new { message = "Site admin not found." });

        if (!string.IsNullOrWhiteSpace(dto.Status) && Enum.TryParse<UserStatus>(dto.Status, true, out var st))
            user.Status = st;
        if (!string.IsNullOrWhiteSpace(dto.BusId))
        {
            if (!Guid.TryParse(dto.BusId, out var busId))
                return BadRequest(new { message = "Invalid busId." });
            var bus = await _db.Buses.FindAsync(new object[] { busId }, ct);
            if (bus is null) return NotFound(new { message = "Bus not found." });
            user.AssignedBusId = busId;
        }
        if (dto.Password is { Length: >= 8 })
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password, 10);

        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { user.Id, Status = user.Status.ToString(), user.AssignedBusId });
    }
}

public class CreateSiteAdminRequest
{
    public string? FullName { get; set; }
    public string? Phone { get; set; }
    public string? Password { get; set; }
    public string? Organization { get; set; }
    [Required] public string? BusId { get; set; }
}

public class UpdateSiteAdminRequest
{
    public string? Status { get; set; }
    public string? BusId { get; set; }
    public string? Password { get; set; }
}

public class ReassignPassengerRequest
{
    public string? SiteAdminId { get; set; }
}
