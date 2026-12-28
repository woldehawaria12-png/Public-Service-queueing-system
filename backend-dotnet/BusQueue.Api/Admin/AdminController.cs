using System.ComponentModel.DataAnnotations;
using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Admin;

[ApiController]
[Route("api/admin")]
[Authorize]
[RequireRoles("ADMIN", "SUPER_ADMIN")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    public AdminController(AppDbContext db) => _db = db;

    [HttpGet("users")]
    public async Task<IActionResult> ListUsers([FromQuery] string? role, CancellationToken ct)
    {
        var query = _db.Users.AsQueryable();
        if (!string.IsNullOrEmpty(role) && Enum.TryParse<UserRole>(role, ignoreCase: true, out var r))
            query = query.Where(u => u.Role == r);
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new { u.Id, u.FullName, u.Phone, u.Organization, Role = u.Role.ToString(), Status = u.Status.ToString(), u.CreatedAt })
            .ToListAsync(ct);
        return Ok(users);
    }

    [HttpPost("users")]
    public async Task<IActionResult> CreateUser([FromBody] CreateStaffRequest dto, CancellationToken ct)
    {
        if (!Enum.TryParse<UserRole>(dto.Role, ignoreCase: true, out var role)) role = UserRole.SITE_ADMIN;
        if (role == UserRole.PASSENGER) return BadRequest(new { message = "Invalid role." });
        var phone = dto.Phone?.Trim() ?? "";
        if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^\d{8}$"))
            return BadRequest(new { message = "Username must be exactly 8 digits." });
        if (await _db.Users.AnyAsync(u => u.Phone == phone, ct))
            return Conflict(new { message = "An account with this phone number already exists." });

        var password = string.IsNullOrWhiteSpace(dto.Password) ? "pscs@1234" : dto.Password;
        if (password.Length < 8)
            return BadRequest(new { message = "Password must be at least 8 characters." });

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = dto.FullName.Trim(),
            Phone = phone,
            Organization = string.IsNullOrWhiteSpace(dto.Organization) ? "ፐብሊክ ሰርቪስ ትራንስፖርት አገልግሎት" : dto.Organization.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, 10),
            Role = role,
            Status = UserStatus.ACTIVE,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);
        return Ok(new { user.Id, user.FullName, user.Phone, user.Organization, Role = user.Role.ToString(), Status = user.Status.ToString() });
    }

    [HttpPost("users/reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.UserId, out var userId)) return BadRequest(new { message = "Invalid userId." });
        var user = await _db.Users.FindAsync(new object[] { userId }, ct);
        if (user is null) return NotFound(new { message = "User not found." });
        var newPassword = string.IsNullOrWhiteSpace(dto.NewPassword) ? "pscs@1234" : dto.NewPassword;
        if (newPassword.Length < 8) return BadRequest(new { message = "Password must be at least 8 characters." });
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword, 10);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { message = "Password reset successfully." });
    }

    [HttpPatch("users/{id:guid}")]
    public async Task<IActionResult> UpdateUser(Guid id, [FromBody] UpdateUserRequest dto, CancellationToken ct)
    {
        var user = await _db.Users.FindAsync(new object[] { id }, ct);
        if (user is null) return NotFound(new { message = "User not found." });

        if (dto.FullName is not null)
        {
            var name = dto.FullName.Trim();
            if (name.Length == 0) return BadRequest(new { message = "Full name is required." });
            user.FullName = name;
        }
        if (dto.Phone is not null)
        {
            var phone = dto.Phone.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^\d{8}$"))
                return BadRequest(new { message = "Username must be exactly 8 digits." });
            if (phone != user.Phone && await _db.Users.AnyAsync(u => u.Phone == phone, ct))
                return Conflict(new { message = "An account with this phone number already exists." });
            user.Phone = phone;
        }
        if (dto.Organization is not null) user.Organization = dto.Organization.Trim();
        if (dto.Role is not null)
        {
            if (!Enum.TryParse<UserRole>(dto.Role, ignoreCase: true, out var role) || role == UserRole.PASSENGER)
                return BadRequest(new { message = "Invalid role." });
            user.Role = role;
        }
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { user.Id, user.FullName, user.Phone, user.Organization, Role = user.Role.ToString(), Status = user.Status.ToString() });
    }

    [HttpPatch("users/{id:guid}/status")]
    public async Task<IActionResult> UpdateUserStatus(Guid id, [FromBody] UpdateUserStatusRequest dto, CancellationToken ct)
    {
        if (!Enum.TryParse<UserStatus>(dto.Status, ignoreCase: true, out var status))
            return BadRequest(new { message = "Invalid status." });
        var user = await _db.Users.FindAsync(new object[] { id }, ct);
        if (user is null) return NotFound(new { message = "User not found." });
        user.Status = status;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { user.Id, Status = user.Status.ToString() });
    }

    [HttpDelete("users/{id:guid}")]
    public async Task<IActionResult> DeleteUser(Guid id, CancellationToken ct)
    {
        var user = await _db.Users.FindAsync(new object[] { id }, ct);
        if (user is null) return NotFound(new { message = "User not found." });
        _db.Users.Remove(user);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "ይህ ተጠቃሚ በተያያዘ መረጃዎች ስለሚጠቀስ መሰረዝ አይቻልም። በምትኩ አሰናክር።" });
        }
        return Ok(new { message = "User deleted." });
    }

    [HttpPost("buses")]
    public async Task<IActionResult> CreateBus([FromBody] CreateBusRequest dto, CancellationToken ct)
    {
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

    [HttpGet("buses")]
    public async Task<IActionResult> ListBuses(CancellationToken ct)
    {
        var buses = await _db.Buses.OrderBy(b => b.SideNumber).ToListAsync(ct);
        return Ok(buses);
    }

    [HttpPatch("buses/{id}")]
    public async Task<IActionResult> UpdateBus(Guid id, [FromBody] UpdateBusRequest dto, CancellationToken ct)
    {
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

public class CreateStaffRequest
{
    [Required] public string? FullName { get; set; }
    [Required] public string? Phone { get; set; }
    public string? Organization { get; set; }
    public string? Password { get; set; }
    [Required] public string? Role { get; set; }
}

public class UpdateUserStatusRequest
{
    [Required] public string? Status { get; set; }
}

public class UpdateUserRequest
{
    public string? FullName { get; set; }
    public string? Phone { get; set; }
    public string? Organization { get; set; }
    public string? Role { get; set; }
}

public class ResetPasswordRequest
{
    [Required] public string? UserId { get; set; }
    public string? NewPassword { get; set; }
}

public class CreateBusRequest
{
    [Required] public string? Name { get; set; }
    [Required] public string? SideNumber { get; set; }
    [Required] public string? PlateNumber { get; set; }
    public string? BusType { get; set; }
    public string? Direction { get; set; }
    [Required] public string? Route { get; set; }
    public int Capacity { get; set; } = 60;
    public string? DriverFullName { get; set; }
    public string? DriverPhone { get; set; }
}

public class UpdateBusRequest
{
    public string? Name { get; set; }
    public string? SideNumber { get; set; }
    public string? PlateNumber { get; set; }
    public string? BusType { get; set; }
    public string? Direction { get; set; }
    public string? Route { get; set; }
    public int? Capacity { get; set; }
    public string? DriverFullName { get; set; }
    public string? DriverPhone { get; set; }
    public bool? Active { get; set; }
}
