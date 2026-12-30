using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using WpBody = DocumentFormat.OpenXml.Wordprocessing.Body;
using WpDocument = DocumentFormat.OpenXml.Wordprocessing.Document;
using WpParagraph = DocumentFormat.OpenXml.Wordprocessing.Paragraph;
using WpRun = DocumentFormat.OpenXml.Wordprocessing.Run;
using WpText = DocumentFormat.OpenXml.Wordprocessing.Text;

namespace BusQueue.Api.Queues;

[ApiController]
[Route("api/queues")]
public class QueuesController : ControllerBase
{
    private const int MaxQueuePerBusPerDay = 60;
    private static readonly TimeSpan PublicVisibility = TimeSpan.FromHours(1);
    private static readonly TimeSpan MorningStart = new(4, 55, 0);
    private static readonly TimeSpan MorningEnd = new(5, 30, 0);
    private static readonly TimeSpan AfternoonStart = new(5, 45, 0);
    private static readonly TimeSpan AfternoonEnd = new(6, 0, 0);
    private static readonly TimeZoneInfo QueueTz = GetQueueTimeZone();

    private readonly AppDbContext _db;

    public QueuesController(AppDbContext db) => _db = db;

    private static TimeZoneInfo GetQueueTimeZone()
    {
        var id = Environment.GetEnvironmentVariable("QUEUE_TIMEZONE") ?? "Africa/Addis_Ababa";
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch { return TimeZoneInfo.Utc; }
    }

    private async Task<DateTime> RegistrationStartUtcAsync(CancellationToken ct)
    {
        const string key = "registrationWindowStartUtc";
        var raw = await _db.Database
            .SqlQuery<string>($"SELECT \"value\" AS \"Value\" FROM \"QueueSetting\" WHERE \"key\" = {key}")
            .FirstOrDefaultAsync(ct);
        return DateTime.TryParse(raw, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt)
            ? dt.ToUniversalTime()
            : DateTime.UtcNow.AddHours(34);
    }

    private static DateTime LocalNow() => TimeZoneInfo.ConvertTime(DateTime.UtcNow, QueueTz);

    private static bool IsRegistrationOpen(DateTime localNow)
    {
        var t = localNow.TimeOfDay;
        return (t >= MorningStart && t < MorningEnd) || (t >= AfternoonStart && t < AfternoonEnd);
    }

    private static DateTime NextOpeningLocal(DateTime localNow)
    {
        foreach (var start in new[] { MorningStart, AfternoonStart })
        {
            var candidate = localNow.Date + start;
            if (candidate > localNow) return candidate;
        }
        return localNow.Date.AddDays(1) + MorningStart;
    }

