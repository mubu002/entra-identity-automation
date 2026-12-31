using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace IdentityAutomation.Web.Auth;

public static class DemoGate
{
    public const string CookieName = "IdentityAutomation.Gate";
    public const string PasswordConfigKey = "DEMO_GATE_PASSWORD";
    public const int MaxAttempts = 5;
    public static readonly TimeSpan AttemptWindow = TimeSpan.FromMinutes(15);

    public static string? ReadPassword(IConfiguration configuration) =>
        configuration[PasswordConfigKey];

    public static bool IsEnabled(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(ReadPassword(configuration));

    public static bool IsRequired(IHostEnvironment environment, IConfiguration configuration) =>
        IsEnabled(configuration) || !environment.IsDevelopment();

    public static string CreateTicket(string password)
    {
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        return nonce + "." + Sign(password, nonce);
    }

    public static bool ValidateTicket(string password, string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket))
        {
            return false;
        }

        var parts = ticket.Split('.', 2);
        if (parts.Length != 2)
        {
            return false;
        }

        var expected = Sign(password, parts[0]);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(parts[1]));
    }

    public static bool PasswordsMatch(string expected, string provided)
    {
        var left = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var right = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(left, right);
    }

    private static string Sign(string password, string nonce)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(nonce)));
    }
}

public sealed class DemoGateRateLimiter
{
    private readonly ConcurrentDictionary<string, AttemptWindow> _attempts = new(StringComparer.Ordinal);

    public bool IsBlocked(string key)
    {
        if (!_attempts.TryGetValue(key, out var window))
        {
            return false;
        }

        if (DateTimeOffset.UtcNow - window.StartedAt > DemoGate.AttemptWindow)
        {
            _attempts.TryRemove(key, out _);
            return false;
        }

        return window.Count >= DemoGate.MaxAttempts;
    }

    public void RecordFailure(string key)
    {
        _attempts.AddOrUpdate(
            key,
            _ => new AttemptWindow(DateTimeOffset.UtcNow, 1),
            (_, existing) =>
            {
                if (DateTimeOffset.UtcNow - existing.StartedAt > DemoGate.AttemptWindow)
                {
                    return new AttemptWindow(DateTimeOffset.UtcNow, 1);
                }

                return existing with { Count = existing.Count + 1 };
            });
    }

    public void Reset(string key) => _attempts.TryRemove(key, out _);

    private sealed record AttemptWindow(DateTimeOffset StartedAt, int Count);
}
