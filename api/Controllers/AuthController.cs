using api.Auth;
using api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;

namespace api.Controllers;


[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<AppUser> users, TokenService tokens, RefreshTokenService refreshTokens, IWebHostEnvironment env, LoginGuard guard) : ControllerBase
{
    private const string RefreshCookie = "jmr_refresh";

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var identifier = PhoneNumbers.Normalize(request.Identifier) ?? request.Identifier.Trim();
        if (guard.CountAttempt(identifier) is { } seconds)
            return StatusCode(429, new { code = "too_many_attempts", retryAfterSeconds = seconds });

        var user = await FindUserAsync(identifier);

        if (!await guard.TryEnterAsync())
            return StatusCode(503, new { code = "busy", retryAfterSeconds = 5 });

        bool passwordOk;
        try
        {
            passwordOk = await CheckPasswordAsync(user, request.Password);
        } finally
        {
            guard.Leave();
        }

        if (user is null || !passwordOk) return InvalidCredentials();

        var role = await FindRoleAsync(user, request.Portal);
        if (role is null) return InvalidCredentials();

        guard.Reset(identifier);

        return await SignInAsync(user, role, request.Portal);
    }

    private async Task<bool> CheckPasswordAsync(AppUser? user, string password)
    {
        if (user?.PasswordHash is not null) return await users.CheckPasswordAsync(user, password);

        users.PasswordHasher.HashPassword(new AppUser(), password);
        return false;
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh()
    {
        if (Request.Cookies[RefreshCookie] is not { } cookie) return InvalidCredentials();

        var used = await refreshTokens.UseAsync(cookie);
        if (used is null) return InvalidCredentials();

        var role = await FindRoleAsync(used.User, used.Portal);
        if (role is null) return InvalidCredentials();

        return await SignInAsync(used.User, role, used.Portal);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        if (Request.Cookies[RefreshCookie] is { } cookie)
            await refreshTokens.UseAsync(cookie);

        Response.Cookies.Delete(RefreshCookie, CookieSettings());
        return NoContent();
    }

    private async Task<IActionResult> SignInAsync(AppUser user, string role, string portal)
    {
        var options = CookieSettings();
        options.Expires = DateTimeOffset.UtcNow.Add(RefreshTokenService.Lifetime);
        Response.Cookies.Append(RefreshCookie, await refreshTokens.CreateAsync(user.Id, portal), options);

        var accessToken = tokens.CreateAccessToken(user, role);
        return Ok(new SessionDto(accessToken, new UserDto(user.Id, user.Name, role)));
    }

    private CookieOptions CookieSettings() => new()
    {
        HttpOnly = true,
        Secure = !env.IsDevelopment(),
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
    };

    private async Task<string?> FindRoleAsync(AppUser user, string portal)
    {
        var roles = await users.GetRolesAsync(user);
        return portal == "admin"
            ? roles.FirstOrDefault(r => r is "superadmin" or "admin")
            : roles.FirstOrDefault(r => r == "user");
    }

    private async Task<AppUser?> FindUserAsync(string identifier) => identifier.Contains('@')
        ? await users.FindByEmailAsync(identifier)
        : await users.Users.SingleOrDefaultAsync(u => u.PhoneNumber == identifier);

    private UnauthorizedObjectResult InvalidCredentials() => Unauthorized(new { code = "invalid_credentials" });
    
}
