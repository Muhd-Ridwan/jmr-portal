using api.Auth;
using api.Data;
using api.Parents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace api.Controllers;

[ApiController]
[Route("api/parents")]
[Authorize(Roles = "superadmin,admin")]
public class ParentsController(AppDbContext db, UserManager<AppUser> users) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Register(RegisterParentRequest request)
    {
        var phone = PhoneNumbers.Normalize(request.Phone);
        var extras = request.ExtraPhones?.Select(PhoneNumbers.Normalize).ToList() ?? [];

        if (phone is null || extras.Contains(null)) return BadRequest(new { code = "invalid_phone" });

        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();

        if (await users.Users.AnyAsync(u => u.PhoneNumber == phone))
            return Conflict(new { code = "phone_taken" });
        if (email is not null && await users.FindByEmailAsync(email) is not null)
            return Conflict(new { code = "email_taken" });

        var serviceIds = request.Children
            .SelectMany(c => c.Services)
            .Select(s => s.ServiceTypeId)
            .Distinct()
            .ToList();
        var chosenServices = await db.ServiceTypes
            .Where(s => serviceIds.Contains(s.Id) && s.IsActive)
            .Select(s => new { s.Id, s.ExclusiveGroup })
            .ToListAsync();
        if (chosenServices.Count != serviceIds.Count) return BadRequest(new { code = "unknown_service" });

        // One child cannot take two services from the same group.
        var groups = chosenServices.ToDictionary(s => s.Id, s => s.ExclusiveGroup);
        var clash = request.Children.Any(c => c.Services
            .Select(s => s.ServiceTypeId)
            .Distinct()
            .Select(id => groups[id])
            .Where(g => g is not null)
            .GroupBy(g => g)
            .Any(sameGroup => sameGroup.Count() > 1));
        if (clash) return BadRequest(new { code = "conflicting_services" });

        // The account and the parent record are saved together or not at all.
        await using var transaction = await db.Database.BeginTransactionAsync();

        // No password yet: the parent sets one when they activate.
        var user = new AppUser
        {
            UserName = email ?? phone,
            Email = email,
            PhoneNumber = phone,
            Name = request.Name.Trim(),
        };

        var created = await users.CreateAsync(user);
        if (!created.Succeeded)
            return BadRequest(new { code = "invalid_details", errors = created.Errors.Select(e => e.Description) });

        await users.AddToRoleAsync(user, "user");

        // Malaysia is UTC+8, so the month changes at local midnight, not UTC midnight.
        var now = DateTime.UtcNow.AddHours(8);
        var thisMonth = new DateOnly(now.Year, now.Month, 1);

        var parent = new Parent
        {
            UserId = user.Id,
            Address = request.Address?.Trim(),
            ExtraPhones = extras.Select(n => new ParentPhone { Number = n! }).ToList(),
            Children = request.Children.Select(c => new Child
            {
                Name = c.Name.Trim(),
                DateOfBirth = c.DateOfBirth,
                Services = c.Services
                    .DistinctBy(s => s.ServiceTypeId)
                    .Select(s => new ChildService
                    {
                        ServiceTypeId = s.ServiceTypeId,
                        FirstChargeMonth = s.StartsThisMonth ? thisMonth : thisMonth.AddMonths(1),
                    }).ToList(),
            }).ToList(),
        };

        db.Parents.Add(parent);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Created($"/api/parents/{parent.Id}", new { id = parent.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Search(string? search)
    {
        var query = db.Parents.Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            var phone = PhoneNumbers.Normalize(text) ?? text;

            query = query.Where(p =>
                EF.Functions.ILike(p.User.Name, $"%{text}%") ||
                p.User.PhoneNumber!.Contains(phone) ||
                p.Children.Any(c => EF.Functions.ILike(c.Name, $"%{text}%")));
        }

        var results = await query
            .OrderBy(p => p.User.Name)
            .Take(50)
            .Select(p => new ParentSummary(
                p.Id,
                p.User.Name,
                p.User.PhoneNumber,
                p.User.Email,
                p.User.PasswordHash != null,
                p.Children.Where(c => c.IsActive).OrderBy(c => c.Name).Select(c => c.Name).ToList()))
            .ToListAsync();

        return Ok(results);
    }

    [HttpPost("{id:int}/activation-code")]
    public async Task<IActionResult> CreateActivationCode(int id, [FromServices] ActivationService codes)
    {
        var parent = await db.Parents.Include(p => p.User).SingleOrDefaultAsync(p => p.Id == id && p.IsActive);
        if (parent is null) return NotFound();
        if (parent.User.PasswordHash is not null) return Conflict(new { code = "already_activated" });

        var code = await codes.CreateAsync(parent.UserId, TimeSpan.FromHours(24));
        return Ok(new { code, phone = parent.User.PhoneNumber, expiresInHours = 24 });
    }
}
