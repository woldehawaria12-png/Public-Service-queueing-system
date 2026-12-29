using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Transport;

[ApiController]
[Route("api/transport")]
[Authorize]
[RequireRoles("TRANSPORT_MANAGER", "ADMIN", "SUPER_ADMIN")]
public class TransportController : ControllerBase
{
    private readonly AppDbContext _db;
    public TransportController(AppDbContext db) => _db = db;

    private AuthUser? AuthUser => CurrentUser.From(HttpContext);

    // ---------- Dashboard ----------

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var buses = await _db.Buses.ToListAsync(ct);
        var drivers = await _db.Drivers.ToListAsync(ct);
        var accidents = await _db.Accidents.ToListAsync(ct);
        var deployments = await _db.Deployments.ToListAsync(ct);

        var activeDeploymentStatuses = new[] { DeploymentStatus.SCHEDULED, DeploymentStatus.ASSIGNED, DeploymentStatus.DISPATCHED, DeploymentStatus.IN_PROGRESS };
        var activeDeployments = deployments.Count(d => activeDeploymentStatuses.Contains(d.Status));
        var todayDeployments = deployments.Count(d => d.DeploymentDate == today && d.Status != DeploymentStatus.CANCELLED);

        var busStatusCounts = buses
            .GroupBy(b => string.IsNullOrEmpty(b.OperationalStatus) ? "AVAILABLE" : b.OperationalStatus)
            .Select(g => new { status = g.Key, count = g.Count() })
            .ToList();

        var expiredLicenses = drivers.Count(d => d.LicenseExpiryDate.HasValue && d.LicenseExpiryDate.Value < today && d.Status != DriverStatus.RETIRED);
        var expiringSoon = drivers.Count(d => d.LicenseExpiryDate.HasValue && d.LicenseExpiryDate.Value >= today && d.LicenseExpiryDate.Value <= today.AddDays(30) && d.Status != DriverStatus.RETIRED);
        var busesUnderMaintenance = buses.Count(b => b.OperationalStatus == "UNDER_MAINTENANCE" || b.OperationalStatus == "OUT_OF_SERVICE");
        var pendingInvestigations = accidents.Count(a => a.Status == AccidentStatus.REPORTED || a.Status == AccidentStatus.UNDER_INVESTIGATION);

        var upcomingDeployments = await _db.Deployments
            .Where(d => d.DeploymentDate >= today && d.Status != DeploymentStatus.CANCELLED && d.Status != DeploymentStatus.COMPLETED)
            .OrderBy(d => d.DeploymentDate).ThenBy(d => d.DepartureTime)
            .Take(10)
            .Select(d => new
            {
                d.Id, d.DeploymentDate, d.DepartureTime, d.Destination, d.Status,
                driver = d.Driver != null ? new { d.Driver.Id, d.Driver.FullName, d.Driver.DriverNumber } : null,
                bus = d.Bus != null ? new { d.Bus.Id, d.Bus.Name, d.Bus.PlateNumber, d.Bus.SideNumber } : null
            })
            .ToListAsync(ct);

        var recentAccidents = await _db.Accidents
            .OrderByDescending(a => a.CreatedAt).Take(5)
            .Select(a => new
            {
                a.Id, a.AccidentNumber, a.AccidentDate, a.Location, a.Status, a.AccidentType,
                bus = a.Bus != null ? new { a.Bus.Id, a.Bus.Name, a.Bus.PlateNumber } : null,
                driver = a.Driver != null ? new { a.Driver.Id, a.Driver.FullName } : null
            })
            .ToListAsync(ct);

