using System.ComponentModel.DataAnnotations;
using BusQueue.Api.Auth;
using BusQueue.Api.Data;
using BusQueue.Api.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Auth;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly JwtTokenService _jwt;
    private readonly UploadStorage _storage;

    public AuthController(AppDbContext db, JwtTokenService jwt, UploadStorage storage)
    {
        _db = db;
        _jwt = jwt;
        _storage = storage;
    }

    [HttpPost("register")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Register([FromForm] RegisterRequest dto, IFormFile? photo, IFormFile? institutionPhoto, CancellationToken ct)
    {
        var phone = dto.Phone?.Trim() ?? "";
        if (await _db.Users.AnyAsync(u => u.Phone == phone, ct))
            return Conflict(new { message = "An account with this phone number already exists." });

        string? photoUrl = null;
        if (photo is not null && photo.Length > 0)
        {
            var filename = await _storage.SaveAsync(photo, new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }, 2 * 1024 * 1024, ct);
            photoUrl = _storage.PublicUrl(filename);
        }

        string? institutionPhotoUrl = null;
        if (institutionPhoto is not null && institutionPhoto.Length > 0)
        {
            var filename = await _storage.SaveAsync(institutionPhoto, new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }, 2 * 1024 * 1024, ct);
            institutionPhotoUrl = _storage.PublicUrl(filename);
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = dto.FullName.Trim(),
            Phone = phone,
            Organization = dto.Organization?.Trim() ?? "",
            Gender = string.IsNullOrWhiteSpace(dto.Gender) ? null : dto.Gender.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(dto.PhoneNumber) ? null : dto.PhoneNumber.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password, 10),
            PhotoUrl = photoUrl,
            InstitutionPhotoUrl = institutionPhotoUrl,
            Role = UserRole.PASSENGER,
            Status = UserStatus.ACTIVE,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            user = new { user.Id, user.FullName, user.Phone, user.Organization, user.Gender, user.PhoneNumber, Role = user.Role.ToString(), user.PhotoUrl, user.InstitutionPhotoUrl, user.AssignedBusId },
            token = _jwt.Sign(user.Id, user.Role.ToString())
        });
    }

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest dto, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Phone == dto.Phone.Trim(), ct);
        if (user is null || user.Status != UserStatus.ACTIVE || !BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
            return Unauthorized(new { message = "Invalid PSTS ID or password." });

        return Ok(new
        {
            user = new { user.Id, user.FullName, user.Phone, user.Organization, Role = user.Role.ToString(), user.PhotoUrl, user.InstitutionPhotoUrl, user.AssignedBusId },
            token = _jwt.Sign(user.Id, user.Role.ToString())
        });
    }

    [HttpPost("photo")]
    [Authorize]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadPhoto(IFormFile? photo, CancellationToken ct)
    {
        var userId = CurrentUser.From(HttpContext)?.Id;
        if (userId is null) return Unauthorized();
        if (photo is null || photo.Length == 0)
            return BadRequest(new { message = "No file provided." });

        var filename = await _storage.SaveAsync(photo, new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }, 2 * 1024 * 1024, ct);
        var url = _storage.PublicUrl(filename);

        var user = await _db.Users.FindAsync(new object[] { userId.Value }, ct);
        if (user is null) return NotFound();
        user.PhotoUrl = url;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { photoUrl = url });
    }

    [HttpPost("institution-photo")]
    [Authorize]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadInstitutionPhoto(IFormFile? photo, CancellationToken ct)
    {
        var userId = CurrentUser.From(HttpContext)?.Id;
        if (userId is null) return Unauthorized();
        if (photo is null || photo.Length == 0)
            return BadRequest(new { message = "No file provided." });

        var filename = await _storage.SaveAsync(photo, new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }, 2 * 1024 * 1024, ct);
        var url = _storage.PublicUrl(filename);

        var user = await _db.Users.FindAsync(new object[] { userId.Value }, ct);
        if (user is null) return NotFound();
        user.InstitutionPhotoUrl = url;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { photoUrl = url });
    }

    [HttpPatch("profile")]
    [Authorize]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest dto, CancellationToken ct)
    {
        var userId = CurrentUser.From(HttpContext)?.Id;
        if (userId is null) return Unauthorized();
        var user = await _db.Users.FindAsync(new object[] { userId.Value }, ct);
        if (user is null) return NotFound();

        if (dto.FullName is not null)
        {
            var name = dto.FullName.Trim();
            if (name.Length == 0) return BadRequest(new { message = "Full name is required." });
            user.FullName = name;
        }
        if (dto.Organization is not null) user.Organization = dto.Organization.Trim();
        if (dto.Gender is not null) user.Gender = string.IsNullOrWhiteSpace(dto.Gender) ? null : dto.Gender.Trim();
        if (dto.PhoneNumber is not null) user.PhoneNumber = string.IsNullOrWhiteSpace(dto.PhoneNumber) ? null : dto.PhoneNumber.Trim();
        if (dto.Phone is not null)
        {
            var phone = dto.Phone.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^\d{8}$"))
                return BadRequest(new { message = "PSTS ID must be exactly 8 digits." });
            if (await _db.Users.AnyAsync(u => u.Phone == phone && u.Id != user.Id, ct))
                return Conflict(new { message = "An account with this phone number already exists." });
            user.Phone = phone;
        }
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            user = new { user.Id, user.FullName, user.Phone, user.Organization, user.Gender, user.PhoneNumber, Role = user.Role.ToString(), user.PhotoUrl, user.InstitutionPhotoUrl, user.AssignedBusId }
        });
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest dto, CancellationToken ct)
    {
        var userId = CurrentUser.From(HttpContext)?.Id;
        if (userId is null) return Unauthorized();
        if (string.IsNullOrEmpty(dto.NewPassword) || dto.NewPassword.Length < 8)
            return BadRequest(new { message = "New password must be at least 8 characters." });

        var user = await _db.Users.FindAsync(new object[] { userId.Value }, ct);
        if (user is null) return NotFound();
        if (string.IsNullOrEmpty(dto.CurrentPassword) || !BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, user.PasswordHash))
            return BadRequest(new { message = "Current password is incorrect." });

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword, 10);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { message = "Password changed." });
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        var user = CurrentUser.From(HttpContext);
        if (user is null) return Unauthorized();
        return Ok(new { id = user.Id, role = user.Role });
    }
}

public class RegisterRequest
{
    [Required] public string? FullName { get; set; }
    [Required, RegularExpression(@"^\d{8}$", ErrorMessage = "PSTS ID must be exactly 8 digits.")] public string? Phone { get; set; }
    public string? Organization { get; set; }
    public string? Gender { get; set; }
    public string? PhoneNumber { get; set; }
    [Required, MinLength(8)] public string? Password { get; set; }
}

public class LoginRequest
{
    [Required] public string? Phone { get; set; }
    [Required] public string? Password { get; set; }
}

public class UpdateProfileRequest
{
    public string? FullName { get; set; }
    public string? Organization { get; set; }
    public string? Gender { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Phone { get; set; }
}

public class ChangePasswordRequest
{
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
}
