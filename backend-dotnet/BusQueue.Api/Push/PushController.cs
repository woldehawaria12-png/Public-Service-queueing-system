using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Push;

[ApiController]
[Route("api/push")]
public class PushController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly PushService _push;

    public PushController(AppDbContext db, PushService push)
    {
        _db = db;
        _push = push;
    }

    private AuthUser? AuthUser => CurrentUser.From(HttpContext);

    [HttpGet("vapid-key")]
    [AllowAnonymous]
    public async Task<IActionResult> VapidKey(CancellationToken ct)
    {
        var key = await _push.GetPublicKeyAsync(ct);
        return Ok(new { publicKey = key });
    }

    [HttpPost("subscribe")]
    [Authorize]
    public async Task<IActionResult> Subscribe([FromBody] SubscribeRequest dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Endpoint) || string.IsNullOrWhiteSpace(dto.P256dh) || string.IsNullOrWhiteSpace(dto.Auth))
            return BadRequest(new { message = "Invalid subscription." });

        var existing = await _db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == dto.Endpoint, ct);
        if (existing is not null)
        {
            existing.P256dh = dto.P256dh;
            existing.Auth = dto.Auth;
            existing.UserId = AuthUser?.Id ?? existing.UserId;
        }
        else
        {
            _db.PushSubscriptions.Add(new PushSubscription
            {
                Id = Guid.NewGuid(),
                Endpoint = dto.Endpoint,
                P256dh = dto.P256dh,
                Auth = dto.Auth,
                UserId = AuthUser?.Id,
                CreatedAt = DateTime.UtcNow
            });
        }
        await _db.SaveChangesAsync(ct);
        return Ok(new { ok = true });
    }

    [HttpPost("test")]
    [Authorize]
    public async Task<IActionResult> Test(CancellationToken ct)
    {
        if (AuthUser is null) return Unauthorized();
        await _push.SendToUsersAsync(new[] { AuthUser.Id }, "🧪 የማሳወቂያ ሙከራ", "ይህ የሙከራ ማሳወቂያ ነው። ከዚህ በኋላ ሁሉም ማሳወቂያዎች ይደርሱዎታል።", "/", ct);
        return Ok(new { ok = true });
    }

    [HttpPost("unsubscribe")]
    [Authorize]
    public async Task<IActionResult> Unsubscribe([FromBody] UnsubscribeRequest dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Endpoint)) return BadRequest(new { message = "Endpoint is required." });
        var sub = await _db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == dto.Endpoint, ct);
        if (sub is not null)
        {
            _db.PushSubscriptions.Remove(sub);
            await _db.SaveChangesAsync(ct);
        }
        return Ok(new { ok = true });
    }
}

public class SubscribeRequest
{
    public string Endpoint { get; set; } = "";
    public string P256dh { get; set; } = "";
    public string Auth { get; set; } = "";
}

public class UnsubscribeRequest
{
    public string Endpoint { get; set; } = "";
}
