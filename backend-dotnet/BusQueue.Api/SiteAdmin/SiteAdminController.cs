using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.SiteAdmin;

[ApiController]
[Route("api/site-admin")]
[Authorize]
[RequireRoles("SITE_ADMIN")]
public class SiteAdminController : ControllerBase
{
    private readonly AppDbContext _db;
    public SiteAdminController(AppDbContext db) => _db = db;

    private AuthUser AuthUser => CurrentUser.From(HttpContext)!;

    private async Task<Guid?> AssignedBusIdAsync(CancellationToken ct)
    {
        var user = await _db.Users.FindAsync(new object[] { AuthUser.Id }, ct);
        return user?.AssignedBusId;
    }

    [HttpGet("my-bus")]
    public async Task<IActionResult> MyBus(CancellationToken ct)
    {
        var busId = await AssignedBusIdAsync(ct);
        if (busId is null) return BadRequest(new { message = "No bus assigned to this account." });
        var bus = await _db.Buses.FindAsync(new object[] { busId.Value }, ct);
        if (bus is null) return NotFound(new { message = "Assigned bus not found." });
        return Ok(new { bus.Id, bus.Name, bus.SideNumber, bus.PlateNumber, bus.Route, bus.Direction, bus.Capacity, bus.DriverFullName, bus.DriverPhone, bus.Active });
    }

    [HttpGet("queue")]
    public async Task<IActionResult> Queue(CancellationToken ct)
    {
        var busId = await AssignedBusIdAsync(ct);
        if (busId is null) return BadRequest(new { message = "No bus assigned to this account." });

        var serviceDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await _db.Queues
            .Where(q => q.BusId == busId.Value && q.ServiceDate == serviceDate)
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

    [HttpGet("passengers")]
    public async Task<IActionResult> Passengers(CancellationToken ct)
    {
        var passengers = await _db.Users
            .Where(u => u.Role == UserRole.PASSENGER && u.AssignedSiteAdminId == AuthUser.Id)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName, u.Phone, u.Organization, Status = u.Status.ToString(), u.CreatedAt })
            .ToListAsync(ct);

        var ids = passengers.Select(p => p.Id).ToList();
        var latestQueues = await _db.Queues
            .Where(q => ids.Contains(q.PassengerId))
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new { q.PassengerId, BusName = q.Bus!.Name, BusSide = q.Bus.SideNumber })
            .ToListAsync(ct);
        var busByPassenger = latestQueues
            .GroupBy(q => q.PassengerId)
            .ToDictionary(g => g.Key, g => g.First());

        var rows = passengers.Select(p => new
        {
            p.Id, p.FullName, p.Phone, p.Organization, p.Status, p.CreatedAt,
            BusName = busByPassenger.TryGetValue(p.Id, out var bq) ? bq.BusName : null,
            BusSideNumber = busByPassenger.TryGetValue(p.Id, out var bq2) ? bq2.BusSide : null
        });
        return Ok(rows);
    }

    [HttpPatch("queue/{id:guid}")]
    public async Task<IActionResult> UpdateQueueStatus(Guid id, [FromBody] UpdateQueueStatusRequest dto, CancellationToken ct)
    {
        if (!Enum.TryParse<QueueStatus>(dto.Status, ignoreCase: true, out var status))
            return BadRequest(new { message = "Invalid status." });

        var busId = await AssignedBusIdAsync(ct);
        if (busId is null) return BadRequest(new { message = "No bus assigned to this account." });

        var queue = await _db.Queues.FindAsync(new object[] { id }, ct);
        if (queue is null || queue.BusId != busId.Value)
            return NotFound(new { message = "Queue entry not found." });
        if (queue.Status is QueueStatus.BOARDED or QueueStatus.CANCELLED)
            return BadRequest(new { message = $"Cannot change status of a {queue.Status.ToString().ToLowerInvariant()} entry." });

        var now = DateTime.UtcNow;
        queue.Status = status;
        if (status == QueueStatus.BOARDED) queue.BoardedAt = now;
        if (status == QueueStatus.CANCELLED) queue.CancelledAt = now;
        queue.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        return Ok(new { queue.Id, queue.Status });
    }
}

public class UpdateQueueStatusRequest
{
    public string? Status { get; set; }
}
