using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Supervisor;

[ApiController]
[Route("api/supervisor")]
[Authorize]
[RequireRoles("SITE_ADMIN", "ADMIN")]
public class SupervisorController : ControllerBase
{
    private readonly AppDbContext _db;
    public SupervisorController(AppDbContext db) => _db = db;

    private AuthUser AuthUser => CurrentUser.From(HttpContext)!;

    private async Task<Guid?> AssignedBusIdAsync(CancellationToken ct)
    {
        if (AuthUser.Role != "SITE_ADMIN") return null;
        var user = await _db.Users.FindAsync(new object[] { AuthUser.Id }, ct);
        return user?.AssignedBusId;
    }

    [HttpGet("queues")]
    public async Task<IActionResult> ListQueues([FromQuery] string busId, [FromQuery] string? date, CancellationToken ct)
    {
        if (!Guid.TryParse(busId, out var bid))
            return BadRequest(new { message = "busId query parameter is required." });
        var assigned = await AssignedBusIdAsync(ct);
        if (assigned is not null && assigned.Value != bid)
            return StatusCode(403, new { message = "You can only view your assigned bus." });
        var serviceDate = string.IsNullOrEmpty(date)
            ? DateOnly.FromDateTime(DateTime.UtcNow)
            : DateOnly.Parse(date);

        var rows = await _db.Queues
            .Where(q => q.BusId == bid && q.ServiceDate == serviceDate)
            .OrderBy(q => q.QueueNumber)
            .Select(q => new
            {
                q.Id, q.QueueNumber, q.ServiceDate, q.Status, q.CreatedAt, q.BoardedAt, q.CancelledAt,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPatch("queues/{id}")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateQueueStatusRequest dto, CancellationToken ct)
    {
        if (!Enum.TryParse<QueueStatus>(dto.Status, ignoreCase: true, out var status))
            return BadRequest(new { message = "Invalid status." });
        var queue = await _db.Queues.FindAsync(new object[] { id }, ct);
        if (queue is null) return NotFound(new { message = "Queue entry not found." });
        var assigned = await AssignedBusIdAsync(ct);
        if (assigned is not null && queue.BusId != assigned.Value)
            return StatusCode(403, new { message = "You can only manage your assigned bus." });
        if (queue.Status is QueueStatus.BOARDED or QueueStatus.CANCELLED)
            return BadRequest(new { message = $"Cannot change status of a {queue.Status.ToString().ToLowerInvariant()} entry." });

        var now = DateTime.UtcNow;
        queue.Status = status;
        if (status == QueueStatus.BOARDED) queue.BoardedAt = now;
        if (status == QueueStatus.CANCELLED) queue.CancelledAt = now;
        queue.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var row = await _db.Queues.Where(q => q.Id == id)
            .Select(q => new
            {
                q.Id, q.QueueNumber, q.ServiceDate, q.Status, q.CreatedAt, q.BoardedAt, q.CancelledAt,
                passenger = new { q.Passenger!.FullName, q.Passenger.Organization, q.Passenger.Phone },
                bus = new { q.Bus!.Id, q.Bus.Name, q.Bus.SideNumber, q.Bus.Route }
            }).FirstAsync(ct);
        return Ok(row);
    }

    [HttpGet("reports")]
    public async Task<IActionResult> Report([FromQuery] string period, [FromQuery] string? busId, CancellationToken ct)
    {
        if (period is not ("daily" or "weekly" or "monthly" or "yearly"))
            return BadRequest(new { message = "period must be daily, weekly, monthly or yearly." });

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = period switch
        {
            "daily" => today,
            "weekly" => today.AddDays(-6),
            "monthly" => today.AddDays(-29),
            _ => today.AddDays(-364)
        };

        var query = _db.Queues.Where(q => q.ServiceDate >= from && q.ServiceDate <= today);
        var assigned = await AssignedBusIdAsync(ct);
        if (assigned is not null)
            query = query.Where(q => q.BusId == assigned.Value);
        else if (!string.IsNullOrEmpty(busId) && Guid.TryParse(busId, out var bid))
            query = query.Where(q => q.BusId == bid);

        var queues = await query
            .Select(q => new { q.ServiceDate, q.Status, q.BusId, BusName = q.Bus!.Name, BusSide = q.Bus.SideNumber })
            .ToListAsync(ct);

        var totals = new StatusCounts();
        var byDay = new Dictionary<string, StatusCounts>();
        var byBus = new Dictionary<Guid, (string Name, string Side, StatusCounts Counts)>();

        foreach (var q in queues)
        {
            var day = period == "yearly" ? q.ServiceDate.ToString("yyyy-MM") : q.ServiceDate.ToString("yyyy-MM-dd");
            Bump(totals, q.Status);
            if (!byDay.TryGetValue(day, out var dc)) byDay[day] = dc = new StatusCounts();
            Bump(dc, q.Status);
            if (!byBus.TryGetValue(q.BusId, out var bc)) byBus[q.BusId] = bc = (q.BusName, q.BusSide, new StatusCounts());
            Bump(bc.Counts, q.Status);
        }

        return Ok(new
        {
            period,
            from = from.ToString("yyyy-MM-dd"),
            to = today.ToString("yyyy-MM-dd"),
            totals = totals.ToAnon(),
            byDay = byDay.OrderBy(kv => kv.Key).Select(kv => new { date = kv.Key, total = kv.Value.Total, waiting = kv.Value.Waiting, boarding = kv.Value.Boarding, boarded = kv.Value.Boarded, cancelled = kv.Value.Cancelled }),
            byBus = byBus.OrderBy(kv => kv.Value.Side).Select(kv => new { busId = kv.Key, name = kv.Value.Name, sideNumber = kv.Value.Side, total = kv.Value.Counts.Total, waiting = kv.Value.Counts.Waiting, boarding = kv.Value.Counts.Boarding, boarded = kv.Value.Counts.Boarded, cancelled = kv.Value.Counts.Cancelled })
        });
    }

    private static void Bump(StatusCounts c, QueueStatus s)
    {
        c.Total++;
        switch (s)
        {
            case QueueStatus.WAITING: c.Waiting++; break;
            case QueueStatus.BOARDING: c.Boarding++; break;
            case QueueStatus.BOARDED: c.Boarded++; break;
            case QueueStatus.CANCELLED: c.Cancelled++; break;
        }
    }

    private class StatusCounts
    {
        public int Total, Waiting, Boarding, Boarded, Cancelled;
        public object ToAnon() => new { total = Total, waiting = Waiting, boarding = Boarding, boarded = Boarded, cancelled = Cancelled };
    }
}

public class UpdateQueueStatusRequest
{
    public string? Status { get; set; }
}
