using api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace api.Auth;

public static class UserLookup
{
    // People sign in with an email or a phone number.
    public static async Task<AppUser?> FindByIdentifierAsync(this UserManager<AppUser> users, string identifier) =>
        identifier.Contains('@')
            ? await users.FindByEmailAsync(identifier)
            : await users.Users.SingleOrDefaultAsync(u => u.PhoneNumber == identifier);
}