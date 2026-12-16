using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusQueue.Api.Data;
using Microsoft.EntityFrameworkCore;
using WebPush;

namespace BusQueue.Api.Push;

public class PushService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<PushService> _logger;
    private readonly WebPushClient _client = new();
    private string? _publicKey;
    private string? _privateKey;

    public PushService(AppDbContext db, IConfiguration config, ILogger<PushService> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    private static string Base64Url(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private async Task EnsureVapidKeysAsync(CancellationToken ct)
    {
        if (_publicKey is not null) return;

        var envPublic = _config["VAPID_PUBLIC_KEY"] ?? Environment.GetEnvironmentVariable("VAPID_PUBLIC_KEY");
        var envPrivate = _config["VAPID_PRIVATE_KEY"] ?? Environment.GetEnvironmentVariable("VAPID_PRIVATE_KEY");
        if (!string.IsNullOrEmpty(envPublic) && !string.IsNullOrEmpty(envPrivate))
        {
            _publicKey = envPublic;
            _privateKey = envPrivate;
            return;
        }

        var conn = _db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync(ct);
        string? dbPublic = null, dbPrivate = null;
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"SELECT ""publicKey"", ""privateKey"" FROM ""PushVapidKey"" LIMIT 1";
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct))
            {
                dbPublic = reader.GetString(0);
                dbPrivate = reader.GetString(1);
            }
        }
        if (!string.IsNullOrEmpty(dbPublic) && !string.IsNullOrEmpty(dbPrivate))
        {
            _publicKey = dbPublic;
            _privateKey = dbPrivate;
            return;
        }

        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pub = ecdsa.ExportParameters(false);
        var priv = ecdsa.ExportParameters(true);
        var publicBytes = new byte[65];
        publicBytes[0] = 0x04;
        Pad(pub.Q.X!, publicBytes, 1);
        Pad(pub.Q.Y!, publicBytes, 33);
        var privateBytes = new byte[32];
        Pad(priv.D!, privateBytes, 0);
        _publicKey = Base64Url(publicBytes);
        _privateKey = Base64Url(privateBytes);

        await _db.Database.ExecuteSqlRawAsync(
            @"INSERT INTO ""PushVapidKey"" (""id"", ""publicKey"", ""privateKey"", ""createdAt"")
              VALUES (true, {0}, {1}, now()) ON CONFLICT (""id"") DO NOTHING",
            new object?[] { _publicKey, _privateKey }, ct);
    }

    private static void Pad(byte[] source, byte[] dest, int offset)
    {
        var start = Math.Max(0, source.Length - (dest.Length - offset));
        Array.Copy(source, start, dest, offset, Math.Min(source.Length, dest.Length - offset));
    }

    public async Task<string> GetPublicKeyAsync(CancellationToken ct = default)
    {
        await EnsureVapidKeysAsync(ct);
        return _publicKey!;
    }

    public async Task SendToUsersAsync(IEnumerable<Guid> userIds, string title, string message, string? link, CancellationToken ct = default)
    {
        try
        {
            await EnsureVapidKeysAsync(ct);
            var ids = userIds.Distinct().ToList();
            if (ids.Count == 0) return;
            var subs = await _db.PushSubscriptions.Where(s => s.UserId != null && ids.Contains(s.UserId.Value)).ToListAsync(ct);
            if (subs.Count == 0) return;

            var payload = JsonSerializer.Serialize(new { title, body = message, url = string.IsNullOrEmpty(link) ? "/" : link });
            var vapid = new VapidDetails(
                _config["VAPID_SUBJECT"] ?? Environment.GetEnvironmentVariable("VAPID_SUBJECT") ?? "mailto:admin@busqueue.local",
                _publicKey!, _privateKey!);

            foreach (var sub in subs)
            {
                try
                {
                    await _client.SendNotificationAsync(
                        new WebPush.PushSubscription(sub.Endpoint, sub.P256dh, sub.Auth),
                        payload, vapid, ct);
                }
                catch (WebPushException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound || ex.StatusCode == System.Net.HttpStatusCode.Gone)
                {
                    _db.PushSubscriptions.Remove(sub);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Push send failed for subscription {Id}", sub.Id);
                }
            }
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Push notification batch failed");
        }
    }
}