        return Ok(new
        {
            totalDrivers = drivers.Count,
            driversOnDuty = drivers.Count(d => d.Status == DriverStatus.ON_DUTY),
            totalBuses = buses.Count,
            availableBuses = buses.Count(b => (b.OperationalStatus ?? "AVAILABLE") == "AVAILABLE" && b.Active),
            activeDeployments,
            todayDeployments,
            reportedAccidents = accidents.Count,
            pendingInvestigations,
            expiredLicenses,
            expiringLicensesSoon = expiringSoon,
            busesUnderMaintenance,
            busStatusCounts,
            upcomingDeployments,
            recentAccidents
        });
    }

    // ---------- Drivers ----------

    [HttpGet("drivers")]
    public async Task<IActionResult> ListDrivers([FromQuery] string? search, [FromQuery] string? status, CancellationToken ct)
    {
        var query = _db.Drivers.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(d => d.FullName.Contains(s) || d.Phone.Contains(s) || d.DriverNumber.Contains(s) || (d.LicenseNumber != null && d.LicenseNumber.Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<DriverStatus>(status, ignoreCase: true, out var st))
            query = query.Where(d => d.Status == st);
        var drivers = await query.OrderBy(d => d.DriverNumber).ToListAsync(ct);
        return Ok(drivers.Select(ToDriverDto));
    }

    [HttpPost("drivers")]
    public async Task<IActionResult> CreateDriver([FromBody] DriverRequest dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.FullName)) return BadRequest(new { message = "Full name is required." });
        if (string.IsNullOrWhiteSpace(dto.Phone)) return BadRequest(new { message = "Phone is required." });

        var count = await _db.Drivers.CountAsync(ct);
        var driverNumber = $"DRV-{(count + 1):D4}";
        while (await _db.Drivers.AnyAsync(d => d.DriverNumber == driverNumber, ct))
            driverNumber = $"DRV-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";

        var driver = new Driver
        {
            Id = Guid.NewGuid(),
            DriverNumber = driverNumber,
            FullName = dto.FullName.Trim(),
            Gender = dto.Gender?.Trim(),
            Phone = dto.Phone.Trim(),
            Address = dto.Address?.Trim(),
            LicenseNumber = dto.LicenseNumber?.Trim(),
            LicenseCategory = dto.LicenseCategory?.Trim(),
            LicenseExpiryDate = dto.LicenseExpiryDate,
            EmploymentDate = dto.EmploymentDate,
            PhotoUrl = dto.PhotoUrl?.Trim(),
            Status = DriverStatus.ACTIVE,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Drivers.Add(driver);
        await _db.SaveChangesAsync(ct);
        return Ok(ToDriverDto(driver));
    }

    [HttpPatch("drivers/{id:guid}")]
    public async Task<IActionResult> UpdateDriver(Guid id, [FromBody] DriverRequest dto, CancellationToken ct)
    {
        var driver = await _db.Drivers.FindAsync(new object[] { id }, ct);
        if (driver is null) return NotFound(new { message = "Driver not found." });
        if (dto.FullName is not null) driver.FullName = dto.FullName.Trim();
        if (dto.Gender is not null) driver.Gender = string.IsNullOrWhiteSpace(dto.Gender) ? null : dto.Gender.Trim();
        if (dto.Phone is not null) driver.Phone = dto.Phone.Trim();
        if (dto.Address is not null) driver.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
        if (dto.LicenseNumber is not null) driver.LicenseNumber = string.IsNullOrWhiteSpace(dto.LicenseNumber) ? null : dto.LicenseNumber.Trim();
        if (dto.LicenseCategory is not null) driver.LicenseCategory = string.IsNullOrWhiteSpace(dto.LicenseCategory) ? null : dto.LicenseCategory.Trim();
        if (dto.LicenseExpiryDate is not null) driver.LicenseExpiryDate = dto.LicenseExpiryDate;
        if (dto.EmploymentDate is not null) driver.EmploymentDate = dto.EmploymentDate;
        if (dto.PhotoUrl is not null) driver.PhotoUrl = string.IsNullOrWhiteSpace(dto.PhotoUrl) ? null : dto.PhotoUrl.Trim();
        if (dto.Status is not null)
        {
            if (!Enum.TryParse<DriverStatus>(dto.Status, ignoreCase: true, out var st))
                return BadRequest(new { message = "Invalid status." });
            driver.Status = st;
        }
        driver.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(ToDriverDto(driver));
    }

    private static object ToDriverDto(Driver d) => new
    {
        d.Id, d.DriverNumber, d.FullName, d.Gender, d.Phone, d.Address,
        d.LicenseNumber, d.LicenseCategory, d.LicenseExpiryDate, d.EmploymentDate,
        d.PhotoUrl, Status = d.Status.ToString(), d.CreatedAt, d.UpdatedAt
    };

    // ---------- Buses (transport view with operational fields) ----------

    [HttpGet("buses")]
    public async Task<IActionResult> ListTransportBuses(CancellationToken ct)
    {
        if (AuthUser?.Role != "TRANSPORT_MANAGER") return Forbid();
        var buses = await _db.Buses.OrderBy(b => b.SideNumber).ToListAsync(ct);
        return Ok(buses.Select(b => new
        {
            b.Id, b.Name, b.SideNumber, b.PlateNumber, BusType = b.BusType.ToString(), b.Direction, b.Route,
            b.StartLocation, b.Destination,
            b.Capacity, b.DriverFullName, b.DriverPhone, b.Active,
            b.Model, b.Manufacturer, b.ManufacturingYear, b.FuelType,
            b.InsuranceExpiryDate, b.InspectionDate, b.CurrentMileage,
            OperationalStatus = b.OperationalStatus ?? (b.Active ? "AVAILABLE" : "OUT_OF_SERVICE"),
            b.CreatedAt, b.UpdatedAt
        }));
    }

    [HttpPost("buses")]
    public async Task<IActionResult> CreateTransportBus([FromBody] TransportBusRequest dto, CancellationToken ct)
    {
        if (AuthUser?.Role != "TRANSPORT_MANAGER") return Forbid();
        if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.PlateNumber))
            return BadRequest(new { message = "Name and plate number are required." });
        if (!Enum.TryParse<BusType>(dto.BusType, ignoreCase: true, out var busType)) busType = BusType.STANDARD;
        var bus = new Bus
        {
            Id = Guid.NewGuid(),
            Name = dto.Name.Trim(),
            SideNumber = (dto.SideNumber ?? "").Trim(),
            PlateNumber = dto.PlateNumber.Trim(),
            BusType = busType,
            Direction = string.IsNullOrWhiteSpace(dto.Direction) ? null : dto.Direction.Trim().ToUpperInvariant(),
            Route = dto.Route?.Trim() ?? "",
            StartLocation = string.IsNullOrWhiteSpace(dto.StartLocation) ? null : dto.StartLocation.Trim(),
            Destination = string.IsNullOrWhiteSpace(dto.Destination) ? null : dto.Destination.Trim(),
            Capacity = dto.Capacity.GetValueOrDefault() > 0 ? dto.Capacity.Value : 60,
            DriverFullName = dto.DriverFullName?.Trim(),
            DriverPhone = dto.DriverPhone?.Trim(),
            Active = true,
            Model = dto.Model?.Trim(),
            Manufacturer = dto.Manufacturer?.Trim(),
            ManufacturingYear = dto.ManufacturingYear,
            FuelType = dto.FuelType?.Trim(),
            InsuranceExpiryDate = dto.InsuranceExpiryDate,
            InspectionDate = dto.InspectionDate,
            CurrentMileage = dto.CurrentMileage,
            OperationalStatus = string.IsNullOrWhiteSpace(dto.OperationalStatus) ? "AVAILABLE" : dto.OperationalStatus.Trim().ToUpperInvariant(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Buses.Add(bus);
        await _db.SaveChangesAsync(ct);
        return Ok(bus);
    }

    [HttpPatch("buses/{id:guid}")]
    public async Task<IActionResult> UpdateTransportBus(Guid id, [FromBody] TransportBusRequest dto, CancellationToken ct)
    {
        if (AuthUser?.Role != "TRANSPORT_MANAGER") return Forbid();
        var bus = await _db.Buses.FindAsync(new object[] { id }, ct);
        if (bus is null) return NotFound(new { message = "Bus not found." });
        if (dto.Name is not null) bus.Name = dto.Name.Trim();
        if (dto.SideNumber is not null) bus.SideNumber = dto.SideNumber.Trim();
        if (dto.PlateNumber is not null) bus.PlateNumber = dto.PlateNumber.Trim();
        if (dto.BusType is not null && Enum.TryParse<BusType>(dto.BusType, ignoreCase: true, out var bt)) bus.BusType = bt;
        if (dto.Direction is not null) bus.Direction = string.IsNullOrWhiteSpace(dto.Direction) ? null : dto.Direction.Trim().ToUpperInvariant();
        if (dto.Route is not null) bus.Route = dto.Route.Trim();
        if (dto.StartLocation is not null) bus.StartLocation = string.IsNullOrWhiteSpace(dto.StartLocation) ? null : dto.StartLocation.Trim();
        if (dto.Destination is not null) bus.Destination = string.IsNullOrWhiteSpace(dto.Destination) ? null : dto.Destination.Trim();
        if (dto.Capacity.HasValue) bus.Capacity = dto.Capacity.Value;
        if (dto.DriverFullName is not null) bus.DriverFullName = string.IsNullOrWhiteSpace(dto.DriverFullName) ? null : dto.DriverFullName.Trim();
        if (dto.DriverPhone is not null) bus.DriverPhone = string.IsNullOrWhiteSpace(dto.DriverPhone) ? null : dto.DriverPhone.Trim();
        if (dto.Active.HasValue) bus.Active = dto.Active.Value;
        if (dto.Model is not null) bus.Model = string.IsNullOrWhiteSpace(dto.Model) ? null : dto.Model.Trim();
        if (dto.Manufacturer is not null) bus.Manufacturer = string.IsNullOrWhiteSpace(dto.Manufacturer) ? null : dto.Manufacturer.Trim();
        if (dto.ManufacturingYear.HasValue) bus.ManufacturingYear = dto.ManufacturingYear;
        if (dto.FuelType is not null) bus.FuelType = string.IsNullOrWhiteSpace(dto.FuelType) ? null : dto.FuelType.Trim();
        if (dto.InsuranceExpiryDate.HasValue) bus.InsuranceExpiryDate = dto.InsuranceExpiryDate;
        if (dto.InspectionDate.HasValue) bus.InspectionDate = dto.InspectionDate;
        if (dto.CurrentMileage.HasValue) bus.CurrentMileage = dto.CurrentMileage;
        if (dto.OperationalStatus is not null) bus.OperationalStatus = string.IsNullOrWhiteSpace(dto.OperationalStatus) ? null : dto.OperationalStatus.Trim().ToUpperInvariant();
        bus.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(bus);
    }
}

public class DriverRequest
{
    public string? FullName { get; set; }
    public string? Gender { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? LicenseNumber { get; set; }
    public string? LicenseCategory { get; set; }
    public DateOnly? LicenseExpiryDate { get; set; }
    public DateOnly? EmploymentDate { get; set; }
    public string? PhotoUrl { get; set; }
    public string? Status { get; set; }
}

public class TransportBusRequest
{
    public string? Name { get; set; }
    public string? SideNumber { get; set; }
    public string? PlateNumber { get; set; }
    public string? BusType { get; set; }
    public string? Direction { get; set; }
    public string? Route { get; set; }
    public string? StartLocation { get; set; }
    public string? Destination { get; set; }
    public int? Capacity { get; set; }
    public string? DriverFullName { get; set; }
    public string? DriverPhone { get; set; }
    public bool? Active { get; set; }
    public string? Model { get; set; }
    public string? Manufacturer { get; set; }
    public int? ManufacturingYear { get; set; }
    public string? FuelType { get; set; }
    public DateOnly? InsuranceExpiryDate { get; set; }
    public DateOnly? InspectionDate { get; set; }
    public int? CurrentMileage { get; set; }
    public string? OperationalStatus { get; set; }
}
