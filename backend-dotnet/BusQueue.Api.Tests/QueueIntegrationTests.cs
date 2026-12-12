using BusQueue.Api.Data;
using BusQueue.Api.Queues;
using Xunit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BusQueue.Api.Tests;

// These tests require a real PostgreSQL database because queue creation relies on
// SELECT ... FOR UPDATE row locking, which the InMemory provider cannot emulate.
// Set TEST_DATABASE_URL to a scratch database (never production) to run them.
public class QueueIntegrationTests
{
    private static string? ConnStr => Environment.GetEnvironmentVariable("TEST_DATABASE_URL");

    private static bool Skip() => string.IsNullOrEmpty(ConnStr);

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnStr!)
            .Options;
        return new AppDbContext(options);
    }

    private static async Task Seed(AppDbContext db)
    {
        var passenger = TestDb.MakeUser(UserRole.PASSENGER, $"09{Random.Shared.Next(10000000, 99999999)}");
        var bus = TestDb.MakeBus();
        db.Users.Add(passenger);
        db.Buses.Add(bus);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Cooldown_Blocks_Second_Queue_Within_11_Hours()
    {
        if (Skip()) return;
        await using var db = CreateDb();
        await Seed(db);
        var passenger = await db.Users.FirstAsync(u => u.Role == UserRole.PASSENGER);
        var bus = await db.Buses.FirstAsync();
        var ctrl = new QueuesController(db);

        var first = await ctrl.Create(new CreateQueueRequest { BusId = bus.Id.ToString(), PassengerId = passenger.Id.ToString() }, CancellationToken.None);
        Assert.IsType<OkObjectResult>(first);

        var second = await ctrl.Create(new CreateQueueRequest { BusId = bus.Id.ToString(), PassengerId = passenger.Id.ToString() }, CancellationToken.None);
        var obj = Assert.IsType<ObjectResult>(second);
        Assert.Equal(409, obj.StatusCode);
        Assert.Contains("11 hours", System.Text.Json.JsonSerializer.Serialize(obj.Value));
    }

    [Fact]
    public async Task Queue_Numbers_Are_Sequential_And_Not_Reused()
    {
        if (Skip()) return;
        await using var db = CreateDb();
        await Seed(db);
        var bus = await db.Buses.FirstAsync();
        var passengers = Enumerable.Range(0, 3).Select(i => TestDb.MakeUser(UserRole.PASSENGER, $"08{i}{Random.Shared.Next(1000000, 9999999)}")).ToList();
        db.Users.AddRange(passengers);
        await db.SaveChangesAsync();
        var ctrl = new QueuesController(db);

        var numbers = new List<int>();
        foreach (var p in passengers)
        {
            var res = await ctrl.Create(new CreateQueueRequest { BusId = bus.Id.ToString(), PassengerId = p.Id.ToString() }, CancellationToken.None);
            var ok = Assert.IsType<OkObjectResult>(res);
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            numbers.Add(doc.RootElement.GetProperty("QueueNumber").GetInt32());
        }

        Assert.Equal(new[] { 1, 2, 3 }, numbers.OrderBy(n => n).ToArray());
    }

    [Fact]
    public async Task Concurrent_Creates_Do_Not_Exceed_Cap_Or_Duplicate_Numbers()
    {
        if (Skip()) return;
        await using var db = CreateDb();
        await Seed(db);
        var bus = await db.Buses.FirstAsync();
        var passengers = Enumerable.Range(0, 10).Select(i => TestDb.MakeUser(UserRole.PASSENGER, $"07{i}{Random.Shared.Next(1000000, 9999999)}")).ToList();
        db.Users.AddRange(passengers);
        await db.SaveChangesAsync();

        var ctrl = new QueuesController(db);
        var tasks = passengers.Select(p => ctrl.Create(
            new CreateQueueRequest { BusId = bus.Id.ToString(), PassengerId = p.Id.ToString() },
            CancellationToken.None)).ToList();
        var results = await Task.WhenAll(tasks);

        var okCount = results.Count(r => r is OkObjectResult);
        var numbers = new List<int>();
        foreach (var r in results.OfType<OkObjectResult>())
        {
            var json = System.Text.Json.JsonSerializer.Serialize(r.Value);
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            numbers.Add(doc.RootElement.GetProperty("QueueNumber").GetInt32());
        }

        Assert.Equal(okCount, numbers.Count);
        Assert.Equal(numbers.Count, numbers.Distinct().Count()); // no duplicates
        Assert.True(numbers.All(n => n >= 1 && n <= 60));
    }
}
