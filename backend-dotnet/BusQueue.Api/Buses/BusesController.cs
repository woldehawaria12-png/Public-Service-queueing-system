using BusQueue.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Buses;

[ApiController]
[Route("api/buses")]
public class BusesController : ControllerBase
{
    private readonly AppDbContext _db;
    public BusesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var buses = await _db.Buses
            .Where(b => b.Active)
            .OrderBy(b => b.SideNumber)
            .ToListAsync(ct);
        return Ok(buses);
    }
}
