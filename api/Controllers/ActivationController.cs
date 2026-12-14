using api.Auth;
using api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace api.Controllers;

[ApiController]
[Route("api/auth/activate")]
[EnableRateLimiting("login")]
public class ActivationController(
    AppDbContext db,
    UserManager<AppUser> users,
    ActivationService codes,
    LoginGuard guard,
    IWebHostEnvironment env,
    ILogger<ActivationController> logger) : ControllerBase
{
    [HttpPost("request")]
    public async Task<IActionResult> RequestCode(ActivationRequest request)
    {
        var identifier = Clean(request.Identifier);

        if (guard.CountAttempt("activate:" + identifier, 3) is { } seconds)
            return StatusCode(429, new { code = "too_many_attempts", retryAfterSeconds = seconds });

        var user = await FindWaitingParentAsync(identifier);
        if (user?.Email is not null)
        {
            var code = await codes.CreateAsync(user.Id, TimeSpan.FromMinutes(15));

            // Email sending comes later. For now the code appears in the API console.
            if (env.IsDevelopment()) logger.LogWarning("Activation code for {Email}: {Code}", user.Email, code);
        }

        // Same answer either way, so nobody can find out which accounts exist.
        return NoContent();
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify(ActivationVerify request)
    {
        var user = await FindWaitingParentAsync(Clean(request.Identifier));
        if (user is null || !await codes.CheckAsync(user.Id, request.Code)) return InvalidCode();

        return NoContent();
    }

    [HttpPost("password")]
    public async Task<IActionResult> SetPassword(ActivationPassword request)
    {
        var user = await FindWaitingParentAsync(Clean(request.Identifier));
        if (user is null || !await codes.CheckAsync(user.Id, request.Code)) return InvalidCode();

        var result = await users.AddPasswordAsync(user, request.Password);
        if (!result.Succeeded) return BadRequest(new { code = "weak_password" });

        await codes.RemoveAsync(user.Id);
        return NoContent();
    }

    private static string Clean(string identifier) =>
        PhoneNumbers.Normalize(identifier) ?? identifier.Trim();

    // Only an active parent who has no password yet may activate.
    private async Task<AppUser?> FindWaitingParentAsync(string identifier)
    {
        var user = await users.FindByIdentifierAsync(identifier);
        if (user is null || user.PasswordHash is not null) return null;

        return await db.Parents.AnyAsync(p => p.UserId == user.Id && p.IsActive) ? user : null;
    }

    private BadRequestObjectResult InvalidCode() => BadRequest(new { code = "invalid_code" });
}