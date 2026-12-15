#nullable enable
using System.Security.Cryptography;
using System.Text;

namespace SmartETicketing;

public enum OtpResult { Ok, Wrong, Expired, TooManyAttempts, NotRequested }

/// <summary>
/// One-time password (OTP) logic. Codes are 6 digits, random, valid for 5 minutes, at most 3 wrong tries.
/// Only a salted hash of the code is kept (in memory, no database change needed).
/// </summary>
public static class OtpService
{
    /// <summary>true = after the password is correct, the user must also enter an e-mailed OTP at login.</summary>
    public const bool RequireLoginOtp = true;

    public const int MaxAttempts = 3;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ResendWait = TimeSpan.FromSeconds(30);

    private sealed class Entry
    {
        public string Salt = "";
        public string Hash = "";
        public DateTime Expires;
        public DateTime SentAt;
        public int Attempts;
    }

    private static readonly Dictionary<string, Entry> _pending = new();
    private static readonly object _lock = new();

    private static string Key(string email) => email.Trim().ToLowerInvariant();

    private static string Hash(string salt, string code)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(salt + ":" + code)));

    /// <summary>Creates a new code for this e-mail (the old one stops working) and returns it so it can be sent.</summary>
    public static string Issue(string email)
    {
        string code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        string salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));
        lock (_lock)
        {
            _pending[Key(email)] = new Entry
            {
                Salt = salt,
                Hash = Hash(salt, code),
                SentAt = DateTime.Now,
                Expires = DateTime.Now + Lifetime,
                Attempts = 0
            };
        }
        return code;
    }

    /// <summary>False while the user must still wait before asking for another code.</summary>
    public static bool CanResend(string email, out int secondsLeft)
    {
        secondsLeft = 0;
        lock (_lock)
        {
            if (!_pending.TryGetValue(Key(email), out var e)) return true;
            double left = (e.SentAt + ResendWait - DateTime.Now).TotalSeconds;
            if (left <= 0) return true;
            secondsLeft = (int)Math.Ceiling(left);
            return false;
        }
    }

    public static OtpResult Verify(string email, string code)
    {
        lock (_lock)
        {
            string key = Key(email);
            if (!_pending.TryGetValue(key, out var e)) return OtpResult.NotRequested;
            if (DateTime.Now > e.Expires) { _pending.Remove(key); return OtpResult.Expired; }
            if (e.Attempts >= MaxAttempts) { _pending.Remove(key); return OtpResult.TooManyAttempts; }

            e.Attempts++;
            byte[] a = Encoding.UTF8.GetBytes(Hash(e.Salt, code.Trim()));
            byte[] b = Encoding.UTF8.GetBytes(e.Hash);
            if (a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b))
            {
                _pending.Remove(key);          // a code works only once
                return OtpResult.Ok;
            }
            if (e.Attempts >= MaxAttempts) { _pending.Remove(key); return OtpResult.TooManyAttempts; }
            return OtpResult.Wrong;
        }
    }

    public static int AttemptsLeft(string email)
    {
        lock (_lock)
            return _pending.TryGetValue(Key(email), out var e) ? Math.Max(0, MaxAttempts - e.Attempts) : 0;
    }
}
