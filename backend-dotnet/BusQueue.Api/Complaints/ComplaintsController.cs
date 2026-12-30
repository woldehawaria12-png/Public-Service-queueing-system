using System.Text;
using System.Text.Json;
using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using BusQueue.Api.Notifications;
using BusQueue.Api.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace BusQueue.Api.Complaints;

[ApiController]
[Route("api/complaints")]
[Authorize]
public class ComplaintsController : ControllerBase
{
    private static readonly UserRole[] AllRoles =
        { UserRole.PASSENGER, UserRole.DRIVER, UserRole.SITE_ADMIN, UserRole.COMPLAINTS_OFFICER, UserRole.COMPLAINTS_MANAGER, UserRole.ORG_HEAD };
    private static readonly UserRole[] ManagerRoles = { UserRole.COMPLAINTS_MANAGER };
    private static readonly UserRole[] InvestigatorRoles = { UserRole.SITE_ADMIN, UserRole.COMPLAINTS_OFFICER, UserRole.COMPLAINTS_MANAGER };
    private static readonly UserRole[] StaffRoles = { UserRole.COMPLAINTS_MANAGER, UserRole.COMPLAINTS_OFFICER, UserRole.SITE_ADMIN, UserRole.ORG_HEAD, UserRole.DRIVER };

    private static readonly Dictionary<UserRole, ComplaintStatus[]> StatusPermissions = new()
    {
        [UserRole.COMPLAINTS_MANAGER] = new[] { ComplaintStatus.UNDER_REVIEW, ComplaintStatus.ACCEPTED, ComplaintStatus.REJECTED, ComplaintStatus.ASSIGNED, ComplaintStatus.ESCALATED, ComplaintStatus.RESOLVED, ComplaintStatus.CLOSED, ComplaintStatus.RETURNED_FOR_REVISION, ComplaintStatus.AWAITING_PASSENGER_INFORMATION },
        [UserRole.ORG_HEAD] = new[] { ComplaintStatus.ESCALATED, ComplaintStatus.RESOLVED, ComplaintStatus.CLOSED, ComplaintStatus.RETURNED_FOR_REVISION },
        [UserRole.SITE_ADMIN] = new[] { ComplaintStatus.UNDER_INVESTIGATION, ComplaintStatus.INVESTIGATION_COMPLETED, ComplaintStatus.AWAITING_DRIVER_RESPONSE },
        [UserRole.COMPLAINTS_OFFICER] = new[] { ComplaintStatus.UNDER_INVESTIGATION, ComplaintStatus.INVESTIGATION_COMPLETED, ComplaintStatus.AWAITING_DRIVER_RESPONSE, ComplaintStatus.RETURNED_FOR_REVISION }
    };

    private readonly AppDbContext _db;
    private readonly NotificationsService _notifications;
    private readonly UploadStorage _storage;

    public ComplaintsController(AppDbContext db, NotificationsService notifications, UploadStorage storage)
    {
        _db = db;
        _notifications = notifications;
        _storage = storage;
    }

    private AuthUser AuthUser => CurrentUser.From(HttpContext)!;
    private UserRole Role => Enum.Parse<UserRole>(AuthUser.Role);

    private IQueryable<Complaint> WithIncludes() => _db.Complaints
        .AsSplitQuery()
        .Include(c => c.Passenger)
        .Include(c => c.Bus)
        .Include(c => c.Driver)
        .Include(c => c.Category)
        .Include(c => c.AssignedTo)
        .Include(c => c.Investigations)
        .Include(c => c.DriverResponses)
        .Include(c => c.Feedback)
        .Include(c => c.Attachments)
        .Include(c => c.StatusHistory).ThenInclude(h => h.ChangedBy);

    private static object Shape(Complaint c) => new
    {
        c.Id, c.ComplaintNumber, c.Pin, c.Subject, c.Description,
        c.IncidentDate, c.IncidentTime, c.Location, c.Route,
        Severity = c.Severity.ToString(), Priority = c.Priority.ToString(),
        Status = c.Status.ToString(), c.Resolution, c.CreatedAt, c.UpdatedAt,
        c.PassengerId, c.BusId, c.DriverId, c.CategoryId, c.AssignedToId,
        passenger = c.Passenger is null ? null : new { c.Passenger.Id, c.Passenger.FullName, c.Passenger.Phone, c.Passenger.Organization },
        bus = c.Bus is null ? null : new { c.Bus.Id, c.Bus.Name, c.Bus.SideNumber, c.Bus.PlateNumber, c.Bus.Route },
        driver = c.Driver is null ? null : new { c.Driver.Id, c.Driver.FullName, c.Driver.Phone },
        category = c.Category is null ? null : new { c.Category.Id, c.Category.Name },
        assignedTo = c.AssignedTo is null ? null : new { c.AssignedTo.Id, c.AssignedTo.FullName, c.AssignedTo.Role },
        investigations = c.Investigations.OrderByDescending(i => i.CreatedAt).Take(1).Select(i => new
        {
            i.Id, i.Title, i.Summary, i.Allegations, i.Objectives, i.Activities, i.PassengerInterview,
            i.DriverExplanation, i.WitnessInfo, i.EvidenceCollected, i.Findings, i.Conclusion,
            i.Recommendations, Status = i.Status.ToString(), i.CreatedAt, i.UpdatedAt
        }),
        driverResponses = c.DriverResponses.OrderByDescending(r => r.CreatedAt).Select(r => new { r.Id, r.Explanation, r.CreatedAt }),
        feedback = c.Feedback is null ? null : new { c.Feedback.Id, c.Feedback.Rating, c.Feedback.Comment, c.Feedback.CreatedAt },
        attachments = c.Attachments.OrderByDescending(a => a.CreatedAt).Select(a => new { a.Id, a.FileUrl, a.FileName, a.FileType, a.CreatedAt }),
        statusHistory = c.StatusHistory.OrderByDescending(h => h.CreatedAt).Take(20).Select(h => new
        {
            h.Id, FromStatus = h.FromStatus?.ToString(), ToStatus = h.ToStatus.ToString(), h.Note, h.CreatedAt,
            changedBy = h.ChangedBy is null ? null : new { h.ChangedBy.FullName }
        })
    };

