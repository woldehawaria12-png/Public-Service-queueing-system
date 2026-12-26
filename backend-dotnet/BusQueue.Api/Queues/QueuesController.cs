using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Queues;

[ApiController]
[Route("api/queues")]
public class QueuesController : ControllerBase
{
    private const int MaxQueuePerBusPerDay = 60;
    private static readonly TimeSpan PublicVisibility = TimeSpan.FromHours(1);

    private readonly AppDbContext _db;

    public QueuesController(AppDbContext db) => _db = db;

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateQueueRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.BusId, out var busId) || !Guid.TryParse(dto.PassengerId, out var passengerId))
            return BadRequest(new { message = "Invalid busId or passengerId." });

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

                var now = DateTime.UtcNow;
                var serviceDate = new DateOnly(now.Year, now.Month, now.Day);
                var count = await _db.Queues.CountAsync(q => q.BusId == busId && q.ServiceDate == serviceDate, ct);
                if (count >= MaxQueuePerBusPerDay)
                    throw new QueueException(409, new { message = "This bus queue has reached its limit of 60 passengers for today." });

                var last = await _db.Queues
                    .Where(q => q.BusId == busId && q.ServiceDate == serviceDate)
                    .OrderByDescending(q => q.QueueNumber)
                    .Select(q => (int?)q.QueueNumber)
                    .FirstOrDefaultAsync(ct);
                var queueNumber = (last ?? 0) + 1;

                var entry = new QueueEntry
                {
                    Id = Guid.NewGuid(),
                    BusId = busId,
                    PassengerId = passengerId,
                    ServiceDate = serviceDate,
                    QueueNumber = queueNumber,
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
                q.Id, q.QueueNumber, q.ServiceDate, q.Status, q.CreatedAt, q.BusId, q.PassengerId,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone, q.Passenger.PhotoUrl, q.Passenger.InstitutionPhotoUrl },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            })
            .ToListAsync(ct);
        return Ok(rows);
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

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        await ExpireOldQueuesAsync(ct);
        var row = await _db.Queues
            .Where(q => q.Id == id)
            .Select(q => new
            {
                q.Id, q.QueueNumber, q.ServiceDate, q.Status, q.CreatedAt, q.BusId, q.PassengerId,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone, q.Passenger.PhotoUrl, q.Passenger.InstitutionPhotoUrl },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            })
            .FirstOrDefaultAsync(ct);
        if (row is null) return NotFound(new { message = "Queue entry not found." });
        return Ok(row);
    }

    [HttpGet("stats")]
    [RequireRoles("ORG_HEAD", "ADMIN", "SUPERVISOR")]
    public async Task<IActionResult> Stats([FromQuery] string? period, [FromQuery] string? busId, [FromQuery] string? direction, CancellationToken ct)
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
            .Select(q => new { q.ServiceDate, Direction = q.Bus!.Direction, Route = q.Bus.Route })
            .ToListAsync(ct);

        string EffectiveDirection(string? direction, string? route)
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

        var dirFilter = direction?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(dirFilter) && dirFilter is "NORTH" or "SOUTH" or "EAST" or "WEST" or "OTHER")
            rows = rows.Where(r => EffectiveDirection(r.Direction, r.Route) == dirFilter).ToList();

        var byDirection = rows
            .GroupBy(r => EffectiveDirection(r.Direction, r.Route))
            .Select(g => new { direction = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .ToList();

        var buckets = p switch
        {
            "daily" => rows.GroupBy(r => r.ServiceDate)
                .Select(g => new { key = g.Key.ToString("yyyy-MM-dd"), label = g.Key.ToString("dd/MM"), count = g.Count() })
                .OrderBy(x => x.key).ToList(),
            "weekly" => rows.GroupBy(r =>
                {
                    var d = r.ServiceDate.ToDateTime(TimeOnly.MinValue);
                    var week = System.Globalization.ISOWeek.GetWeekOfYear(d);
                    return $"{System.Globalization.ISOWeek.GetYear(d)}-W{week:D2}";
                })
                .Select(g => new { key = g.Key, label = $"ሳምንት {g.Key[(g.Key.IndexOf('W') + 1)..]}", count = g.Count() })
                .OrderBy(x => x.key).ToList(),
            "monthly" => rows.GroupBy(r => $"{r.ServiceDate.Year}-{r.ServiceDate.Month:D2}")
                .Select(g =>
                {
                    var parts = g.Key.Split('-');
                    var monthName = new DateTime(int.Parse(parts[0]), int.Parse(parts[1]), 1).ToString("MMM", System.Globalization.CultureInfo.InvariantCulture);
                    return new { key = g.Key, label = $"{monthName} {parts[0]}", count = g.Count() };
                })
                .OrderBy(x => x.key).ToList(),
            _ => rows.GroupBy(r => r.ServiceDate.Year.ToString())
                .Select(g => new { key = g.Key, label = g.Key, count = g.Count() })
                .OrderBy(x => x.key).ToList()
        };

        return Ok(new
        {
            period = p,
            total = rows.Count,
            buckets,
            byDirection
        });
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
                q.Id, q.QueueNumber, q.ServiceDate, q.Status, q.CreatedAt, q.BusId, q.PassengerId,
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
                q.Id, q.QueueNumber, q.ServiceDate, q.Status, q.CreatedAt, q.BusId, q.PassengerId,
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
            .Where(q => q.Status == QueueStatus.WAITING && q.CreatedAt < cutoff)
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
