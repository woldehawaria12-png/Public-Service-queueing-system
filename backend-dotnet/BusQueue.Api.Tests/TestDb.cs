using System.Security.Claims;
using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using BusQueue.Api.Notifications;
using BusQueue.Api.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Tests;

public static class TestDb
{
    public static AppDbContext Create()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }

    public static User MakeUser(UserRole role, string phone = "0911000000") => new()
    {
        Id = Guid.NewGuid(), FullName = "Test User", Phone = phone,
        Organization = "Org", PasswordHash = "x", Role = role,
        Status = UserStatus.ACTIVE, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
    };

    public static Bus MakeBus() => new()
    {
        Id = Guid.NewGuid(), Name = "Bus 1", SideNumber = "001", PlateNumber = "ABC-123",
        BusType = BusType.STANDARD, Route = "Route 1", Capacity = 60,
        Active = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
    };

    public static ComplaintCategory MakeCategory() => new()
    {
        Id = Guid.NewGuid(), Name = "Service", Subcategories = "[]", Active = true, CreatedAt = DateTime.UtcNow
    };

    public static Complaint MakeComplaint(User passenger, ComplaintCategory cat, Bus? bus = null, User? driver = null, User? assignee = null, ComplaintStatus status = ComplaintStatus.SUBMITTED) => new()
    {
        Id = Guid.NewGuid(), ComplaintNumber = $"CMP-20261212-{Random.Shared.Next(1000, 9999)}",
        Pin = "123456", Subject = "Test complaint", Description = "This is a test complaint description.",
        CategoryId = cat.Id, PassengerId = passenger.Id, BusId = bus?.Id, DriverId = driver?.Id,
        AssignedToId = assignee?.Id, Status = status, Severity = ComplaintSeverity.MEDIUM,
        Priority = ComplaintPriority.NORMAL, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
    };

    public static void SetUser<T>(T controller, Guid userId, UserRole role) where T : ControllerBase
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role.ToString()),
            new Claim("sub", userId.ToString()),
            new Claim("role", role.ToString())
        };
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
            }
        };
    }
}

public class FakeNotifications : NotificationsService
{
    public List<(Guid UserId, string Title, string Message, string? Link)> Sent { get; } = new();
    public List<(IEnumerable<Guid> UserIds, string Title, string Message, string? Link)> SentMany { get; } = new();

    public FakeNotifications() : base(null!, null!, null!) { }

    public override Task NotifyAsync(Guid userId, string title, string message, string? link = null, CancellationToken ct = default)
    {
        Sent.Add((userId, title, message, link));
        return Task.CompletedTask;
    }

    public override Task NotifyManyAsync(IEnumerable<Guid> userIds, string title, string message, string? link = null, CancellationToken ct = default)
    {
        SentMany.Add((userIds.ToList(), title, message, link));
        return Task.CompletedTask;
    }
}

public class FakeStorage : UploadStorage
{
    public FakeStorage() : base(null!, null!) { }
    public override Task<string> SaveAsync(IFormFile file, string[] allowedExtensions, long maxBytes, CancellationToken ct = default)
        => Task.FromResult($"fake{Path.GetExtension(file.FileName)}");
    public override string PublicUrl(string filename) => $"/uploads/{filename}";
}
