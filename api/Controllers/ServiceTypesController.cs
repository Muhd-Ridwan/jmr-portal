using api.Data;
using api.Parents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace api.Controllers;

[ApiController]
[Route("api/service-types")]
[Authorize(Roles = "superadmin,admin")]
public class ServiceTypesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() =>
        Ok(await db.ServiceTypes
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new ServiceTypeDto(s.Id, s.Name, s.MonthlyFee, s.RegistrationFee, s.ExclusiveGroup))
            .ToListAsync()
          );
}
