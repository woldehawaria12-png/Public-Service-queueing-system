using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BusQueue.Api.Data;
using BusQueue.Api.Push;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using MimeKit;

namespace BusQueue.Api.Notifications;

public class NotificationsService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpFactory;
    private readonly PushService _push;

    public NotificationsService(AppDbContext db, IConfiguration config, IHttpClientFactory httpFactory, PushService push)
    {
        _db = db;
        _config = config;
        _httpFactory = httpFactory;
        _push = push;
    }

    public virtual async Task NotifyAsync(Guid userId, string title, string message, string? link = null, CancellationToken ct = default)
    {
        _db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = title,
            Message = message,
            Link = link,
            Read = false,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);
        await TrySendEmailAsync(userId, title, message, ct);
        await TrySendSmsAsync(userId, message, ct);
        await _push.SendToUsersAsync(new[] { userId }, title, message, link, ct);
    }

    public virtual async Task NotifyManyAsync(IEnumerable<Guid> userIds, string title, string message, string? link = null, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        foreach (var uid in userIds)
        {
            _db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = uid,
                Title = title,
                Message = message,
                Link = link,
                Read = false,
                CreatedAt = now
            });
        }
        await _db.SaveChangesAsync(ct);
        await _push.SendToUsersAsync(userIds, title, message, link, ct);
    }

    private async Task TrySendEmailAsync(Guid userId, string title, string message, CancellationToken ct)
    {
        var host = _config["SMTP_HOST"] ?? Environment.GetEnvironmentVariable("SMTP_HOST");
        if (string.IsNullOrEmpty(host)) return;
        try
        {
            var user = await _db.Users.Where(u => u.Id == userId).Select(u => new { u.Phone }).FirstOrDefaultAsync(ct);
            if (user is null) return;
            var email = $"{user.Phone}@busqueue.local";
            var port = int.TryParse(_config["SMTP_PORT"] ?? Environment.GetEnvironmentVariable("SMTP_PORT"), out var p) ? p : 587;
            var from = _config["SMTP_FROM"] ?? Environment.GetEnvironmentVariable("SMTP_FROM") ?? "noreply@busqueue.local";
            var userName = _config["SMTP_USER"] ?? Environment.GetEnvironmentVariable("SMTP_USER");
            var pass = _config["SMTP_PASS"] ?? Environment.GetEnvironmentVariable("SMTP_PASS");

            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress("Bus Queue", from));
            mime.To.Add(MailboxAddress.Parse(email));
            mime.Subject = title;
            mime.Body = new TextPart("plain") { Text = message };

            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(host, port, SecureSocketOptions.StartTls, ct);
            if (!string.IsNullOrEmpty(userName)) await smtp.AuthenticateAsync(userName, pass ?? "", ct);
            await smtp.SendAsync(mime, ct);
            await smtp.DisconnectAsync(true, ct);
        }
        catch { /* email is best-effort */ }
    }

    private async Task TrySendSmsAsync(Guid userId, string message, CancellationToken ct)
    {
        var webhook = _config["SMS_WEBHOOK_URL"] ?? Environment.GetEnvironmentVariable("SMS_WEBHOOK_URL");
        if (string.IsNullOrEmpty(webhook)) return;
        try
        {
            var user = await _db.Users.Where(u => u.Id == userId).Select(u => new { u.Phone }).FirstOrDefaultAsync(ct);
            if (user is null) return;
            var client = _httpFactory.CreateClient();
            var payload = JsonSerializer.Serialize(new { to = user.Phone, message });
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            await client.PostAsync(webhook, content, ct);
        }
        catch { /* sms is best-effort */ }
    }
}
