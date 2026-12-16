using System.ComponentModel.DataAnnotations;
using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using BusQueue.Api.Notifications;
using BusQueue.Api.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.PublicBusIdRequests;

[ApiController]
[Route("api/public-bus-id-requests")]
public class PublicBusIdRequestsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly NotificationsService _notifications;
    private readonly UploadStorage _storage;

    public PublicBusIdRequestsController(AppDbContext db, NotificationsService notifications, UploadStorage storage)
    {
        _db = db;
        _notifications = notifications;
        _storage = storage;
    }

    private AuthUser? AuthUser => CurrentUser.From(HttpContext);

    private IActionResult? ForbidAdmin()
    {
        if (AuthUser?.Role == "ADMIN") return Forbid();
        return null;
    }

    [HttpPost]
    [AllowAnonymous]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Submit([FromForm] SubmitBusIdRequest dto, IFormFile? attachment, CancellationToken ct)
    {
        var fullName = dto.FullName?.Trim() ?? "";
        var phone = dto.Phone?.Trim() ?? "";
        var institution = dto.Institution?.Trim() ?? "";
        var reason = dto.Reason?.Trim() ?? "";

        if (fullName.Length == 0) return BadRequest(new { message = "Full name is required." });
        if (phone.Length == 0) return BadRequest(new { message = "Phone number is required." });
        if (institution.Length == 0) return BadRequest(new { message = "Institution is required." });

        string? attachmentUrl = null;
        if (attachment is not null && attachment.Length > 0)
        {
            var filename = await _storage.SaveAsync(attachment, new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".pdf" }, 5 * 1024 * 1024, ct);
            attachmentUrl = _storage.PublicUrl(filename);
        }

        var count = await _db.PublicBusIdRequests.CountAsync(ct);
        var request = new PublicBusIdRequest
        {
            Id = Guid.NewGuid(),
            RequestNumber = $"PBI-{DateTime.UtcNow:yyyyMMdd}-{count + 1:D4}",
            FullName = fullName,
            Phone = phone,
            Institution = institution,
            Reason = reason,
            AttachmentUrl = attachmentUrl,
            Status = PublicBusIdRequestStatus.PENDING_ORG_HEAD,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.PublicBusIdRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        var orgHeadIds = await _db.Users
            .Where(u => u.Role == UserRole.ORG_HEAD && u.Status == UserStatus.ACTIVE)
            .Select(u => u.Id)
            .ToListAsync(ct);
        if (orgHeadIds.Count > 0)
            await _notifications.NotifyManyAsync(orgHeadIds, "🪪 አዲስ Public Bus ID ጥያቄ", $"{fullName} ({institution}) — {request.RequestNumber}", "/public-bus-id-requests", ct);

        return Ok(new { request.Id, request.RequestNumber, Status = request.Status.ToString() });
    }

    [HttpGet("mine")]
    [AllowAnonymous]
    public async Task<IActionResult> Mine([FromQuery] string phone, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(phone)) return BadRequest(new { message = "Phone is required." });
        var row = await _db.PublicBusIdRequests
            .Where(r => r.Phone == phone.Trim())
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new
            {
                r.Id,
                r.RequestNumber,
                r.FullName,
                r.Institution,
                Status = r.Status.ToString(),
                r.AppointmentDate,
                r.AppointmentTime,
                r.AppointmentLocation,
                r.CreatedAt
            })
            .FirstOrDefaultAsync(ct);
        if (row is null) return NotFound(new { message = "No request found for this phone number." });
        return Ok(row);
    }

    [HttpGet("track")]
    [AllowAnonymous]
    public async Task<IActionResult> Track([FromQuery] string requestNumber, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(requestNumber)) return BadRequest(new { message = "Request number is required." });
        var row = await _db.PublicBusIdRequests
            .Include(r => r.ApprovedBy)
            .Include(r => r.RecordOfficer)
            .FirstOrDefaultAsync(r => r.RequestNumber == requestNumber.Trim(), ct);
        if (row is null) return NotFound(new { message = "Request not found." });
        return Ok(Project(row));
    }

    [HttpGet("pending-org-head")]
    [Authorize]
    [RequireRoles("ORG_HEAD")]
    public async Task<IActionResult> PendingOrgHead(CancellationToken ct)
    {
        if (ForbidAdmin() is { } fa) return fa;
        var rows = await _db.PublicBusIdRequests
            .Include(r => r.ApprovedBy)
            .Include(r => r.RecordOfficer)
            .Where(r => r.Status == PublicBusIdRequestStatus.PENDING_ORG_HEAD)
            .OrderBy(r => r.CreatedAt)
            .ToListAsync(ct);
        return Ok(rows.Select(Project));
    }

    [HttpGet("all")]
    [Authorize]
    [RequireRoles("ORG_HEAD", "RECORD_OFFICER")]
    public async Task<IActionResult> All(CancellationToken ct)
    {
        if (ForbidAdmin() is { } fa) return fa;
        var query = _db.PublicBusIdRequests
            .Include(r => r.ApprovedBy)
            .Include(r => r.RecordOfficer)
            .AsQueryable();
        if (AuthUser?.Role == "RECORD_OFFICER")
            query = query.Where(r => r.Status == PublicBusIdRequestStatus.PENDING_RECORD_OFFICER
                || r.Status == PublicBusIdRequestStatus.APPOINTMENT_SET
                || r.Status == PublicBusIdRequestStatus.COMPLETED);
        var rows = await query
            .OrderByDescending(r => r.CreatedAt)
            .Take(100)
            .ToListAsync(ct);
        return Ok(rows.Select(Project));
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize]
    [RequireRoles("ORG_HEAD")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        if (ForbidAdmin() is { } fa) return fa;
        var request = await _db.PublicBusIdRequests.FindAsync(new object[] { id }, ct);
        if (request is null) return NotFound(new { message = "Request not found." });
        if (request.Status != PublicBusIdRequestStatus.PENDING_ORG_HEAD)
            return BadRequest(new { message = $"Cannot approve a request with status {request.Status}." });

        request.Status = PublicBusIdRequestStatus.PENDING_RECORD_OFFICER;
        request.ApprovedById = AuthUser?.Id;
        request.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var officerIds = await _db.Users
            .Where(u => u.Role == UserRole.RECORD_OFFICER && u.Status == UserStatus.ACTIVE)
            .Select(u => u.Id)
            .ToListAsync(ct);
        if (officerIds.Count > 0)
            await _notifications.NotifyManyAsync(officerIds, "🪪 አዲስ የተሳካ Public Bus ID ጥያቄ", $"{request.FullName} ({request.Institution}) — {request.RequestNumber}", "/record-officer/appointments", ct);

        return Ok(new { request.Id, Status = request.Status.ToString() });
    }

    [HttpPost("{id:guid}/reject")]
    [Authorize]
    [RequireRoles("ORG_HEAD")]
    public async Task<IActionResult> Reject(Guid id, CancellationToken ct)
    {
        if (ForbidAdmin() is { } fa) return fa;
        var request = await _db.PublicBusIdRequests.FindAsync(new object[] { id }, ct);
        if (request is null) return NotFound(new { message = "Request not found." });
        if (request.Status != PublicBusIdRequestStatus.PENDING_ORG_HEAD)
            return BadRequest(new { message = $"Cannot reject a request with status {request.Status}." });

        request.Status = PublicBusIdRequestStatus.REJECTED;
        request.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { request.Id, Status = request.Status.ToString() });
    }

    [HttpPost("{id:guid}/appointment")]
    [Authorize]
    [RequireRoles("RECORD_OFFICER")]
    public async Task<IActionResult> SetAppointment(Guid id, [FromBody] SetAppointmentRequest dto, CancellationToken ct)
    {
        if (ForbidAdmin() is { } fa) return fa;
        var request = await _db.PublicBusIdRequests.FindAsync(new object[] { id }, ct);
        if (request is null) return NotFound(new { message = "Request not found." });
        if (request.Status != PublicBusIdRequestStatus.PENDING_RECORD_OFFICER)
            return BadRequest(new { message = $"Cannot set appointment for a request with status {request.Status}." });

        if (dto.AppointmentDate is null)
            return BadRequest(new { message = "Appointment date is required." });
        if (string.IsNullOrWhiteSpace(dto.AppointmentTime))
            return BadRequest(new { message = "Appointment time is required." });
        if (string.IsNullOrWhiteSpace(dto.AppointmentLocation))
            return BadRequest(new { message = "Appointment location is required." });

        request.Status = PublicBusIdRequestStatus.APPOINTMENT_SET;
        request.AppointmentDate = DateTime.SpecifyKind(dto.AppointmentDate.Value.Date, DateTimeKind.Utc);
        request.AppointmentTime = dto.AppointmentTime.Trim();
        request.AppointmentLocation = dto.AppointmentLocation.Trim();
        request.RecordOfficerId = AuthUser?.Id;
        request.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var requester = await _db.Users.FirstOrDefaultAsync(u => u.Phone == request.Phone && u.Status == UserStatus.ACTIVE, ct);
        if (requester is not null)
            await _notifications.NotifyAsync(requester.Id, "🪪 የPublic Bus ID ቀጠሮ ተያይዟል",
                $"{request.RequestNumber}: {request.AppointmentDate:dd/MM/yyyy} በ{request.AppointmentTime} — {request.AppointmentLocation}", "/", ct);

        return Ok(new { request.Id, Status = request.Status.ToString() });
    }

    [HttpPost("{id:guid}/complete")]
    [Authorize]
    [RequireRoles("RECORD_OFFICER")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken ct)
    {
        if (ForbidAdmin() is { } fa) return fa;
        var request = await _db.PublicBusIdRequests.FindAsync(new object[] { id }, ct);
        if (request is null) return NotFound(new { message = "Request not found." });
        if (request.Status != PublicBusIdRequestStatus.APPOINTMENT_SET)
            return BadRequest(new { message = $"Cannot complete a request with status {request.Status}." });

        request.Status = PublicBusIdRequestStatus.COMPLETED;
        request.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var requester = await _db.Users.FirstOrDefaultAsync(u => u.Phone == request.Phone && u.Status == UserStatus.ACTIVE, ct);
        if (requester is not null)
            await _notifications.NotifyAsync(requester.Id, "🪪 Public Bus ID ተሰጥቷል", $"{request.RequestNumber} — እርስዎ የPublic Bus ID ካርድዎን ተቀብለዋል።", "/", ct);

        return Ok(new { request.Id, Status = request.Status.ToString() });
    }

    private static object Project(PublicBusIdRequest r) => new
    {
        r.Id,
        r.RequestNumber,
        r.FullName,
        r.Phone,
        r.Institution,
        r.Reason,
        r.AttachmentUrl,
        Status = r.Status.ToString(),
        r.AppointmentDate,
        r.AppointmentTime,
        r.AppointmentLocation,
        r.CreatedAt,
        ApprovedByName = r.ApprovedBy != null ? r.ApprovedBy.FullName : null,
        RecordOfficerName = r.RecordOfficer != null ? r.RecordOfficer.FullName : null
    };
}

public class SubmitBusIdRequest
{
    public string? FullName { get; set; }
    public string? Phone { get; set; }
    public string? Institution { get; set; }
    public string? Reason { get; set; }
}

public class SetAppointmentRequest
{
    public DateTime? AppointmentDate { get; set; }
    public string? AppointmentTime { get; set; }
    public string? AppointmentLocation { get; set; }
}
