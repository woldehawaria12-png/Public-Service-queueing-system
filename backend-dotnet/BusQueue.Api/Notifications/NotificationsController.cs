using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Notifications;

[ApiController]
[Route("api/notifications")]
[Authorize]
[RequireRoles("PASSENGER", "DRIVER", "SUPERVISOR", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "RECORD_OFFICER", "ADMIN")]
public class NotificationsController : ControllerBase
{
    private readonly AppDbContext _db;
    public NotificationsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var user = CurrentUser.From(HttpContext)!;
        var items = await _db.Notifications
            .Where(n => n.UserId == user.Id)
            .OrderByDescending(n => n.CreatedAt)
            .Take(50)
            .Select(n => new { n.Id, n.Title, n.Message, n.Link, n.Read, n.CreatedAt })
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
    {
        var user = CurrentUser.From(HttpContext)!;
        var count = await _db.Notifications.CountAsync(n => n.UserId == user.Id && !n.Read, ct);
        return Ok(count);
    }

    [HttpPost("{id}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        var user = CurrentUser.From(HttpContext)!;
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == user.Id, ct);
        if (n is null) return NotFound(new { message = "Notification not found." });
        n.Read = true;
        await _db.SaveChangesAsync(ct);
        return Ok(new { message = "Marked as read." });
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var user = CurrentUser.From(HttpContext)!;
        await _db.Notifications.Where(n => n.UserId == user.Id && !n.Read)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Read, true), ct);
        return Ok(new { message = "All notifications marked as read." });
    }
}
