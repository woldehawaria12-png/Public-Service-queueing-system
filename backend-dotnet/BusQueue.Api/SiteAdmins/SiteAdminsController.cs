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
            Organization = dto.Organization?.Trim() ?? "",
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
