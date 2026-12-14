using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using BusQueue.Api.Notifications;
using BusQueue.Api.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Reports;

[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly NotificationsService _notifications;
    private readonly UploadStorage _storage;

    public ReportsController(AppDbContext db, NotificationsService notifications, UploadStorage storage)
    {
        _db = db;
        _notifications = notifications;
        _storage = storage;
    }

    private AuthUser AuthUser => CurrentUser.From(HttpContext)!;

    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Submit([FromForm] SubmitReportRequest dto, IFormFile? attachment, CancellationToken ct)
    {
        var fullName = dto.FullName?.Trim() ?? "";
        var phone = dto.PhoneNumber?.Trim() ?? "";
        var reportType = dto.ReportType?.Trim() ?? "";
        var institution = dto.InstitutionName?.Trim() ?? "";
        var description = dto.Description?.Trim() ?? "";

        if (fullName.Length == 0 || phone.Length == 0 || reportType.Length == 0 || institution.Length == 0 || description.Length == 0)
            return BadRequest(new { message = "Full name, phone number, report type, institution name and description are required." });

        string? attachmentUrl = null;
        if (attachment is not null && attachment.Length > 0)
        {
            var filename = await _storage.SaveAsync(attachment,
                new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".pdf" }, 10 * 1024 * 1024, ct);
            attachmentUrl = _storage.PublicUrl(filename);
        }

        var report = new PublicServiceReport
        {
            Id = Guid.NewGuid(),
            ReportNumber = await NextReportNumberAsync(ct),
            ReportType = reportType,
            FullName = fullName,
            PhoneNumber = phone,
            PublicBusId = string.IsNullOrWhiteSpace(dto.PublicBusId) ? null : dto.PublicBusId.Trim(),
            InstitutionName = institution,
            Location = string.IsNullOrWhiteSpace(dto.Location) ? null : dto.Location.Trim(),
            Description = description,
            AttachmentUrl = attachmentUrl,
            Status = PublicServiceReportStatus.SUBMITTED,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.PublicServiceReports.Add(report);
        await _db.SaveChangesAsync(ct);

        var headOfficeIds = await _db.Users
            .Where(u => (u.Role == UserRole.ORG_HEAD || u.Role == UserRole.ADMIN) && u.Status == UserStatus.ACTIVE)
            .Select(u => u.Id)
            .ToListAsync(ct);
        if (headOfficeIds.Count > 0)
            await _notifications.NotifyManyAsync(headOfficeIds,
                $"📋 አዲስ ሪፖርት: {report.ReportNumber}",
                $"{report.ReportType} — {report.FullName} ({report.PhoneNumber})",
                "/admin/public-service-reports", ct);

        return Ok(new
        {
            report.Id,
            report.ReportNumber,
            report.ReportType,
            report.Status,
            report.CreatedAt
        });
    }

    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var user = await _db.Users.FindAsync(new object[] { AuthUser.Id }, ct);
        if (user is null) return Unauthorized();
        var rows = await _db.PublicServiceReports
            .Where(r => r.PhoneNumber == user.Phone)
            .OrderByDescending(r => r.CreatedAt)
            .Take(50)
            .ToListAsync(ct);
        return Ok(rows.Select(ToDto));
    }

    [HttpGet("track")]
    public async Task<IActionResult> Track([FromQuery] string reportNumber, [FromQuery] string phone, CancellationToken ct)
    {
        var rn = reportNumber?.Trim() ?? "";
        var ph = phone?.Trim() ?? "";
        if (rn.Length == 0 || ph.Length == 0)
            return BadRequest(new { message = "Report number and phone number are required." });

        var report = await _db.PublicServiceReports
            .FirstOrDefaultAsync(r => r.ReportNumber == rn && r.PhoneNumber == ph, ct);
        if (report is null)
            return NotFound(new { message = "Report not found. Check the report number and phone number." });
        return Ok(ToDto(report));
    }

    [HttpGet]
    [RequireRoles("ORG_HEAD", "ADMIN")]
    public async Task<IActionResult> List([FromQuery] string? q, [FromQuery] string? reportType, [FromQuery] string? status, CancellationToken ct)
    {
        var query = _db.PublicServiceReports.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(r =>
                r.ReportNumber.Contains(term) ||
                r.FullName.Contains(term) ||
                r.PhoneNumber.Contains(term) ||
                (r.PublicBusId != null && r.PublicBusId.Contains(term)));
        }
        if (!string.IsNullOrWhiteSpace(reportType))
            query = query.Where(r => r.ReportType == reportType);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<PublicServiceReportStatus>(status, true, out var st))
            query = query.Where(r => r.Status == st);

        var rows = await query.OrderByDescending(r => r.CreatedAt).Take(200).ToListAsync(ct);
        return Ok(rows.Select(ToDto));
    }

    [HttpGet("{id:guid}")]
    [RequireRoles("ORG_HEAD", "ADMIN")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        var report = await _db.PublicServiceReports.FindAsync(new object[] { id }, ct);
        if (report is null) return NotFound();
        return Ok(ToDto(report));
    }

    [HttpPatch("{id:guid}")]
    [RequireRoles("ORG_HEAD", "ADMIN")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateReportRequest dto, CancellationToken ct)
    {
        var report = await _db.PublicServiceReports.FindAsync(new object[] { id }, ct);
        if (report is null) return NotFound();

        var statusChanged = false;
        if (!string.IsNullOrWhiteSpace(dto.Status) && Enum.TryParse<PublicServiceReportStatus>(dto.Status, true, out var newStatus) && newStatus != report.Status)
        {
            report.Status = newStatus;
            statusChanged = true;
        }
        if (dto.InvestigationNote is not null) report.InvestigationNote = dto.InvestigationNote.Trim();
        if (dto.Resolution is not null) report.Resolution = dto.Resolution.Trim();

        var appointmentChanged = false;
        if (dto.AppointmentDate is not null && dto.AppointmentDate != report.AppointmentDate)
        {
            report.AppointmentDate = DateTime.SpecifyKind(dto.AppointmentDate.Value, DateTimeKind.Utc);
            appointmentChanged = true;
        }
        if (dto.AppointmentTime is not null && dto.AppointmentTime.Trim() != (report.AppointmentTime ?? ""))
        {
            report.AppointmentTime = string.IsNullOrWhiteSpace(dto.AppointmentTime) ? null : dto.AppointmentTime.Trim();
            appointmentChanged = true;
        }
        if (dto.AppointmentLocation is not null && dto.AppointmentLocation.Trim() != (report.AppointmentLocation ?? ""))
        {
            report.AppointmentLocation = string.IsNullOrWhiteSpace(dto.AppointmentLocation) ? null : dto.AppointmentLocation.Trim();
            appointmentChanged = true;
        }
        report.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Phone == report.PhoneNumber, ct);
        if (user is not null)
        {
            var appointmentNotified = false;
            if (report.Status == PublicServiceReportStatus.APPOINTMENT && report.AppointmentDate is not null && (statusChanged || appointmentChanged))
            {
                await _notifications.NotifyAsync(user.Id,
                    $"� ቀጠሮ ተይዟል: {report.ReportNumber}",
                    $"እባክዎ በ {report.AppointmentDate:dd/MM/yyyy} ሰዓት {report.AppointmentTime ?? ""} ወደ ሄድ ኦፊስ ({report.AppointmentLocation ?? "ዋና ቢሮ"}) እንዲመጡ ተጠይቋል። ሪፖርትዎን ለመከታተል /reports/track ይጎብኙ።",
                    "/reports/track", ct);
                appointmentNotified = true;
            }
            if (statusChanged && !appointmentNotified)
                await _notifications.NotifyAsync(user.Id,
                    $"� ሪፖርትዎ ተዘምኗል: {report.ReportNumber}",
                    $"አዲስ ሁኔታ: {report.Status}. {(report.Resolution ?? "")}",
                    "/reports/track", ct);
        }

        return Ok(ToDto(report));
    }

    private async Task<string> NextReportNumberAsync(CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"PSR-{year}-";
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var count = await _db.PublicServiceReports.CountAsync(r => r.ReportNumber.StartsWith(prefix), ct);
            var candidate = $"{prefix}{(count + 1):D6}";
            if (!await _db.PublicServiceReports.AnyAsync(r => r.ReportNumber == candidate, ct))
                return candidate;
        }
        return $"{prefix}{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
    }

    private static object ToDto(PublicServiceReport r) => new
    {
        r.Id,
        r.ReportNumber,
        r.ReportType,
        r.FullName,
        r.PhoneNumber,
        r.PublicBusId,
        r.InstitutionName,
        r.Location,
        r.Description,
        r.AttachmentUrl,
        Status = r.Status.ToString(),
        r.InvestigationNote,
        r.Resolution,
        r.AppointmentDate,
        r.AppointmentTime,
        r.AppointmentLocation,
        r.CreatedAt,
        r.UpdatedAt
    };
}

public class SubmitReportRequest
{
    public string? ReportType { get; set; }
    public string? FullName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? PublicBusId { get; set; }
    public string? InstitutionName { get; set; }
    public string? Location { get; set; }
    public string? Description { get; set; }
}

public class UpdateReportRequest
{
    public string? Status { get; set; }
    public string? InvestigationNote { get; set; }
    public string? Resolution { get; set; }
    public DateTime? AppointmentDate { get; set; }
    public string? AppointmentTime { get; set; }
    public string? AppointmentLocation { get; set; }
}
