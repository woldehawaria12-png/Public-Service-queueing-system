using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.IdentityModel.Tokens;

namespace BusQueue.Api.Auth;

public record AuthUser(Guid Id, string Role);

public static class CurrentUser
{
    public static AuthUser? From(HttpContext ctx)
    {
        var user = ctx.User;
        if (user?.Identity?.IsAuthenticated != true) return null;
        var idClaim = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue("sub");
        var role = user.FindFirstValue(ClaimTypes.Role)
            ?? user.FindFirstValue("role");
        if (!Guid.TryParse(idClaim, out var id) || string.IsNullOrEmpty(role)) return null;
        return new AuthUser(id, role);
    }
}

public class JwtTokenService
{
    private readonly string _secret;
    private readonly string _issuer;

    public JwtTokenService(IConfiguration config)
    {
        _secret = config["JWT_SECRET"] ?? Environment.GetEnvironmentVariable("JWT_SECRET")
            ?? throw new InvalidOperationException("JWT_SECRET is not configured.");
        _issuer = config["JWT_ISSUER"] ?? "bus-queue";
    }

    public string Sign(Guid userId, string role)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _issuer,
            claims: new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role),
                new Claim("sub", userId.ToString()),
                new Claim("role", role)
            },
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

// Authorization filter enforcing roles. Usage: [RequireRoles("ADMIN", "COMPLAINTS_MANAGER")]
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class RequireRolesAttribute : Attribute, IAsyncAuthorizationFilter
{
    private readonly string[] _roles;
    public RequireRolesAttribute(params string[] roles) => _roles = roles;

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = CurrentUser.From(context.HttpContext);
        if (user is null)
        {
            context.Result = new Microsoft.AspNetCore.Mvc.UnauthorizedResult();
            return Task.CompletedTask;
        }
        if (user.Role == "ADMIN" || user.Role == "SUPER_ADMIN") return Task.CompletedTask;
        if (_roles.Length > 0 && !_roles.Contains(user.Role))
        {
            context.Result = new Microsoft.AspNetCore.Mvc.ForbidResult();
            return Task.CompletedTask;
        }
        return Task.CompletedTask;
    }
}