    private static DateTime QueueWindowEndUtc(DateTime createdUtc)
    {
        var local = TimeZoneInfo.ConvertTime(createdUtc, QueueTz);
        var windows = new[] { (MorningStart, MorningEnd), (AfternoonStart, AfternoonEnd) };
        // The entry stays "early" until the end of the last window that has
        // not yet ended at creation time (e.g. created 05:00 -> valid until 06:00).
        DateTime? end = null;
        foreach (var (_, e) in windows)
        {
            var candidate = local.Date + e;
            if (candidate > local) end = candidate;
        }
        if (end is null)
        {
            var nextDay = local.Date.AddDays(1) + MorningEnd;
            end = nextDay;
        }
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(end.Value, DateTimeKind.Unspecified), QueueTz);
    }

    private async Task<(bool Open, DateTime? NextOpenUtc, string? NextOpenLocal)> RegistrationWindowAsync(CancellationToken ct)
    {
        // Time restriction removed — registration is always open.
        return (true, null, null);
    }

    [HttpGet("registration-window")]
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public async Task<IActionResult> RegistrationWindow(CancellationToken ct)
    {
        var (open, nextUtc, nextLocal) = await RegistrationWindowAsync(ct);
        var startUtc = await RegistrationStartUtcAsync(ct);
        return Ok(new
        {
            open,
            nextOpenUtc = nextUtc?.ToString("O"),
            nextOpenLocal = nextLocal,
            timezone = QueueTz.Id,
            effectiveFromUtc = startUtc.ToString("O"),
            windows = new[]
            {
                new { label = "Early Queue", start = "04:55", end = "05:30" },
                new { label = "Morning Queue", start = "05:45", end = "06:00" }
            }
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateQueueRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.BusId, out var busId) || !Guid.TryParse(dto.PassengerId, out var passengerId))
            return BadRequest(new { message = "Invalid busId or passengerId." });

        var (open, nextUtc, nextLocal) = await RegistrationWindowAsync(ct);
        if (!open)
            return StatusCode(403, new { message = "Queue registration is currently closed.", nextOpenUtc = nextUtc?.ToString("O"), nextOpenLocal = nextLocal });

        await ExpireOldQueuesAsync(ct);

        try
        {
            var result = await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);

                // Lock the bus row to serialize queue creation for this bus.
                var busRows = await _db.Database.SqlQuery<BusLock>($"""
                    SELECT id, active FROM "Bus" WHERE id = {busId}::uuid FOR UPDATE
                    """).ToListAsync(ct);
                if (busRows.Count == 0 || !busRows[0].Active)
                    throw new QueueException(404, new { message = "Bus not found or inactive." });

                var passenger = await _db.Users.FirstOrDefaultAsync(u => u.Id == passengerId, ct);
                if (passenger is null || passenger.Role != UserRole.PASSENGER)
                    throw new QueueException(404, new { message = "Passenger account not found." });

                // Categorize the passenger under the site admin responsible for this bus.
                if (passenger.AssignedSiteAdminId is null)
                {
                    var siteAdminId = await _db.Users
                        .Where(u => u.Role == UserRole.SITE_ADMIN && u.AssignedBusId == busId)
                        .Select(u => (Guid?)u.Id)
                        .FirstOrDefaultAsync(ct);
                    if (siteAdminId is not null)
                    {
                        passenger.AssignedSiteAdminId = siteAdminId;
                        passenger.UpdatedAt = DateTime.UtcNow;
                    }
                }

                var now = DateTime.UtcNow;
                var serviceDate = new DateOnly(now.Year, now.Month, now.Day);

                var activeEntry = await _db.Queues
                    .Where(q => q.PassengerId == passengerId &&
                        (q.Status == QueueStatus.WAITING || q.Status == QueueStatus.BOARDING))
                    .OrderByDescending(q => q.CreatedAt)
                    .Select(q => (DateTime?)q.CreatedAt)
                    .FirstOrDefaultAsync(ct);
                if (activeEntry is not null)
                {
                    var windowEndUtc = QueueWindowEndUtc(activeEntry.Value);
                    var msg = DateTime.UtcNow < windowEndUtc
                        ? "የወረፋ መቁረጫዎ ግዜ አልደረሰም"
                        : "የወረፋ መቁረጫ ግዜዎ አልፋል";
                    throw new QueueException(409, new { message = msg });
                }

                var count = await _db.Queues.CountAsync(q => q.BusId == busId && q.ServiceDate == serviceDate, ct);
                if (count >= MaxQueuePerBusPerDay)
                    throw new QueueException(409, new { message = "This bus queue has reached its limit of 60 passengers for today." });

                var last = await _db.Queues
                    .Where(q => q.BusId == busId && q.ServiceDate == serviceDate)
                    .OrderByDescending(q => q.QueueNumber)
                    .Select(q => (int?)q.QueueNumber)
                    .FirstOrDefaultAsync(ct);
                var queueNumber = (last ?? 0) + 1;

                await _db.Database.ExecuteSqlRawAsync("""
                    UPDATE "QueueSetting" SET "value" = (CAST("value" AS bigint) + 1)::text
                    WHERE "key" = 'publicIdSeq'
                    """, ct);
                var seqText = await _db.Database
                    .SqlQuery<string>($"SELECT \"value\" AS \"Value\" FROM \"QueueSetting\" WHERE \"key\" = 'publicIdSeq'")
                    .FirstAsync(ct);
                var publicId = $"PSTS-{long.Parse(seqText):D6}";

                var entry = new QueueEntry
                {
                    Id = Guid.NewGuid(),
                    BusId = busId,
                    PassengerId = passengerId,
                    ServiceDate = serviceDate,
                    QueueNumber = queueNumber,
                    PublicId = publicId,
                    Status = QueueStatus.WAITING,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _db.Queues.Add(entry);
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);

                var passengerInfo = await _db.Users.Where(u => u.Id == passengerId)
                    .Select(u => new { u.FullName, u.Organization, u.Phone, u.PhotoUrl, u.InstitutionPhotoUrl }).FirstAsync(ct);
                var busInfo = await _db.Buses.Where(b => b.Id == busId).FirstAsync(ct);

                return (object)new
                {
                    entry.Id,
                    entry.QueueNumber,
                    entry.PublicId,
                    entry.ServiceDate,
                    entry.Status,
                    entry.CreatedAt,
                    passenger = passengerInfo,
                    bus = busInfo
                };
            });
            return Ok(result);
        }
        catch (QueueException ex)
        {
            return StatusCode(ex.Status, ex.Response);
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("23505") == true)
        {
            return Conflict(new { message = "Queue number conflict. Please retry." });
        }
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? busId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var serviceDate = new DateOnly(now.Year, now.Month, now.Day);
        var visibleSince = now - PublicVisibility;

        var query = _db.Queues
            .Where(q => q.ServiceDate == serviceDate && q.CreatedAt >= visibleSince);
        if (!string.IsNullOrEmpty(busId) && Guid.TryParse(busId, out var bid))
            query = query.Where(q => q.BusId == bid);

        var rows = await query
            .OrderBy(q => q.BusId).ThenBy(q => q.QueueNumber)
            .Select(q => new
            {
                q.Id, q.QueueNumber, q.PublicId, q.ServiceDate, q.Status, q.CreatedAt, q.BusId, q.PassengerId,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone, q.Passenger.PhotoUrl, q.Passenger.InstitutionPhotoUrl },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("all")]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> All([FromQuery] string? period, [FromQuery] string? busId, CancellationToken ct)
    {
        var user = CurrentUser.From(HttpContext);
        var staff = user?.Role is "SITE_ADMIN" or "ADMIN" or "SUPER_ADMIN" or "ORG_HEAD";
        var p = staff ? (period ?? "daily").Trim().ToLowerInvariant() : "daily";
        if (p is not ("daily" or "weekly" or "monthly" or "yearly")) p = "daily";

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = p switch
        {
            "weekly" => today.AddDays(-6),
            "monthly" => today.AddDays(-29),
            "yearly" => today.AddYears(-1),
            _ => today
        };

        var query = _db.Queues.Where(q => q.ServiceDate >= from);
        if (Guid.TryParse(busId, out var bid)) query = query.Where(q => q.BusId == bid);

        var rows = await query
            .OrderByDescending(q => q.ServiceDate).ThenBy(q => q.BusId).ThenBy(q => q.QueueNumber)
            .Take(2000)
            .Select(q => new
            {
                q.Id, q.QueueNumber, q.PublicId, q.ServiceDate, q.Status, q.CreatedAt, q.BoardedAt, q.CancelledAt, q.BusId, q.PassengerId,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone, q.Passenger.PhotoUrl, q.Passenger.InstitutionPhotoUrl },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("{id:guid}/confirm-board")]
    public async Task<IActionResult> ConfirmBoard(Guid id, [FromBody] BoardRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.PassengerId, out var pid))
            return BadRequest(new { message = "Invalid passengerId." });

        var queue = await _db.Queues.FindAsync(new object[] { id }, ct);
        if (queue is null) return NotFound(new { message = "Queue entry not found." });
        if (queue.PassengerId != pid)
            return StatusCode(403, new { message = "You can only confirm your own queue entry." });
        if (queue.Status is not (QueueStatus.WAITING or QueueStatus.BOARDING))
            return BadRequest(new { message = $"Cannot confirm boarding for an entry with status {queue.Status}." });

        queue.Status = QueueStatus.BOARDED;
        queue.BoardedAt = DateTime.UtcNow;
        queue.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { queue.Id, queue.Status, queue.BoardedAt });
    }

    [HttpGet("boarding-counts")]
    public async Task<IActionResult> BoardingCounts([FromQuery] string busId, [FromQuery] string? date, CancellationToken ct)
    {
        if (!Guid.TryParse(busId, out var bid))
            return BadRequest(new { message = "busId query parameter is required." });
        var serviceDate = string.IsNullOrEmpty(date)
            ? DateOnly.FromDateTime(DateTime.UtcNow)
            : DateOnly.Parse(date);

        var grouped = await _db.Queues
            .Where(q => q.BusId == bid && q.ServiceDate == serviceDate)
            .GroupBy(q => q.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int Count(params QueueStatus[] statuses) => grouped.Where(g => statuses.Contains(g.Status)).Sum(g => g.Count);
        return Ok(new
        {
            boarded = Count(QueueStatus.BOARDED),
            notBoarded = Count(QueueStatus.WAITING, QueueStatus.BOARDING),
            cancelled = Count(QueueStatus.CANCELLED, QueueStatus.EXPIRED),
            total = grouped.Sum(g => g.Count)
        });
    }

    [HttpPost("{id:guid}/board")]
    public async Task<IActionResult> RequestBoard(Guid id, [FromBody] BoardRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.PassengerId, out var pid))
            return BadRequest(new { message = "Invalid passengerId." });

        var queue = await _db.Queues.FindAsync(new object[] { id }, ct);
        if (queue is null) return NotFound(new { message = "Queue entry not found." });
        if (queue.PassengerId != pid)
            return StatusCode(403, new { message = "You can only board your own queue entry." });
        if (queue.Status != QueueStatus.WAITING)
            return BadRequest(new { message = $"Cannot board an entry with status {queue.Status}." });

        queue.Status = QueueStatus.BOARDING;
        queue.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { queue.Id, queue.Status });
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] BoardRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.PassengerId, out var pid))
            return BadRequest(new { message = "Invalid passengerId." });

        var queue = await _db.Queues.FindAsync(new object[] { id }, ct);
        if (queue is null) return NotFound(new { message = "Queue entry not found." });
        if (queue.PassengerId != pid)
            return StatusCode(403, new { message = "You can only cancel your own queue entry." });
        if (queue.Status is not (QueueStatus.WAITING or QueueStatus.BOARDING))
            return BadRequest(new { message = $"Cannot cancel an entry with status {queue.Status}." });

        queue.Status = QueueStatus.CANCELLED;
        queue.CancelledAt = DateTime.UtcNow;
        queue.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { queue.Id, queue.Status, queue.CancelledAt });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        await ExpireOldQueuesAsync(ct);
        var row = await _db.Queues
            .Where(q => q.Id == id)
            .Select(q => new
            {
                q.Id, q.QueueNumber, q.PublicId, q.ServiceDate, q.Status, q.CreatedAt, q.BusId, q.PassengerId,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone, q.Passenger.PhotoUrl, q.Passenger.InstitutionPhotoUrl },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            })
            .FirstOrDefaultAsync(ct);
        if (row is null) return NotFound(new { message = "Queue entry not found." });
        return Ok(row);
    }

    [HttpGet("stats")]
    [RequireRoles("ORG_HEAD", "ADMIN", "SITE_ADMIN")]
    public async Task<IActionResult> Stats([FromQuery] string? period, [FromQuery] string? busId, [FromQuery] string? direction, CancellationToken ct)
    {
        busId = await EffectiveBusIdAsync(busId, ct);
        var stats = await ComputeStatsAsync(period, busId, direction, ct);
        return Ok(stats);
    }

    [HttpGet("stats/export")]
    [RequireRoles("ORG_HEAD", "ADMIN", "SITE_ADMIN")]
    public async Task<IActionResult> ExportStats([FromQuery] string? format, [FromQuery] string? period, [FromQuery] string? busId, [FromQuery] string? direction, CancellationToken ct)
    {
        busId = await EffectiveBusIdAsync(busId, ct);
        var stats = await ComputeStatsAsync(period, busId, direction, ct);
        var f = (format ?? "pdf").Trim().ToLowerInvariant();
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmm");
        return f switch
        {
            "xlsx" or "excel" => File(ExcelBytes(stats), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"passenger-report-{stamp}.xlsx"),
            "docx" or "word" => File(WordBytes(stats), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", $"passenger-report-{stamp}.docx"),
            _ => File(PdfBytes(stats), "application/pdf", $"passenger-report-{stamp}.pdf")
        };
    }

    private sealed class StatRow
    {
        public DateOnly ServiceDate { get; set; }
        public string? Direction { get; set; }
        public string? Route { get; set; }
    }

    private sealed class StatBucket
    {
        public string Key { get; set; } = "";
        public string Label { get; set; } = "";
        public int Count { get; set; }
    }

    private sealed class StatDir
    {
        public string Direction { get; set; } = "";
        public int Count { get; set; }
    }

    private sealed class StatsResult
    {
        public string Period { get; set; } = "";
        public int Total { get; set; }
        public List<StatBucket> Buckets { get; set; } = new();
        public List<StatDir> ByDirection { get; set; } = new();
    }

    private async Task<string?> EffectiveBusIdAsync(string? busId, CancellationToken ct)
    {
        var user = CurrentUser.From(HttpContext);
        if (user?.Role == "SITE_ADMIN")
        {
            var u = await _db.Users.FindAsync(new object[] { user.Id }, ct);
            return u?.AssignedBusId?.ToString();
        }
        return busId;
    }

    private async Task<StatsResult> ComputeStatsAsync(string? period, string? busId, string? direction, CancellationToken ct)
    {
        var p = (period ?? "daily").Trim().ToLowerInvariant();
        if (p is not ("daily" or "weekly" or "monthly" or "yearly")) p = "daily";

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = p switch
        {
            "weekly" => today.AddDays(-84),
            "monthly" => today.AddDays(-365),
            "yearly" => new DateOnly(2000, 1, 1),
            _ => today.AddDays(-30)
        };

        var query = _db.Queues.Where(q => q.ServiceDate >= from);
        if (Guid.TryParse(busId, out var bid))
            query = query.Where(q => q.BusId == bid);

        var rows = await query
            .Select(q => new StatRow { ServiceDate = q.ServiceDate, Direction = q.Bus!.Direction, Route = q.Bus.Route })
            .ToListAsync(ct);

        var dirFilter = direction?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(dirFilter) && dirFilter is "NORTH" or "SOUTH" or "EAST" or "WEST" or "OTHER")
            rows = rows.Where(r => EffectiveDirection(r.Direction, r.Route) == dirFilter).ToList();

        var byDirection = rows
            .GroupBy(r => EffectiveDirection(r.Direction, r.Route))
            .Select(g => new StatDir { Direction = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToList();

        var buckets = p switch
        {
            "daily" => rows.GroupBy(r => r.ServiceDate)
                .Select(g => new StatBucket { Key = g.Key.ToString("yyyy-MM-dd"), Label = g.Key.ToString("dd/MM"), Count = g.Count() })
                .OrderBy(x => x.Key).ToList(),
            "weekly" => rows.GroupBy(r =>
                {
                    var d = r.ServiceDate.ToDateTime(TimeOnly.MinValue);
                    var week = System.Globalization.ISOWeek.GetWeekOfYear(d);
                    return $"{System.Globalization.ISOWeek.GetYear(d)}-W{week:D2}";
                })
                .Select(g => new StatBucket { Key = g.Key, Label = $"Week {g.Key[(g.Key.IndexOf('W') + 1)..]}", Count = g.Count() })
                .OrderBy(x => x.Key).ToList(),
            "monthly" => rows.GroupBy(r => $"{r.ServiceDate.Year}-{r.ServiceDate.Month:D2}")
                .Select(g =>
                {
                    var parts = g.Key.Split('-');
                    var monthName = new DateTime(int.Parse(parts[0]), int.Parse(parts[1]), 1).ToString("MMM", System.Globalization.CultureInfo.InvariantCulture);
                    return new StatBucket { Key = g.Key, Label = $"{monthName} {parts[0]}", Count = g.Count() };
                })
                .OrderBy(x => x.Key).ToList(),
            _ => rows.GroupBy(r => r.ServiceDate.Year.ToString())
                .Select(g => new StatBucket { Key = g.Key, Label = g.Key, Count = g.Count() })
                .OrderBy(x => x.Key).ToList()
        };

        return new StatsResult { Period = p, Total = rows.Count, Buckets = buckets, ByDirection = byDirection };
    }

    private static string EffectiveDirection(string? direction, string? route)
    {
        if (!string.IsNullOrWhiteSpace(direction))
        {
            var d = direction.Trim().ToUpperInvariant();
            if (d is "NORTH" or "SOUTH" or "EAST" or "WEST") return d;
        }
        var r = (route ?? "").ToLowerInvariant();
        if (r.Contains("north") || r.Contains("ሰሜን")) return "NORTH";
        if (r.Contains("south") || r.Contains("ደቡብ")) return "SOUTH";
        if (r.Contains("east") || r.Contains("ምስራቅ")) return "EAST";
        if (r.Contains("west") || r.Contains("ምዕራብ")) return "WEST";
        return "OTHER";
    }

    private static string PeriodName(string p) => p switch
    {
        "daily" => "Daily (last 30 days)",
        "weekly" => "Weekly (last 12 weeks)",
        "monthly" => "Monthly (last 12 months)",
        "yearly" => "Yearly (all time)",
        _ => p
    };

    private static string DirectionName(string d) => d switch
    {
        "NORTH" => "ሰሜን ክልል / North",
        "SOUTH" => "ደቡብ ክልል / South",
        "EAST" => "ምስራቅ ክልል / East",
        "WEST" => "ምዕራብ ክልል / West",
        _ => "ሌሎች / Other"
    };

    private static byte[] ExcelBytes(StatsResult s)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Passengers");
        ws.Cell(1, 1).Value = "Period";
        ws.Cell(1, 2).Value = PeriodName(s.Period);
        ws.Cell(2, 1).Value = "Total Passengers";
        ws.Cell(2, 2).Value = s.Total;
        ws.Cell(4, 1).Value = "Bucket";
        ws.Cell(4, 2).Value = "Passengers";
        var r = 5;
        foreach (var b in s.Buckets) { ws.Cell(r, 1).Value = b.Label; ws.Cell(r, 2).Value = b.Count; r++; }
        r += 2;
        ws.Cell(r, 1).Value = "Direction";
        ws.Cell(r, 2).Value = "Passengers";
        r++;
        foreach (var d in s.ByDirection) { ws.Cell(r, 1).Value = DirectionName(d.Direction); ws.Cell(r, 2).Value = d.Count; r++; }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static byte[] WordBytes(StatsResult s)
    {
        static void Para(WpBody body, string text, bool bold = false, int size = 22)
        {
            var p = new WpParagraph();
            var run = new WpRun();
            run.Append(new WpText(text ?? "") { Space = SpaceProcessingModeValues.Preserve });
            run.RunProperties = new RunProperties(
                new Bold() { Val = bold },
                new FontSize() { Val = (size * 2).ToString() });
            p.Append(run);
            body.Append(p);
        }

        using var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
        {
            var main = doc.AddMainDocumentPart();
            main.Document = new WpDocument(new WpBody());
            var body = main.Document.Body!;

            Para(body, "Passenger Report", bold: true, size: 32);
            Para(body, $"Period: {PeriodName(s.Period)}", size: 22);
            Para(body, $"Total Passengers: {s.Total}", bold: true, size: 24);
            Para(body, "", size: 18);
            Para(body, "Breakdown", bold: true, size: 26);
            foreach (var b in s.Buckets)
                Para(body, $"{b.Label}: {b.Count}", size: 22);
            Para(body, "", size: 18);
            Para(body, "By Direction", bold: true, size: 26);
            foreach (var d in s.ByDirection)
                Para(body, $"{DirectionName(d.Direction)}: {d.Count}", size: 22);
            Para(body, $"Generated: {DateTime.UtcNow:g}", size: 18);

            main.Document.Save();
        }
        return ms.ToArray();
    }

    private static byte[] PdfBytes(StatsResult s)
    {
        using var stream = new MemoryStream();
        QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.Content().Column(col =>
                {
                    col.Item().AlignCenter().Text("Passenger Report").FontSize(20).Bold();
                    col.Item().AlignCenter().Text($"Period: {PeriodName(s.Period)}  |  Total: {s.Total} passengers").FontSize(10).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(14).Text("Breakdown").FontSize(13).Bold();
                    col.Item().PaddingTop(4).Table(table =>
                    {
                        table.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(1); });
                        table.Header(h =>
                        {
                            h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Bucket").FontSize(9).Bold();
                            h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Passengers").FontSize(9).Bold();
                        });
                        foreach (var b in s.Buckets)
                        {
                            table.Cell().Padding(4).Text(b.Label).FontSize(9);
                            table.Cell().Padding(4).Text(b.Count.ToString()).FontSize(9);
                        }
                    });
                    col.Item().PaddingTop(14).Text("By Direction").FontSize(13).Bold();
                    col.Item().PaddingTop(4).Table(table =>
                    {
                        table.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(1); });
                        table.Header(h =>
                        {
                            h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Direction").FontSize(9).Bold();
                            h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Passengers").FontSize(9).Bold();
                        });
                        foreach (var d in s.ByDirection)
                        {
                            table.Cell().Padding(4).Text(d.Direction).FontSize(9);
                            table.Cell().Padding(4).Text(d.Count.ToString()).FontSize(9);
                        }
                    });
                    col.Item().PaddingTop(14).AlignRight().Text($"Generated: {DateTime.UtcNow:g}").FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf(stream);
        return stream.ToArray();
    }

    [HttpGet("history")]
    public async Task<IActionResult> History([FromQuery] string passengerId, CancellationToken ct)
    {
        if (!Guid.TryParse(passengerId, out var pid))
            return BadRequest(new { message = "passengerId query parameter is required." });

        await ExpireOldQueuesAsync(ct);
        var rows = await _db.Queues
            .Where(q => q.PassengerId == pid && q.Status != QueueStatus.WAITING && q.Status != QueueStatus.BOARDING)
            .OrderByDescending(q => q.CreatedAt)
            .Take(50)
            .Select(q => new
            {
                q.Id, q.QueueNumber, q.PublicId, q.ServiceDate, q.Status, q.CreatedAt, q.BusId, q.PassengerId,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone, q.Passenger.PhotoUrl, q.Passenger.InstitutionPhotoUrl },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("mine")]
    public async Task<IActionResult> Mine([FromQuery] string passengerId, CancellationToken ct)
    {
        if (!Guid.TryParse(passengerId, out var pid))
            return BadRequest(new { message = "passengerId query parameter is required." });

        await ExpireOldQueuesAsync(ct);
        var rows = await _db.Queues
            .Where(q => q.PassengerId == pid)
            .OrderByDescending(q => q.CreatedAt)
            .Take(50)
            .Select(q => new
            {
                q.Id, q.QueueNumber, q.PublicId, q.ServiceDate, q.Status, q.CreatedAt, q.BusId, q.PassengerId,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone, q.Passenger.PhotoUrl, q.Passenger.InstitutionPhotoUrl },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    private async Task ExpireOldQueuesAsync(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow - PublicVisibility;
        var stale = await _db.Queues
            .Where(q => (q.Status == QueueStatus.WAITING || q.Status == QueueStatus.BOARDING) && q.CreatedAt < cutoff)
            .ToListAsync(ct);
        if (stale.Count == 0) return;
        var now = DateTime.UtcNow;
        foreach (var q in stale)
        {
            q.Status = QueueStatus.EXPIRED;
            q.UpdatedAt = now;
        }
        await _db.SaveChangesAsync(ct);
    }

    private class BusLock
    {
        public Guid Id { get; set; }
        public bool Active { get; set; }
    }

    private class QueueException : Exception
    {
        public int Status { get; }
        public object Response { get; }
        public QueueException(int status, object response) : base("queue error")
        {
            Status = status;
            Response = response;
        }
    }
}

public class CreateQueueRequest
{
    public string? BusId { get; set; }
    public string? PassengerId { get; set; }
}

public class BoardRequest
{
    public string? PassengerId { get; set; }
}