    // ---------- Categories ----------

    [HttpGet("categories")]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "SUPER_ADMIN")]
    public async Task<IActionResult> Categories(CancellationToken ct)
    {
        var cats = await _db.ComplaintCategories.Where(c => c.Active).OrderBy(c => c.Name).ToListAsync(ct);
        return Ok(cats);
    }

    [HttpPost("categories")]
    [RequireRoles("COMPLAINTS_MANAGER", "SUPER_ADMIN")]
    public async Task<IActionResult> CreateCategory([FromBody] CreateCategoryRequest dto, CancellationToken ct)
    {
        var name = dto.Name?.Trim() ?? "";
        if (await _db.ComplaintCategories.AnyAsync(c => c.Name == name, ct))
            return Conflict(new { message = "A category with this name already exists." });
        var cat = new ComplaintCategory
        {
            Id = Guid.NewGuid(), Name = name,
            Subcategories = JsonSerializer.Serialize((dto.Subcategories ?? new()).Select(s => s.Trim()).Where(s => s.Length > 0)),
            Active = true, CreatedAt = DateTime.UtcNow
        };
        _db.ComplaintCategories.Add(cat);
        await _db.SaveChangesAsync(ct);
        return Ok(cat);
    }

    // ---------- Passenger ----------

    [HttpPost]
    [RequireRoles("PASSENGER")]
    public async Task<IActionResult> Submit([FromBody] CreateComplaintRequest dto, CancellationToken ct)
    {
        Guid categoryId;
        if (dto.CategoryId is Guid cid)
        {
            var cat = await _db.ComplaintCategories.FirstOrDefaultAsync(c => c.Id == cid, ct);
            if (cat is null || !cat.Active) return BadRequest(new { message = "Invalid complaint category." });
            categoryId = cat.Id;
        }
        else
        {
            var name = dto.CategoryName?.Trim() ?? "";
            if (name.Length == 0) name = "General";
            var existing = await _db.ComplaintCategories.FirstOrDefaultAsync(c => EF.Functions.ILike(c.Name, name), ct);
            if (existing is not null)
            {
                if (!existing.Active) return BadRequest(new { message = "Invalid complaint category." });
                categoryId = existing.Id;
            }
            else
            {
                var created = new ComplaintCategory { Id = Guid.NewGuid(), Name = name, Subcategories = "[]", Active = true, CreatedAt = DateTime.UtcNow };
                _db.ComplaintCategories.Add(created);
                await _db.SaveChangesAsync(ct);
                categoryId = created.Id;
            }
        }

        if (dto.BusId is Guid busId && !await _db.Buses.AnyAsync(b => b.Id == busId, ct))
            return BadRequest(new { message = "Selected bus does not exist." });
        if (dto.DriverId is Guid driverId && !await _db.Users.AnyAsync(u => u.Id == driverId && u.Role == UserRole.DRIVER, ct))
            return BadRequest(new { message = "Selected driver does not exist." });

        var complaintNumber = await NextComplaintNumber(ct);
        string pin;
        do { pin = Random.Shared.Next(0, 1000000).ToString("D6"); }
        while (await _db.Complaints.AnyAsync(c => c.Pin == pin, ct));
        var now = DateTime.UtcNow;

        var complaint = new Complaint
        {
            Id = Guid.NewGuid(),
            ComplaintNumber = complaintNumber,
            Pin = pin,
            Subject = dto.Subject.Trim(),
            Description = dto.Description.Trim(),
            CategoryId = categoryId,
            PassengerId = AuthUser.Id,
            BusId = dto.BusId,
            DriverId = dto.DriverId,
            Route = dto.Route?.Trim(),
            IncidentDate = dto.IncidentDate is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : null,
            IncidentTime = dto.IncidentTime,
            Location = dto.Location?.Trim(),
            Severity = Enum.TryParse<ComplaintSeverity>(dto.Severity, true, out var sev) ? sev : ComplaintSeverity.MEDIUM,
            Priority = Enum.TryParse<ComplaintPriority>(dto.Priority, true, out var pri) ? pri : ComplaintPriority.NORMAL,
            Status = ComplaintStatus.SUBMITTED,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.Complaints.Add(complaint);
        _db.ComplaintStatusHistories.Add(new ComplaintStatusHistory
        {
            Id = Guid.NewGuid(), ComplaintId = complaint.Id, ToStatus = ComplaintStatus.SUBMITTED,
            ChangedById = AuthUser.Id, Note = "Complaint submitted by passenger.", CreatedAt = now
        });
        await _db.SaveChangesAsync(ct);

        await NotifyStaffAsync("አዲስ አቤቱታ", $"አቤቱታ {complaint.ComplaintNumber} ቀርቧል: {complaint.Subject}", "/complaints/cases", ct);

        var full = await WithIncludes().FirstAsync(c => c.Id == complaint.Id, ct);
        return Ok(Shape(full));
    }

    private async Task<string> NextComplaintNumber(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var prefix = $"CMP-{now:yyyyMMdd}-";
        var last = await _db.Complaints
            .Where(c => c.ComplaintNumber.StartsWith(prefix))
            .OrderByDescending(c => c.ComplaintNumber)
            .Select(c => c.ComplaintNumber)
            .FirstOrDefaultAsync(ct);
        var seq = last is not null && int.TryParse(last[prefix.Length..], out var n) ? n + 1 : 1;
        return $"{prefix}{seq:D4}";
    }

    [HttpGet("mine")]
    [RequireRoles("PASSENGER")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var rows = await WithIncludes()
            .Where(c => c.PassengerId == AuthUser.Id)
            .OrderByDescending(c => c.CreatedAt)
            .Take(100)
            .ToListAsync(ct);
        return Ok(rows.Select(Shape));
    }

    [HttpGet("track/{reference}")]
    [AllowAnonymous]
    public async Task<IActionResult> Track(string reference, [FromQuery] string? pin, CancellationToken ct)
    {
        var refTrim = reference.Trim();
        var pinTrim = pin?.Trim() ?? "";
        var complaint = await _db.Complaints
            .Include(c => c.Category)
            .Include(c => c.Bus)
            .Include(c => c.StatusHistory)
            .FirstOrDefaultAsync(c => (c.ComplaintNumber == refTrim || c.Id.ToString() == refTrim) && c.Pin == pinTrim, ct);
        if (complaint is null)
            return NotFound(new { message = "Complaint not found. Check the reference number and PIN." });

        return Ok(new
        {
            complaint.ComplaintNumber,
            complaint.Subject,
            Status = complaint.Status.ToString(),
            category = complaint.Category?.Name,
            bus = complaint.Bus is null ? null : new { complaint.Bus.SideNumber, complaint.Bus.Name, complaint.Bus.Route },
            complaint.CreatedAt,
            resolution = complaint.Status is ComplaintStatus.RESOLVED or ComplaintStatus.CLOSED ? complaint.Resolution : null,
            history = complaint.StatusHistory.OrderBy(h => h.CreatedAt).Select(h => new { ToStatus = h.ToStatus.ToString(), h.CreatedAt, h.Note })
        });
    }

    [HttpGet("track-by-pin/{pin}")]
    [AllowAnonymous]
    public async Task<IActionResult> TrackByPin(string pin, CancellationToken ct)
    {
        var pinTrim = pin.Trim();
        var complaint = await _db.Complaints
            .Include(c => c.Category)
            .Include(c => c.Bus)
            .Include(c => c.StatusHistory)
            .Where(c => c.Pin == pinTrim)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (complaint is null)
            return NotFound(new { message = "Complaint not found. Check the PIN." });

        return Ok(new
        {
            complaint.ComplaintNumber,
            complaint.Subject,
            Status = complaint.Status.ToString(),
            category = complaint.Category?.Name,
            bus = complaint.Bus is null ? null : new { complaint.Bus.SideNumber, complaint.Bus.Name, complaint.Bus.Route },
            complaint.CreatedAt,
            resolution = complaint.Status is ComplaintStatus.RESOLVED or ComplaintStatus.CLOSED ? complaint.Resolution : null,
            history = complaint.StatusHistory.OrderBy(h => h.CreatedAt).Select(h => new { ToStatus = h.ToStatus.ToString(), h.CreatedAt, h.Note })
        });
    }

    // ---------- Staff ----------

    [HttpGet("summary")]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "SUPER_ADMIN")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var role = Role;
        var query = _db.Complaints.AsQueryable();
        if (role == UserRole.DRIVER) query = query.Where(c => c.DriverId == AuthUser.Id);
        else if (role is UserRole.SITE_ADMIN or UserRole.COMPLAINTS_OFFICER)
            query = query.Where(c => c.AssignedToId == AuthUser.Id || c.Status == ComplaintStatus.SUBMITTED || c.Status == ComplaintStatus.UNDER_REVIEW);
        else if (role == UserRole.PASSENGER) query = query.Where(c => c.PassengerId == AuthUser.Id);
        if (role == UserRole.SITE_ADMIN)
        {
            var busId = await AssignedBusIdAsync(ct);
            if (busId is not null) query = query.Where(c => c.BusId == busId);
        }

        var grouped = await query.GroupBy(c => c.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var byCategory = await query.GroupBy(c => c.CategoryId).Select(g => new { CategoryId = g.Key, Count = g.Count() }).ToListAsync(ct);
        var catNames = await _db.ComplaintCategories.Select(c => new { c.Id, c.Name }).ToListAsync(ct);
        var nameMap = catNames.ToDictionary(c => c.Id, c => c.Name);

        int Count(ComplaintStatus s) => grouped.FirstOrDefault(g => g.Status == s)?.Count ?? 0;
        var total = grouped.Sum(g => g.Count);

        return Ok(new
        {
            total,
            submitted = Count(ComplaintStatus.SUBMITTED),
            underReview = Count(ComplaintStatus.UNDER_REVIEW) + Count(ComplaintStatus.ACCEPTED) + Count(ComplaintStatus.ASSIGNED),
            underInvestigation = Count(ComplaintStatus.UNDER_INVESTIGATION) + Count(ComplaintStatus.AWAITING_DRIVER_RESPONSE),
            resolved = Count(ComplaintStatus.RESOLVED) + Count(ComplaintStatus.CLOSED),
            rejected = Count(ComplaintStatus.REJECTED),
            escalated = Count(ComplaintStatus.ESCALATED),
            byCategory = byCategory.Select(c => new { name = nameMap.GetValueOrDefault(c.CategoryId, "Unknown"), count = c.Count })
        });
    }

    [HttpGet]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "SUPER_ADMIN")]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] string? categoryId, [FromQuery] string? busId, CancellationToken ct)
    {
        var role = Role;
        if (!StaffRoles.Contains(role) && role != UserRole.PASSENGER) return Forbid();

        var query = WithIncludes().AsQueryable();
        if (!string.IsNullOrEmpty(status) && Enum.TryParse<ComplaintStatus>(status, true, out var st)) query = query.Where(c => c.Status == st);
        if (Guid.TryParse(categoryId, out var cid)) query = query.Where(c => c.CategoryId == cid);
        if (Guid.TryParse(busId, out var bid)) query = query.Where(c => c.BusId == bid);

        if (role == UserRole.DRIVER) query = query.Where(c => c.DriverId == AuthUser.Id);
        else if (role is UserRole.SITE_ADMIN or UserRole.COMPLAINTS_OFFICER)
            query = query.Where(c => c.AssignedToId == AuthUser.Id || c.Status == ComplaintStatus.SUBMITTED || c.Status == ComplaintStatus.UNDER_REVIEW);
        else if (role == UserRole.PASSENGER) query = query.Where(c => c.PassengerId == AuthUser.Id);
        if (role == UserRole.SITE_ADMIN)
        {
            var assignedBus = await AssignedBusIdAsync(ct);
            if (assignedBus is not null) query = query.Where(c => c.BusId == assignedBus);
        }

        var rows = await query.OrderByDescending(c => c.CreatedAt).Take(200).ToListAsync(ct);
        return Ok(rows.Select(Shape));
    }

    [HttpGet("{id:guid}")]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "SUPER_ADMIN")]
    public async Task<IActionResult> GetOne(Guid id, CancellationToken ct)
    {
        var complaint = await WithIncludes().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (complaint is null) return NotFound(new { message = "Complaint not found." });
        var err = await AssertCanViewAsync(complaint, ct);
        if (err is not null) return err;
        return Ok(Shape(complaint));
    }

    private async Task<Guid?> AssignedBusIdAsync(CancellationToken ct)
    {
        if (Role != UserRole.SITE_ADMIN) return null;
        var u = await _db.Users.FindAsync(new object[] { AuthUser.Id }, ct);
        return u?.AssignedBusId;
    }

    private async Task<IActionResult?> AssertCanViewAsync(Complaint c, CancellationToken ct)
    {
        var role = Role;
        if (role == UserRole.PASSENGER && c.PassengerId != AuthUser.Id)
            return StatusCode(403, new { message = "You can only view your own complaints." });
        if (role == UserRole.DRIVER && c.DriverId != AuthUser.Id)
            return StatusCode(403, new { message = "You can only view complaints concerning you." });
        if (role == UserRole.SITE_ADMIN)
        {
            var busId = await AssignedBusIdAsync(ct);
            if (busId is not null && c.BusId != busId)
                return StatusCode(403, new { message = "This complaint is not related to your assigned bus." });
        }
        return null;
    }

    [HttpPatch("{id:guid}/status")]
    [RequireRoles("COMPLAINTS_MANAGER", "ORG_HEAD", "SITE_ADMIN", "COMPLAINTS_OFFICER", "SUPER_ADMIN")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateStatusRequest dto, CancellationToken ct)
    {
        if (!Enum.TryParse<ComplaintStatus>(dto.Status, true, out var target))
            return BadRequest(new { message = "Invalid status." });
        var complaint = await _db.Complaints.FindAsync(new object[] { id }, ct);
        if (complaint is null) return NotFound(new { message = "Complaint not found." });
        if (Role == UserRole.SITE_ADMIN)
        {
            var busId = await AssignedBusIdAsync(ct);
            if (busId is not null && complaint.BusId != busId)
                return StatusCode(403, new { message = "This complaint is not related to your assigned bus." });
        }

        var allowed = StatusPermissions.GetValueOrDefault(Role, Array.Empty<ComplaintStatus>());
        if (!allowed.Contains(target))
            return StatusCode(403, new { message = $"Your role cannot set status to {target}." });
        if (target == ComplaintStatus.REJECTED && string.IsNullOrWhiteSpace(dto.Note))
            return BadRequest(new { message = "A reason is required when rejecting a complaint." });
        if (target == ComplaintStatus.RETURNED_FOR_REVISION && string.IsNullOrWhiteSpace(dto.Note))
            return BadRequest(new { message = "Comments are required when returning for revision." });

        var from = complaint.Status;
        complaint.Status = target;
        if (dto.Resolution is not null) complaint.Resolution = dto.Resolution;
        complaint.UpdatedAt = DateTime.UtcNow;
        _db.ComplaintStatusHistories.Add(new ComplaintStatusHistory
        {
            Id = Guid.NewGuid(), ComplaintId = id, FromStatus = from, ToStatus = target,
            Note = dto.Note, ChangedById = AuthUser.Id, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);

        var label = target.ToString().Replace("_", " ").ToLowerInvariant();
        await _notifications.NotifyAsync(complaint.PassengerId, "የአቤቱታ ሁኔታ ተለውጧል", $"አቤቱታ {complaint.ComplaintNumber} አሁን {label} ነው።", "/complaints", ct);

        var full = await WithIncludes().FirstAsync(c => c.Id == id, ct);
        return Ok(Shape(full));
    }

    [HttpPost("{id:guid}/assign")]
    [RequireRoles("COMPLAINTS_MANAGER", "ORG_HEAD", "SUPER_ADMIN")]
    public async Task<IActionResult> Assign(Guid id, [FromBody] AssignRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.AssigneeId, out var assigneeId)) return BadRequest(new { message = "Invalid assigneeId." });
        var assignee = await _db.Users.FirstOrDefaultAsync(u => u.Id == assigneeId, ct);
        if (assignee is null || assignee.Status != UserStatus.ACTIVE) return BadRequest(new { message = "Assignee not found or inactive." });
        if (!InvestigatorRoles.Contains(assignee.Role)) return BadRequest(new { message = "Assignee must be a SITE_ADMIN, complaints officer, or manager." });

        var complaint = await _db.Complaints.FindAsync(new object[] { id }, ct);
        if (complaint is null) return NotFound(new { message = "Complaint not found." });

        var from = complaint.Status;
        complaint.AssignedToId = assigneeId;
        complaint.Status = ComplaintStatus.ASSIGNED;
        complaint.UpdatedAt = DateTime.UtcNow;
        _db.ComplaintStatusHistories.Add(new ComplaintStatusHistory
        {
            Id = Guid.NewGuid(), ComplaintId = id, FromStatus = from, ToStatus = ComplaintStatus.ASSIGNED,
            Note = dto.Reason ?? $"Assigned to {assignee.Role}.", ChangedById = AuthUser.Id, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);

        await _notifications.NotifyAsync(assigneeId, "አቤቱታ ተመድቦልዎታል", $"አቤቱታ {complaint.ComplaintNumber} ተመድቦልዎታል።", "/complaints/cases", ct);
        await _notifications.NotifyAsync(complaint.PassengerId, "አቤቱታ ተመድቧል", $"አቤቱታ {complaint.ComplaintNumber} ለተመርምራ ተመድቧል።", "/complaints", ct);

        var full = await WithIncludes().FirstAsync(c => c.Id == id, ct);
        return Ok(Shape(full));
    }

    [HttpPost("{id:guid}/driver-response")]
    [RequireRoles("DRIVER")]
    public async Task<IActionResult> DriverResponse(Guid id, [FromBody] DriverResponseRequest dto, CancellationToken ct)
    {
        var complaint = await _db.Complaints.FindAsync(new object[] { id }, ct);
        if (complaint is null) return NotFound(new { message = "Complaint not found." });
        if (complaint.DriverId != AuthUser.Id) return StatusCode(403, new { message = "This complaint is not assigned to you." });
        if (complaint.Status is ComplaintStatus.CLOSED or ComplaintStatus.RESOLVED)
            return BadRequest(new { message = "This complaint is already closed." });

        var from = complaint.Status;
        var response = new DriverResponse
        {
            Id = Guid.NewGuid(), ComplaintId = id, DriverId = AuthUser.Id,
            Explanation = dto.Explanation.Trim(), CreatedAt = DateTime.UtcNow
        };
        _db.DriverResponses.Add(response);
        complaint.Status = ComplaintStatus.UNDER_INVESTIGATION;
        complaint.UpdatedAt = DateTime.UtcNow;
        _db.ComplaintStatusHistories.Add(new ComplaintStatusHistory
        {
            Id = Guid.NewGuid(), ComplaintId = id, FromStatus = from, ToStatus = ComplaintStatus.UNDER_INVESTIGATION,
            Note = "Driver submitted explanation.", ChangedById = AuthUser.Id, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);

        if (complaint.AssignedToId is Guid assignee)
            await _notifications.NotifyAsync(assignee, "ሾፌር መልስ አስገብቷል", $"አቤቱታ {complaint.ComplaintNumber} ላይ ሾፌር መልስ አስገብቷል።", "/complaints/cases", ct);

        return Ok(response);
    }

    [HttpPost("{id:guid}/investigation")]
    [RequireRoles("SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER")]
    public async Task<IActionResult> Investigation(Guid id, [FromBody] InvestigationRequest dto, CancellationToken ct)
    {
        var complaint = await _db.Complaints.FindAsync(new object[] { id }, ct);
        if (complaint is null) return NotFound(new { message = "Complaint not found." });
        if (Role == UserRole.SITE_ADMIN)
        {
            var busId = await AssignedBusIdAsync(ct);
            if (busId is not null && complaint.BusId != busId)
                return StatusCode(403, new { message = "This complaint is not related to your assigned bus." });
        }
        if (Role is UserRole.SITE_ADMIN or UserRole.COMPLAINTS_OFFICER && complaint.AssignedToId != AuthUser.Id)
            return StatusCode(403, new { message = "This complaint is not assigned to you." });

        var submit = dto.Submit is bool b ? b : string.Equals(dto.Submit?.ToString(), "SUBMITTED", StringComparison.OrdinalIgnoreCase);
        if (submit && (string.IsNullOrWhiteSpace(dto.Findings) || string.IsNullOrWhiteSpace(dto.Recommendations)))
            return BadRequest(new { message = "Findings and recommendations are required before submitting the investigation." });

        var existing = await _db.ComplaintInvestigations
            .Where(i => i.ComplaintId == id).OrderByDescending(i => i.CreatedAt).FirstOrDefaultAsync(ct);

        var invStatus = submit ? InvestigationStatus.SUBMITTED : InvestigationStatus.DRAFT;
        ComplaintInvestigation inv;
        if (existing is not null)
        {
            existing.Title = dto.Title.Trim();
            existing.Summary = dto.Summary; existing.Allegations = dto.Allegations; existing.Objectives = dto.Objectives;
            existing.Activities = dto.Activities; existing.PassengerInterview = dto.PassengerInterview;
            existing.DriverExplanation = dto.DriverExplanation; existing.WitnessInfo = dto.WitnessInfo;
            existing.EvidenceCollected = dto.EvidenceCollected; existing.Findings = dto.Findings;
            existing.Conclusion = dto.Conclusion; existing.Recommendations = dto.Recommendations;
            existing.Status = invStatus; existing.InvestigatorId = AuthUser.Id; existing.UpdatedAt = DateTime.UtcNow;
            inv = existing;
        }
        else
        {
            inv = new ComplaintInvestigation
            {
                Id = Guid.NewGuid(), ComplaintId = id, Title = dto.Title.Trim(),
                Summary = dto.Summary, Allegations = dto.Allegations, Objectives = dto.Objectives,
                Activities = dto.Activities, PassengerInterview = dto.PassengerInterview,
                DriverExplanation = dto.DriverExplanation, WitnessInfo = dto.WitnessInfo,
                EvidenceCollected = dto.EvidenceCollected, Findings = dto.Findings,
                Conclusion = dto.Conclusion, Recommendations = dto.Recommendations,
                Status = invStatus, InvestigatorId = AuthUser.Id,
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
            };
            _db.ComplaintInvestigations.Add(inv);
        }

        var from = complaint.Status;
        if (submit)
        {
            complaint.Status = ComplaintStatus.INVESTIGATION_COMPLETED;
            _db.ComplaintStatusHistories.Add(new ComplaintStatusHistory
            {
                Id = Guid.NewGuid(), ComplaintId = id, FromStatus = from, ToStatus = ComplaintStatus.INVESTIGATION_COMPLETED,
                Note = "Investigation report submitted.", ChangedById = AuthUser.Id, CreatedAt = DateTime.UtcNow
            });
        }
        else if (complaint.Status is ComplaintStatus.ASSIGNED or ComplaintStatus.AWAITING_DRIVER_RESPONSE)
        {
            complaint.Status = ComplaintStatus.UNDER_INVESTIGATION;
            _db.ComplaintStatusHistories.Add(new ComplaintStatusHistory
            {
                Id = Guid.NewGuid(), ComplaintId = id, FromStatus = from, ToStatus = ComplaintStatus.UNDER_INVESTIGATION,
                Note = "Investigation started.", ChangedById = AuthUser.Id, CreatedAt = DateTime.UtcNow
            });
        }
        complaint.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        if (submit)
        {
            await _notifications.NotifyAsync(complaint.PassengerId, "ምርመራ ተጠናቋል", $"አቤቱታ {complaint.ComplaintNumber} ምርመራው ተጠናቋል።", "/complaints", ct);
            await NotifyStaffAsync("ምርመራ ተጠናቋል", $"አቤቱታ {complaint.ComplaintNumber} ምርመራ ሪፖርት ተጠናቋል።", "/complaints/cases", ct);
        }

        return Ok(inv);
    }

    [HttpPost("{id:guid}/feedback")]
    [RequireRoles("PASSENGER")]
    public async Task<IActionResult> Feedback(Guid id, [FromBody] FeedbackRequest dto, CancellationToken ct)
    {
        if (dto.Rating < 1 || dto.Rating > 5) return BadRequest(new { message = "Rating must be between 1 and 5." });
        var complaint = await _db.Complaints.FindAsync(new object[] { id }, ct);
        if (complaint is null) return NotFound(new { message = "Complaint not found." });
        if (complaint.PassengerId != AuthUser.Id) return StatusCode(403, new { message = "Only the passenger can rate this complaint." });
        if (complaint.Status is not (ComplaintStatus.RESOLVED or ComplaintStatus.CLOSED))
            return BadRequest(new { message = "Feedback is allowed only after resolution." });

        var existing = await _db.ComplaintFeedbacks.FirstOrDefaultAsync(f => f.ComplaintId == id, ct);
        ComplaintFeedback feedback;
        if (existing is not null)
        {
            existing.Rating = dto.Rating; existing.Comment = dto.Comment;
            feedback = existing;
        }
        else
        {
            feedback = new ComplaintFeedback
            {
                Id = Guid.NewGuid(), ComplaintId = id, PassengerId = AuthUser.Id,
                Rating = dto.Rating, Comment = dto.Comment, CreatedAt = DateTime.UtcNow
            };
            _db.ComplaintFeedbacks.Add(feedback);
        }
        await _db.SaveChangesAsync(ct);
        return Ok(feedback);
    }

    [HttpPost("{id:guid}/attachments")]
    [RequireRoles("PASSENGER", "DRIVER", "SITE_ADMIN", "COMPLAINTS_OFFICER", "COMPLAINTS_MANAGER", "ORG_HEAD", "SUPER_ADMIN")]
    public async Task<IActionResult> AddAttachment(Guid id, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "No file uploaded." });
        var complaint = await _db.Complaints.FindAsync(new object[] { id }, ct);
        if (complaint is null) return NotFound(new { message = "Complaint not found." });
        var err = await AssertCanViewAsync(complaint, ct);
        if (err is not null) return err;
        if (Role == UserRole.PASSENGER && complaint.PassengerId != AuthUser.Id)
            return StatusCode(403, new { message = "You can only attach files to your own complaints." });
        if (Role == UserRole.DRIVER && complaint.DriverId != AuthUser.Id)
            return StatusCode(403, new { message = "This complaint is not assigned to you." });

        var filename = await _storage.SaveAsync(file,
            new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".pdf" }, 10 * 1024 * 1024, ct);
        var att = new ComplaintAttachment
        {
            Id = Guid.NewGuid(), ComplaintId = id, UploadedById = AuthUser.Id,
            FileUrl = _storage.PublicUrl(filename), FileName = file.FileName, FileType = file.ContentType ?? "",
            CreatedAt = DateTime.UtcNow
        };
        _db.ComplaintAttachments.Add(att);
        await _db.SaveChangesAsync(ct);
        return Ok(new { att.Id, att.FileUrl, att.FileName, att.FileType, att.CreatedAt });
    }

    [HttpGet("reports/export")]
    [RequireRoles("COMPLAINTS_MANAGER", "COMPLAINTS_OFFICER", "SITE_ADMIN", "ORG_HEAD", "SUPER_ADMIN")]
    public async Task<IActionResult> ExportReport([FromQuery] string format, [FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
    {
        if (format is not ("csv" or "pdf")) return BadRequest(new { message = "format must be csv or pdf." });

        var query = _db.Complaints.AsQueryable();
        if (!string.IsNullOrEmpty(from) && DateTime.TryParse(from, out var f)) query = query.Where(c => c.CreatedAt >= f);
        if (!string.IsNullOrEmpty(to) && DateTime.TryParse(to, out var t)) query = query.Where(c => c.CreatedAt <= t);
        if (Role == UserRole.SITE_ADMIN)
        {
            var busId = await AssignedBusIdAsync(ct);
            if (busId is not null) query = query.Where(c => c.BusId == busId);
        }

        var complaints = await query
            .OrderByDescending(c => c.CreatedAt).Take(5000)
            .Select(c => new
            {
                c.ComplaintNumber, c.Subject, c.Status, c.Severity, c.Priority, c.CreatedAt,
                Category = c.Category!.Name,
                PassengerName = c.Passenger!.FullName, PassengerPhone = c.Passenger.Phone,
                BusSide = c.Bus != null ? c.Bus.SideNumber : "", BusName = c.Bus != null ? c.Bus.Name : "",
                AssignedTo = c.AssignedTo != null ? c.AssignedTo.FullName : ""
            })
            .ToListAsync(ct);

        var header = new[] { "Complaint #", "Subject", "Category", "Passenger", "Phone", "Bus", "Status", "Severity", "Priority", "Assigned To", "Created At" };
        var rows = complaints.Select(c => new[]
        {
            c.ComplaintNumber, c.Subject, c.Category, c.PassengerName, c.PassengerPhone,
            $"{c.BusSide} {c.BusName}".Trim(), c.Status.ToString(), c.Severity.ToString(), c.Priority.ToString(),
            c.AssignedTo, c.CreatedAt.ToString("o")
        }).ToList();

        if (format == "csv")
        {
            string Escape(string v) => $"\"{v.Replace("\"", "\"\"")}\"";
            var csv = string.Join("\n", new[] { header }.Concat(rows).Select(r => string.Join(",", r.Select(Escape))));
            return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"complaints-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.csv");
        }

        var pdfBytes = GeneratePdf(header, rows, complaints.Count);
        return File(pdfBytes, "application/pdf", $"complaints-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.pdf");
    }

    private static byte[] GeneratePdf(string[] header, List<string[]> rows, int total)
    {
        using var stream = new MemoryStream();
        QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(QuestPDF.Helpers.PageSizes.A4.Landscape());
                page.Margin(30);
                page.Content().Column(col =>
                {
                    col.Item().AlignCenter().Text("Passenger Complaints Report").FontSize(16).Bold();
                    col.Item().AlignCenter().Text($"Generated: {DateTime.UtcNow:g}  |  Total: {total} complaints").FontSize(9).FontColor(QuestPDF.Helpers.Colors.Grey.Darken1);
                    col.Item().PaddingTop(10).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            foreach (var _ in header) columns.RelativeColumn();
                        });
                        foreach (var h in header)
                            table.Cell().Background(QuestPDF.Helpers.Colors.Grey.Lighten3).Padding(3).Text(h).FontSize(8).Bold();
                        foreach (var row in rows)
                            foreach (var cell in row)
                                table.Cell().Padding(3).Text(cell).FontSize(8);
                    });
                });
            });
        }).GeneratePdf(stream);
        return stream.ToArray();
    }

    private async Task NotifyStaffAsync(string title, string message, string link, CancellationToken ct)
    {
        var staff = await _db.Users
            .Where(u => (u.Role == UserRole.COMPLAINTS_MANAGER || u.Role == UserRole.COMPLAINTS_OFFICER) && u.Status == UserStatus.ACTIVE)
            .Select(u => u.Id).ToListAsync(ct);
        await _notifications.NotifyManyAsync(staff, title, message, link, ct);
    }
}

