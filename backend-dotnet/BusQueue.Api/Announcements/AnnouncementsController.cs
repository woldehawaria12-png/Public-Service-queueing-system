using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using BusQueue.Api.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Announcements;

[ApiController]
[Route("api/announcements")]
[Authorize]
public class AnnouncementsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly NotificationsService _notifications;

    public AnnouncementsController(AppDbContext db, NotificationsService notifications)
    {
        _db = db;
        _notifications = notifications;
    }

    private AuthUser AuthUser => CurrentUser.From(HttpContext)!;

    [HttpGet]
    [RequireRoles("PASSENGER", "DRIVER", "SUPERVISOR", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "ADMIN")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var rows = await _db.Announcements
            .Include(a => a.CreatedBy)
            .Where(a => a.Active)
            .OrderByDescending(a => a.CreatedAt)
            .Take(50)
            .Select(a => new
            {
                a.Id,
                a.Title,
                a.Message,
                a.CreatedAt,
                CreatedByName = a.CreatedBy != null ? a.CreatedBy.FullName : null
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost]
    [RequireRoles("ORG_HEAD", "SUPERVISOR", "DRIVER")]
    public async Task<IActionResult> Create([FromBody] CreateAnnouncementRequest dto, CancellationToken ct)
    {
        var title = dto.Title?.Trim() ?? "";
        var message = dto.Message?.Trim() ?? "";
        if (title.Length == 0 || message.Length == 0)
            return BadRequest(new { message = "Title and message are required." });

        var announcement = new Announcement
        {
            Id = Guid.NewGuid(),
            Title = title,
            Message = message,
            Active = true,
            CreatedAt = DateTime.UtcNow,
            CreatedById = AuthUser.Id
        };
        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync(ct);

        var passengerIds = await _db.Users
            .Where(u => u.Role == UserRole.PASSENGER && u.Status == UserStatus.ACTIVE)
            .Select(u => u.Id)
            .ToListAsync(ct);
        if (passengerIds.Count > 0)
            await _notifications.NotifyManyAsync(passengerIds, $"📢 {title}", message, "/", ct);

        return Ok(new { announcement.Id, announcement.Title, announcement.Message, announcement.CreatedAt });
    }
}

public class CreateAnnouncementRequest
{
    public string? Title { get; set; }
    public string? Message { get; set; }
}
