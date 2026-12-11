using Microsoft.AspNetCore.Identity;

namespace api.Data;

public class AppUser : IdentityUser<int>
{
    public string Name { get; set; } = string.Empty;
}