// ---------- DTOs ----------

public class CreateCategoryRequest
{
    public string? Name { get; set; }
    public List<string>? Subcategories { get; set; }
}

public class CreateComplaintRequest
{
    public Guid? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string? Subcategory { get; set; }
    public string? Subject { get; set; }
    public string? Description { get; set; }
    public Guid? BusId { get; set; }
    public Guid? DriverId { get; set; }
    public string? Route { get; set; }
    public DateTime? IncidentDate { get; set; }
    public string? IncidentTime { get; set; }
    public string? Location { get; set; }
    public string? Severity { get; set; }
    public string? Priority { get; set; }
}

public class UpdateStatusRequest
{
    public string? Status { get; set; }
    public string? Note { get; set; }
    public string? Resolution { get; set; }
}

public class AssignRequest
{
    public string? AssigneeId { get; set; }
    public string? Reason { get; set; }
}

public class DriverResponseRequest
{
    public string? Explanation { get; set; }
}

public class InvestigationRequest
{
    public string? Title { get; set; }
    public string? Summary { get; set; }
    public string? Allegations { get; set; }
    public string? Objectives { get; set; }
    public string? Activities { get; set; }
    public string? PassengerInterview { get; set; }
    public string? DriverExplanation { get; set; }
    public string? WitnessInfo { get; set; }
    public string? EvidenceCollected { get; set; }
    public string? Findings { get; set; }
    public string? Conclusion { get; set; }
    public string? Recommendations { get; set; }
    public object? Submit { get; set; }
}

public class FeedbackRequest
{
    public int Rating { get; set; }
    public string? Comment { get; set; }
}
