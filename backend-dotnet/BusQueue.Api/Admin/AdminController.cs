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

        // Complaints filed by this passenger (children cascade at DB level)
        var complaintIds = await _db.Complaints.Where(c => c.PassengerId == id)
            .Select(c => c.Id).ToListAsync(ct);
        if (complaintIds.Count > 0)
            await _db.Complaints.Where(c => complaintIds.Contains(c.Id)).ExecuteDeleteAsync(ct);

        // Queue entries created by or for this user
        await _db.Queues.Where(q => q.PassengerId == id || q.CreatedById == id).ExecuteDeleteAsync(ct);

        // Driver responses and feedback authored by this user
        await _db.DriverResponses.Where(d => d.DriverId == id).ExecuteDeleteAsync(ct);
        await _db.ComplaintFeedbacks.Where(f => f.PassengerId == id).ExecuteDeleteAsync(ct);

        // Detach user from records owned by others
        await _db.Complaints.Where(c => c.DriverId == id || c.AssignedToId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DriverId, (Guid?)null).SetProperty(c => c.AssignedToId, (Guid?)null), ct);
        await _db.ComplaintInvestigations.Where(i => i.InvestigatorId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.InvestigatorId, (Guid?)null), ct);
        await _db.ComplaintStatusHistories.Where(h => h.ChangedById == id)
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.ChangedById, (Guid?)null), ct);
        await _db.Accidents.Where(a => a.InvestigatorId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.InvestigatorId, (Guid?)null), ct);
        await _db.PublicBusIdRequests.Where(r => r.ApprovedById == id || r.RecordOfficerId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ApprovedById, (Guid?)null).SetProperty(r => r.RecordOfficerId, (Guid?)null), ct);
        await _db.Users.Where(u => u.AssignedSiteAdminId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.AssignedSiteAdminId, (Guid?)null), ct);

        // Announcements created by this user (remove their likes/comments first)
        var announcementIds = await _db.Announcements.Where(a => a.CreatedById == id)
            .Select(a => a.Id).ToListAsync(ct);
        if (announcementIds.Count > 0)
        {
            await _db.AnnouncementLikes.Where(l => announcementIds.Contains(l.AnnouncementId)).ExecuteDeleteAsync(ct);
            await _db.AnnouncementComments.Where(c => announcementIds.Contains(c.AnnouncementId)).ExecuteDeleteAsync(ct);
            await _db.Announcements.Where(a => announcementIds.Contains(a.Id)).ExecuteDeleteAsync(ct);
        }

        // Personal data
        await _db.Notifications.Where(n => n.UserId == id).ExecuteDeleteAsync(ct);
        await _db.PushSubscriptions.Where(p => p.UserId == id).ExecuteDeleteAsync(ct);
        await _db.AnnouncementLikes.Where(l => l.UserId == id).ExecuteDeleteAsync(ct);
        await _db.AnnouncementComments.Where(c => c.UserId == id).ExecuteDeleteAsync(ct);

        _db.Users.Remove(user);
        await _db.SaveChangesAsync(ct);
        return Ok(new { message = "User deleted.", deleted = true });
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
