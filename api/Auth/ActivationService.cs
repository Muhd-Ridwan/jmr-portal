using System.Security.Cryptography;
using System.Text;
using api.Data;
using Microsoft.EntityFrameworkCore;

namespace api.Auth;

public class ActivationService(AppDbContext db, IConfiguration config)
{
    private const int MaxTries = 5;
    public async Task<string> CreateAsync(int userId, TimeSpan lifetime)
    {
        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");

        await RemoveAsync(userId);
        db.ActivationCodes.Add(new ActivationCode
        {
            UserId = userId,
            CodeHash = Hash(userId, code),
            ExpiresAt = DateTime.UtcNow.Add(lifetime),
        });
        await db.SaveChangesAsync();

        return code;
    }

    public async Task<bool> CheckAsync(int userId, string code)
    {
        var now = DateTime.UtcNow;

        // Count the first try, so request sent together cannot get extra guesses.
        var counted = await db.ActivationCodes
            .Where(c => c.UserId == userId && c.ExpiresAt > now && c.Attempts < MaxTries)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.Attempts, c => c.Attempts + 1));
        if (counted == 0) return false;

        var hash = Hash(userId, code);
        return await db.ActivationCodes.AnyAsync(c => c.UserId == userId && c.CodeHash == hash);
    }

    public Task RemoveAsync(int userId) => db.ActivationCodes.Where(c => c.UserId == userId).ExecuteDeleteAsync();

    private string Hash(int userId, string code) =>
        Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(config["Jwt:Key"]!),
            Encoding.UTF8.GetBytes($"activation:{userId}:{code}")));
}
