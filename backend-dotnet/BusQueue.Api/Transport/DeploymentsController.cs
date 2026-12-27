using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Transport;

[ApiController]
[Route("api/transport/deployments")]
[Authorize]
[RequireRoles("TRANSPORT_MANAGER", "ADMIN", "SUPER_ADMIN")]
public class DeploymentsController : ControllerBase
{
    private readonly AppDbContext _db;
    public DeploymentsController(AppDbContext db) => _db = db;

    private static readonly DeploymentStatus[] ActiveStatuses =
        { DeploymentStatus.SCHEDULED, DeploymentStatus.ASSIGNED, DeploymentStatus.DISPATCHED, DeploymentStatus.IN_PROGRESS };

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? date, [FromQuery] string? status, CancellationToken ct)
    {
        var query = _db.Deployments.Include(d => d.Driver).Include(d => d.Bus).AsQueryable();
        if (!string.IsNullOrWhiteSpace(date) && DateOnly.TryParse(date, out var d))
            query = query.Where(x => x.DeploymentDate == d);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<DeploymentStatus>(status, ignoreCase: true, out var st))
            query = query.Where(x => x.Status == st);
        var deployments = await query.OrderByDescending(x => x.DeploymentDate).ThenBy(x => x.DepartureTime).ToListAsync(ct);
        return Ok(deployments.Select(ToDto));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] DeploymentRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.DriverId, out var driverId)) return BadRequest(new { message = "Driver is required." });
        if (!Guid.TryParse(dto.BusId, out var busId)) return BadRequest(new { message = "Bus is required." });
        if (dto.DeploymentDate == default) return BadRequest(new { message = "Deployment date is required." });

        var driver = await _db.Drivers.FindAsync(new object[] { driverId }, ct);
        if (driver is null) return BadRequest(new { message = "Driver not found." });
        if (driver.Status == DriverStatus.SUSPENDED || driver.Status == DriverStatus.RETIRED || driver.Status == DriverStatus.INACTIVE)
            return BadRequest(new { message = $"Driver cannot be deployed (status: {driver.Status})." });
        if (driver.LicenseExpiryDate.HasValue && driver.LicenseExpiryDate.Value < dto.DeploymentDate)
            return BadRequest(new { message = "Driver license has expired." });

        var bus = await _db.Buses.FindAsync(new object[] { busId }, ct);
        if (bus is null) return BadRequest(new { message = "Bus not found." });
        if (!bus.Active) return BadRequest(new { message = "Bus is not active." });
        var busStatus = bus.OperationalStatus ?? "AVAILABLE";
        if (busStatus is "UNDER_MAINTENANCE" or "OUT_OF_SERVICE" or "RETIRED")
            return BadRequest(new { message = "Bus is not available for deployment." });

        // BR-04: no overlapping driver deployment on same date
        var driverConflict = await _db.Deployments.AnyAsync(d =>
            d.DriverId == driverId && d.DeploymentDate == dto.DeploymentDate && ActiveStatuses.Contains(d.Status), ct);
        if (driverConflict) return BadRequest(new { message = "Driver already has a deployment on this date." });

        // BR-05: no overlapping bus deployment on same date
        var busConflict = await _db.Deployments.AnyAsync(d =>
            d.BusId == busId && d.DeploymentDate == dto.DeploymentDate && ActiveStatuses.Contains(d.Status), ct);
        if (busConflict) return BadRequest(new { message = "Bus already has a deployment on this date." });

        var deployment = new Deployment
        {
            Id = Guid.NewGuid(),
            DeploymentDate = dto.DeploymentDate,
            DriverId = driverId,
            BusId = busId,
            Destination = dto.Destination?.Trim(),
            ServiceLocation = dto.ServiceLocation?.Trim(),
            DepartureTime = dto.DepartureTime?.Trim(),
            ReturnTime = dto.ReturnTime?.Trim(),
            DutyType = dto.DutyType?.Trim(),
            Status = DeploymentStatus.SCHEDULED,
            Remarks = dto.Remarks?.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Deployments.Add(deployment);

        // Update statuses
        driver.Status = DriverStatus.ON_DUTY;
        driver.UpdatedAt = DateTime.UtcNow;
        if (bus.OperationalStatus is null || bus.OperationalStatus == "AVAILABLE")
            bus.OperationalStatus = "ASSIGNED";
        bus.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(deployment));
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] DeploymentUpdateRequest dto, CancellationToken ct)
    {
        var deployment = await _db.Deployments.Include(d => d.Driver).Include(d => d.Bus)
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        if (deployment is null) return NotFound(new { message = "Deployment not found." });

        if (dto.Status is not null)
        {
            if (!Enum.TryParse<DeploymentStatus>(dto.Status, ignoreCase: true, out var st))
                return BadRequest(new { message = "Invalid status." });
            var previous = deployment.Status;
            deployment.Status = st;

            // Release driver/bus when cancelled or completed
            if ((st == DeploymentStatus.CANCELLED || st == DeploymentStatus.COMPLETED) && previous != DeploymentStatus.CANCELLED && previous != DeploymentStatus.COMPLETED)
            {
                if (deployment.Driver is not null && deployment.Driver.Status == DriverStatus.ON_DUTY)
                {
                    var stillActive = await _db.Deployments.AnyAsync(d =>
                        d.DriverId == deployment.DriverId && d.Id != id && ActiveStatuses.Contains(d.Status), ct);
                    if (!stillActive) { deployment.Driver.Status = DriverStatus.ACTIVE; deployment.Driver.UpdatedAt = DateTime.UtcNow; }
                }
                if (deployment.Bus is not null)
                {
                    var stillActiveBus = await _db.Deployments.AnyAsync(d =>
                        d.BusId == deployment.BusId && d.Id != id && ActiveStatuses.Contains(d.Status), ct);
                    if (!stillActiveBus && deployment.Bus.OperationalStatus == "ASSIGNED")
                    {
                        deployment.Bus.OperationalStatus = "AVAILABLE";
                        deployment.Bus.UpdatedAt = DateTime.UtcNow;
                    }
                }
            }
        }
        if (dto.DepartureTime is not null) deployment.DepartureTime = string.IsNullOrWhiteSpace(dto.DepartureTime) ? null : dto.DepartureTime.Trim();
        if (dto.ReturnTime is not null) deployment.ReturnTime = string.IsNullOrWhiteSpace(dto.ReturnTime) ? null : dto.ReturnTime.Trim();
        if (dto.Remarks is not null) deployment.Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim();
        if (dto.Destination is not null) deployment.Destination = string.IsNullOrWhiteSpace(dto.Destination) ? null : dto.Destination.Trim();
        if (dto.ServiceLocation is not null) deployment.ServiceLocation = string.IsNullOrWhiteSpace(dto.ServiceLocation) ? null : dto.ServiceLocation.Trim();
        if (dto.DutyType is not null) deployment.DutyType = string.IsNullOrWhiteSpace(dto.DutyType) ? null : dto.DutyType.Trim();
        deployment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(deployment));
    }

    private static object ToDto(Deployment d) => new
    {
        d.Id, d.DeploymentDate, d.DriverId, d.BusId, d.Destination, d.ServiceLocation,
        d.DepartureTime, d.ReturnTime, d.DutyType, Status = d.Status.ToString(), d.Remarks,
        d.CreatedAt, d.UpdatedAt,
        driver = d.Driver != null ? new { d.Driver.Id, d.Driver.FullName, d.Driver.DriverNumber, d.Driver.Phone } : null,
        bus = d.Bus != null ? new { d.Bus.Id, d.Bus.Name, d.Bus.PlateNumber, d.Bus.SideNumber, d.Bus.Route } : null
    };
}

public class DeploymentRequest
{
    public string? DriverId { get; set; }
    public string? BusId { get; set; }
    public DateOnly DeploymentDate { get; set; }
    public string? Destination { get; set; }
    public string? ServiceLocation { get; set; }
    public string? DepartureTime { get; set; }
    public string? ReturnTime { get; set; }
    public string? DutyType { get; set; }
    public string? Remarks { get; set; }
}

public class DeploymentUpdateRequest
{
    public string? Status { get; set; }
    public string? DepartureTime { get; set; }
    public string? ReturnTime { get; set; }
    public string? Remarks { get; set; }
    public string? Destination { get; set; }
    public string? ServiceLocation { get; set; }
    public string? DutyType { get; set; }
}
