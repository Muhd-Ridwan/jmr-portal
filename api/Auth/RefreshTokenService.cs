using System.Security.Cryptography;
using System.Text;
using api.Data;
using Microsoft.EntityFrameworkCore;

namespace api.Auth;

public class RefreshTokenService(AppDbContext db)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public async Task<string> CreateAsync(int userId, string portal)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(token),
            Portal = portal,
            ExpiresAt = DateTime.UtcNow.Add(Lifetime),
        });
        await db.SaveChangesAsync();

        return token;
    }

    // Cancels token and returns it, so each one only works once.
    public async Task<RefreshToken?> UseAsync(string token)
    {
        var hash = Hash(token);
        var now = DateTime.UtcNow;

        var changed = await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.RevokedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now));

        return changed == 1
            ? await db.RefreshTokens.AsNoTracking().Include(t => t.User).SingleAsync(t => t.TokenHash == hash)
            : null;
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
