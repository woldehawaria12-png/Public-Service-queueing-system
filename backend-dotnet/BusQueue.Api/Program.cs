using System.Text.Json.Serialization;
using System.Text;
using System.Threading.RateLimiting;
using BusQueue.Api.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    connectionString = Environment.GetEnvironmentVariable("DATABASE_URL");
}
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("DATABASE_URL is not configured.");
}

// Railway/Heroku-style postgres URLs need conversion to Npgsql format.
if (connectionString.StartsWith("postgres://") || connectionString.StartsWith("postgresql://"))
{
    connectionString = ToNpgsqlConnectionString(connectionString);
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

var jwtSecret = builder.Configuration["JWT_SECRET"];
if (string.IsNullOrWhiteSpace(jwtSecret))
{
    jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
}
if (string.IsNullOrWhiteSpace(jwtSecret))
{
    throw new InvalidOperationException("JWT_SECRET is not configured.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<BusQueue.Api.Auth.JwtTokenService>();
builder.Services.AddSingleton<BusQueue.Api.Storage.UploadStorage>();
builder.Services.AddScoped<BusQueue.Api.Notifications.NotificationsService>();
builder.Services.AddScoped<BusQueue.Api.Push.PushService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim()
                ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

// Ensure the Announcement table exists (Prisma-managed DB has no migrations for it).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BusQueue.Api.Data.AppDbContext>();
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""Announcement"" (
            ""id"" uuid NOT NULL PRIMARY KEY,
            ""title"" text NOT NULL,
            ""message"" text NOT NULL,
            ""active"" boolean NOT NULL DEFAULT true,
            ""createdAt"" timestamp with time zone NOT NULL,
            ""createdById"" uuid NULL
        );");
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""User"" ADD COLUMN IF NOT EXISTS ""institutionPhotoUrl"" text;");
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""User"" ADD COLUMN IF NOT EXISTS ""gender"" varchar(20) NULL;
        ALTER TABLE ""User"" ADD COLUMN IF NOT EXISTS ""phoneNumber"" varchar(20) NULL;");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""PublicServiceReport"" (
            ""id"" uuid NOT NULL PRIMARY KEY,
            ""reportNumber"" text NOT NULL,
            ""reportType"" text NOT NULL,
            ""fullName"" text NOT NULL,
            ""phoneNumber"" varchar(20) NOT NULL,
            ""publicBusId"" text NULL,
            ""institutionName"" text NOT NULL,
            ""location"" text NULL,
            ""description"" text NOT NULL,
            ""attachmentUrl"" text NULL,
            ""status"" text NOT NULL DEFAULT 'SUBMITTED',
            ""investigationNote"" text NULL,
            ""resolution"" text NULL,
            ""createdAt"" timestamp with time zone NOT NULL,
            ""updatedAt"" timestamp with time zone NOT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PublicServiceReport_reportNumber"" ON ""PublicServiceReport"" (""reportNumber"");");
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""PublicServiceReport"" ADD COLUMN IF NOT EXISTS ""appointmentDate"" timestamp with time zone NULL;
        ALTER TABLE ""PublicServiceReport"" ADD COLUMN IF NOT EXISTS ""appointmentTime"" text NULL;
        ALTER TABLE ""PublicServiceReport"" ADD COLUMN IF NOT EXISTS ""appointmentLocation"" text NULL;");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""AnnouncementLike"" (
            ""id"" uuid NOT NULL PRIMARY KEY,
            ""announcementId"" uuid NOT NULL,
            ""userId"" uuid NOT NULL,
            ""createdAt"" timestamp with time zone NOT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_AnnouncementLike_announcementId_userId"" ON ""AnnouncementLike"" (""announcementId"", ""userId"");");
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""Announcement"" ADD COLUMN IF NOT EXISTS ""photoUrl"" text NULL;");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""AnnouncementComment"" (
            ""id"" uuid NOT NULL PRIMARY KEY,
            ""announcementId"" uuid NOT NULL,
            ""userId"" uuid NOT NULL,
            ""text"" text NOT NULL,
            ""createdAt"" timestamp with time zone NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ""IX_AnnouncementComment_announcementId"" ON ""AnnouncementComment"" (""announcementId"");");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""PublicBusIdRequest"" (
            ""id"" uuid NOT NULL PRIMARY KEY,
            ""requestNumber"" text NOT NULL,
            ""fullName"" text NOT NULL,
            ""phone"" varchar(20) NOT NULL,
            ""institution"" text NOT NULL,
            ""reason"" text NOT NULL,
            ""status"" text NOT NULL DEFAULT 'PENDING_ORG_HEAD',
            ""appointmentDate"" timestamp with time zone NULL,
            ""appointmentTime"" text NULL,
            ""appointmentLocation"" text NULL,
            ""createdAt"" timestamp with time zone NOT NULL,
            ""updatedAt"" timestamp with time zone NOT NULL,
            ""approvedById"" uuid NULL,
            ""recordOfficerId"" uuid NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PublicBusIdRequest_requestNumber"" ON ""PublicBusIdRequest"" (""requestNumber"");");
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""PublicBusIdRequest"" ADD COLUMN IF NOT EXISTS ""attachmentUrl"" text NULL;");
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""direction"" text NULL;");
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""User"" ADD COLUMN IF NOT EXISTS ""assignedBusId"" uuid NULL;");
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""User"" ADD COLUMN IF NOT EXISTS ""assignedSiteAdminId"" uuid NULL;");
    db.Database.ExecuteSqlRaw(@"
        UPDATE ""User"" SET ""role"" = 'SITE_ADMIN', ""updatedAt"" = now() WHERE ""role"" = 'SUPERVISOR';");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""QueueSetting"" (
            ""key"" text NOT NULL PRIMARY KEY,
            ""value"" text NOT NULL
        );");
    var windowStart = db.Database.SqlQuery<string>($"SELECT \"value\" AS \"Value\" FROM \"QueueSetting\" WHERE \"key\" = 'registrationWindowStartUtc'").FirstOrDefault();
    if (windowStart is null)
    {
        var start = Environment.GetEnvironmentVariable("QUEUE_WINDOW_START_UTC");
        var startUtc = DateTimeOffset.TryParse(start, out var parsed) ? parsed.UtcDateTime : DateTime.UtcNow.AddHours(34);
        db.Database.ExecuteSqlRaw(@"INSERT INTO ""QueueSetting"" (""key"", ""value"") VALUES ('registrationWindowStartUtc', {0})", startUtc.ToString("O"));
    }

    // PSTS public ID for queue entries.
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""Queue"" ADD COLUMN IF NOT EXISTS ""publicId"" text;
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Queue_publicId"" ON ""Queue""(""publicId"") WHERE ""publicId"" IS NOT NULL;");
    var publicIdSeq = db.Database.SqlQuery<string>($"SELECT \"value\" AS \"Value\" FROM \"QueueSetting\" WHERE \"key\" = 'publicIdSeq'").FirstOrDefault();
    if (publicIdSeq is null)
    {
        var existing = db.Queues.Count(q => q.PublicId != null);
        db.Database.ExecuteSqlRaw(@"INSERT INTO ""QueueSetting"" (""key"", ""value"") VALUES ('publicIdSeq', {0})", existing.ToString());
    }
    var missingPublicIds = await db.Queues.Where(q => q.PublicId == null).OrderBy(q => q.CreatedAt).ToListAsync();
    if (missingPublicIds.Count > 0)
    {
        var seqText = db.Database.SqlQuery<string>($"SELECT \"value\" AS \"Value\" FROM \"QueueSetting\" WHERE \"key\" = 'publicIdSeq'").First();
        var seq = long.Parse(seqText);
        foreach (var q in missingPublicIds)
        {
            seq++;
            q.PublicId = $"PSTS-{seq:D6}";
        }
        db.Database.ExecuteSqlRaw(@"UPDATE ""QueueSetting"" SET ""value"" = {0} WHERE ""key"" = 'publicIdSeq'", seq.ToString());
        await db.SaveChangesAsync();
    }

    // Seed the default SUPER_ADMIN account (static, created once).
    var superPhone = Environment.GetEnvironmentVariable("SUPER_ADMIN_PHONE") ?? "90000000";
    var superPassword = Environment.GetEnvironmentVariable("SUPER_ADMIN_PASSWORD") ?? "SuperAdmin@123";
    if (!db.Users.Any(u => u.Role == BusQueue.Api.Data.UserRole.SUPER_ADMIN))
    {
        db.Users.Add(new BusQueue.Api.Data.User
        {
            Id = Guid.NewGuid(),
            FullName = "Super Admin",
            Phone = superPhone,
            Organization = "System",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(superPassword, 10),
            Role = BusQueue.Api.Data.UserRole.SUPER_ADMIN,
            Status = BusQueue.Api.Data.UserStatus.ACTIVE,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        db.SaveChanges();
    }
    db.Database.ExecuteSqlRaw(@"
        UPDATE ""User"" SET ""phone"" = '80123456', ""updatedAt"" = now()
        WHERE ""id"" = (SELECT ""id"" FROM ""User"" WHERE ""role"" = 'ADMIN' ORDER BY ""createdAt"" LIMIT 1)
          AND ""phone"" <> '80123456'
          AND NOT EXISTS (SELECT 1 FROM ""User"" u WHERE u.""phone"" = '80123456');");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""PushSubscription"" (
            ""id"" uuid NOT NULL,
            ""endpoint"" text NOT NULL,
            ""p256dh"" text NOT NULL,
            ""auth"" text NOT NULL,
            ""userId"" uuid NULL,
            ""createdAt"" timestamp with time zone NOT NULL,
            CONSTRAINT ""PK_PushSubscription"" PRIMARY KEY (""id"")
        );
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PushSubscription_endpoint"" ON ""PushSubscription"" (""endpoint"");
        CREATE TABLE IF NOT EXISTS ""PushVapidKey"" (
            ""id"" boolean NOT NULL,
            ""publicKey"" text NOT NULL,
            ""privateKey"" text NOT NULL,
            ""createdAt"" timestamp with time zone NOT NULL,
            CONSTRAINT ""PK_PushVapidKey"" PRIMARY KEY (""id"")
        );");

    // Transport Management module tables
    db.Database.ExecuteSqlRaw(@"
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""model"" text NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""manufacturer"" text NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""manufacturingYear"" integer NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""fuelType"" text NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""insuranceExpiryDate"" date NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""inspectionDate"" date NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""currentMileage"" integer NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""operationalStatus"" text NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""startLocation"" text NULL;
        ALTER TABLE ""Bus"" ADD COLUMN IF NOT EXISTS ""destination"" text NULL;");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""Driver"" (
            ""id"" uuid NOT NULL PRIMARY KEY,
            ""driverNumber"" text NOT NULL,
            ""fullName"" text NOT NULL,
            ""gender"" text NULL,
            ""phone"" text NOT NULL,
            ""address"" text NULL,
            ""licenseNumber"" text NULL,
            ""licenseCategory"" text NULL,
            ""licenseExpiryDate"" date NULL,
            ""employmentDate"" date NULL,
            ""photoUrl"" text NULL,
            ""status"" text NOT NULL,
            ""createdAt"" timestamp with time zone NOT NULL,
            ""updatedAt"" timestamp with time zone NOT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Driver_driverNumber"" ON ""Driver"" (""driverNumber"");");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""Accident"" (
            ""id"" uuid NOT NULL PRIMARY KEY,
            ""accidentNumber"" text NOT NULL,
            ""busId"" uuid NOT NULL,
            ""driverId"" uuid NULL,
            ""accidentDate"" date NOT NULL,
            ""accidentTime"" text NULL,
            ""location"" text NOT NULL,
            ""description"" text NULL,
            ""accidentType"" text NULL,
            ""injuryInfo"" text NULL,
            ""propertyDamage"" text NULL,
            ""estimatedCost"" numeric(12,2) NULL,
            ""policeReport"" text NULL,
            ""evidenceUrl"" text NULL,
            ""status"" text NOT NULL,
            ""investigationResult"" text NULL,
            ""resolution"" text NULL,
            ""investigatorId"" uuid NULL,
            ""createdAt"" timestamp with time zone NOT NULL,
            ""updatedAt"" timestamp with time zone NOT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Accident_accidentNumber"" ON ""Accident"" (""accidentNumber"");");
    db.Database.ExecuteSqlRaw(@"
        CREATE TABLE IF NOT EXISTS ""Deployment"" (
            ""id"" uuid NOT NULL PRIMARY KEY,
            ""deploymentDate"" date NOT NULL,
            ""driverId"" uuid NOT NULL,
            ""busId"" uuid NOT NULL,
            ""destination"" text NULL,
            ""serviceLocation"" text NULL,
            ""departureTime"" text NULL,
            ""returnTime"" text NULL,
            ""dutyType"" text NULL,
            ""status"" text NOT NULL,
            ""remarks"" text NULL,
            ""createdAt"" timestamp with time zone NOT NULL,
            ""updatedAt"" timestamp with time zone NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ""IX_Deployment_date_driver"" ON ""Deployment"" (""deploymentDate"", ""driverId"");
        CREATE INDEX IF NOT EXISTS ""IX_Deployment_date_bus"" ON ""Deployment"" (""deploymentDate"", ""busId"");");

    // DB-backed file storage (photos/attachments persist across redeploys).
    await db.Database.ExecuteSqlRawAsync(@"
        CREATE TABLE IF NOT EXISTS ""StoredFile"" (
            ""id"" text NOT NULL PRIMARY KEY,
            ""contentType"" text NOT NULL,
            ""data"" bytea NOT NULL,
            ""createdAt"" timestamp with time zone NOT NULL
        );");
}

var frontendOrigin = Environment.GetEnvironmentVariable("FRONTEND_ORIGIN")
    ?? builder.Configuration["FRONTEND_ORIGIN"]
    ?? "";
var allowedOrigins = frontendOrigin
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Where(o => o.Length > 0)
    .ToArray();

app.UseRateLimiter();
app.UseCors(policy =>
{
    var p = policy.AllowAnyHeader().AllowAnyMethod();
    if (allowedOrigins.Length > 0) p.WithOrigins(allowedOrigins);
    else p.AllowAnyOrigin();
});

app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (BusQueue.Api.Storage.BadRequestException ex)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { message = ex.Message });
    }
    catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (ex.InnerException?.Message.Contains("duplicate key") == true || ex.InnerException?.Message.Contains("23505") == true)
    {
        ctx.Response.StatusCode = 409;
        await ctx.Response.WriteAsJsonAsync(new { message = "A record with this value already exists." });
    }
    catch (Exception ex)
    {
        ctx.Response.StatusCode = 500;
        var msg = ex.Message;
        for (var inner = ex.InnerException; inner is not null; inner = inner.InnerException)
            msg += " | " + inner.Message;
        await ctx.Response.WriteAsJsonAsync(new { message = msg });
    }
});

// Serve locally stored uploads (used when S3 is not configured).
var uploadsDir = Path.Combine(app.Environment.ContentRootPath, "uploads");
Directory.CreateDirectory(uploadsDir);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsDir),
    RequestPath = "/uploads"
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/api/diag/uploads", (IWebHostEnvironment env) =>
{
    var dir = Path.Combine(env.ContentRootPath, "uploads");
    var files = Directory.Exists(dir)
        ? Directory.GetFiles(dir).Select(Path.GetFileName).ToArray()
        : Array.Empty<string?>();
    return Results.Ok(new { contentRoot = env.ContentRootPath, dir, files });
});

app.Run();

static string ToNpgsqlConnectionString(string url)
{
    var uri = new Uri(url);
    var userInfo = uri.UserInfo.Split(':', 2);
    var user = Uri.UnescapeDataString(userInfo[0]);
    var pass = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
    var host = uri.Host;
    var port = uri.Port > 0 ? uri.Port : 5432;
    var db = uri.AbsolutePath.TrimStart('/');
    var query = uri.Query.TrimStart('?');
    var builder = new Npgsql.NpgsqlConnectionStringBuilder
    {
        Host = host,
        Port = port,
        Username = user,
        Password = pass,
        Database = db,
        SslMode = Npgsql.SslMode.Require
    };
    if (!string.IsNullOrEmpty(query))
    {
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2 && kv[0] == "sslmode")
                builder.SslMode = Enum.Parse<Npgsql.SslMode>(kv[1], ignoreCase: true);
        }
    }
    return builder.ConnectionString;
}
