using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using BusQueue.Api.Notifications;
using BusQueue.Api.Storage;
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
    private readonly UploadStorage _storage;

    public AnnouncementsController(AppDbContext db, NotificationsService notifications, UploadStorage storage)
    {
        _db = db;
        _notifications = notifications;
        _storage = storage;
    }

    private AuthUser AuthUser => CurrentUser.From(HttpContext)!;

    [HttpGet]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "RECORD_OFFICER", "ADMIN")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var userId = AuthUser.Id;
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
                a.PhotoUrl,
                a.CreatedAt,
                CreatedByName = a.CreatedBy != null ? a.CreatedBy.FullName : null,
                LikeCount = _db.AnnouncementLikes.Count(l => l.AnnouncementId == a.Id),
                CommentCount = _db.AnnouncementComments.Count(c => c.AnnouncementId == a.Id),
                LikedByMe = _db.AnnouncementLikes.Any(l => l.AnnouncementId == a.Id && l.UserId == userId)
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("{id:guid}/like")]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "RECORD_OFFICER", "ADMIN")]
    public async Task<IActionResult> Like(Guid id, CancellationToken ct)
    {
        var exists = await _db.Announcements.AnyAsync(a => a.Id == id && a.Active, ct);
        if (!exists) return NotFound(new { message = "Announcement not found." });

        var existing = await _db.AnnouncementLikes
            .FirstOrDefaultAsync(l => l.AnnouncementId == id && l.UserId == AuthUser.Id, ct);
        if (existing is not null)
        {
            _db.AnnouncementLikes.Remove(existing);
            await _db.SaveChangesAsync(ct);
            var count = await _db.AnnouncementLikes.CountAsync(l => l.AnnouncementId == id, ct);
            return Ok(new { liked = false, likeCount = count });
        }

        _db.AnnouncementLikes.Add(new AnnouncementLike
        {
            Id = Guid.NewGuid(),
            AnnouncementId = id,
            UserId = AuthUser.Id,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);
        var newCount = await _db.AnnouncementLikes.CountAsync(l => l.AnnouncementId == id, ct);
        return Ok(new { liked = true, likeCount = newCount });
    }

    [HttpGet("{id:guid}/comments")]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "RECORD_OFFICER", "ADMIN")]
    public async Task<IActionResult> Comments(Guid id, CancellationToken ct)
    {
        var rows = await _db.AnnouncementComments
            .Where(c => c.AnnouncementId == id)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new
            {
                c.Id,
                c.UserId,
                c.Text,
                c.CreatedAt,
                UserName = c.User != null ? c.User.FullName : null
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpDelete("comments/{commentId:guid}")]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "RECORD_OFFICER", "ADMIN")]
    public async Task<IActionResult> DeleteComment(Guid commentId, CancellationToken ct)
    {
        var comment = await _db.AnnouncementComments.FindAsync(new object[] { commentId }, ct);
        if (comment is null) return NotFound(new { message = "Comment not found." });
        if (comment.UserId != AuthUser.Id && AuthUser.Role != "ADMIN")
            return StatusCode(403, new { message = "You can only delete your own comments." });

        _db.AnnouncementComments.Remove(comment);
        await _db.SaveChangesAsync(ct);
        return Ok(new { deleted = true });
    }

    [HttpPost("{id:guid}/comments")]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "RECORD_OFFICER", "ADMIN")]
    public async Task<IActionResult> AddComment(Guid id, [FromBody] AddCommentRequest dto, CancellationToken ct)
    {
        var text = dto.Text?.Trim() ?? "";
        if (text.Length == 0) return BadRequest(new { message = "Comment cannot be empty." });
        if (text.Length > 500) return BadRequest(new { message = "Comment is too long (max 500 characters)." });

        var exists = await _db.Announcements.AnyAsync(a => a.Id == id && a.Active, ct);
        if (!exists) return NotFound(new { message = "Announcement not found." });

        var comment = new AnnouncementComment
        {
            Id = Guid.NewGuid(),
            AnnouncementId = id,
            UserId = AuthUser.Id,
            Text = text,
            CreatedAt = DateTime.UtcNow
        };
        _db.AnnouncementComments.Add(comment);
        await _db.SaveChangesAsync(ct);

        var userName = await _db.Users.Where(u => u.Id == AuthUser.Id).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        return Ok(new { comment.Id, comment.Text, comment.CreatedAt, UserName = userName });
    }

    [HttpPost]
    [RequireRoles("ORG_HEAD", "DRIVER", "SITE_ADMIN", "TRANSPORT_MANAGER")]
    public async Task<IActionResult> Create([FromForm] CreateAnnouncementRequest dto, CancellationToken ct)
    {
        var title = dto.Title?.Trim() ?? "";
        var message = dto.Message?.Trim() ?? "";
        if (title.Length == 0 || message.Length == 0)
            return BadRequest(new { message = "Title and message are required." });

        string? photoUrl = null;
        if (dto.Photo is not null && dto.Photo.Length > 0)
        {
            var filename = await _storage.SaveAsync(dto.Photo, new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }, 5 * 1024 * 1024, ct);
            photoUrl = _storage.PublicUrl(filename);
        }

        var announcement = new Announcement
        {
            Id = Guid.NewGuid(),
            Title = title,
            Message = message,
            PhotoUrl = photoUrl,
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
            await _notifications.NotifyManyAsync(passengerIds, $"📢 {title}", message, $"/announcements?id={announcement.Id}", ct);

        return Ok(new { announcement.Id, announcement.Title, announcement.Message, announcement.PhotoUrl, announcement.CreatedAt });
    }
}

public class CreateAnnouncementRequest
{
    public string? Title { get; set; }
    public string? Message { get; set; }
    public IFormFile? Photo { get; set; }
}

public class AddCommentRequest
{
    public string? Text { get; set; }
}
