using Microsoft.Extensions.Caching.Memory;

namespace api.Auth;

public class LoginGuard(IMemoryCache cache)
{
    private const int MaxAttempts = 8;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private readonly SemaphoreSlim hashing = new(2);

    // COUNTS A TRY. RETURNS HOW MANY SECONDS NEED TO WAIT IF TOO MANY REQ
    public int? CountAttempt(string identifier, int max = MaxAttempts)
    {
        var attempts = cache.GetOrCreate(Key(identifier), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Window;
            return new Attempts(DateTimeOffset.UtcNow + Window);
        })!;

        if (Interlocked.Increment(ref attempts.Count) <= max) return null;

        return Math.Max(1, (int)(attempts.ResetAt - DateTimeOffset.UtcNow).TotalSeconds);
    }

    public void Reset(string identifier) => cache.Remove(Key(identifier));

    public Task<bool> TryEnterAsync() => hashing.WaitAsync(TimeSpan.FromSeconds(3));

    public void Leave() => hashing.Release();

    private static string Key(string identifier) => "login:" + identifier.ToUpperInvariant();

    private class Attempts(DateTimeOffset resetAt)
    {
        public int Count;
        public DateTimeOffset ResetAt { get; } = resetAt;
    }
}
