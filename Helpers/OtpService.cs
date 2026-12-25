#nullable enable
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;

namespace SmartETicketing;

public enum OtpResult { Ok, Wrong, Expired, TooManyAttempts, NotRequested }

/// <summary>
/// One-time password (OTP) logic. Codes are 6 digits, random, valid for 5 minutes, at most 3 wrong tries.
/// The code is stored in the database (table OtpCodes) only as a salted hash, never as plain text.
/// The table is created automatically the first time it is needed (script: Database/17_Otp_Codes.sql).
/// </summary>
public static class OtpService
{
    /// <summary>true = after the password is correct, the user must also enter an e-mailed OTP at login.</summary>
    public const bool RequireLoginOtp = true;

    public const int MaxAttempts = 3;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ResendWait = TimeSpan.FromSeconds(30);

    private static readonly Dictionary<string, DateTime> _lastSent = new();   // only the "wait 30 s" button timer
    private static readonly object _lock = new();
    private static bool _tableReady;

    private const string CreateTableSql = @"
IF OBJECT_ID('dbo.OtpCodes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OtpCodes (
        OtpID     INT IDENTITY(1,1) PRIMARY KEY,
        Email     NVARCHAR(256) NOT NULL,
        CodeSalt  VARCHAR(40)   NOT NULL,
        CodeHash  VARCHAR(100)  NOT NULL,
        SentAt    DATETIME      NOT NULL CONSTRAINT DF_OtpCodes_SentAt DEFAULT GETDATE(),
        ExpiresAt DATETIME      NOT NULL,
        Attempts  INT           NOT NULL CONSTRAINT DF_OtpCodes_Attempts DEFAULT 0,
        UsedAt    DATETIME      NULL
    );
    CREATE INDEX IX_OtpCodes_Email ON dbo.OtpCodes (Email, UsedAt);
END";

    private static string Key(string email) => email.Trim().ToLowerInvariant();

    private static string Hash(string salt, string code)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(salt + ":" + code)));

    private static void EnsureTable()
    {
        if (_tableReady) return;
        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand(CreateTableSql, con);
        cmd.ExecuteNonQuery();
        _tableReady = true;
    }

    /// <summary>Creates a new code for this e-mail (the old one stops working), saves its hash in the database and returns the code so it can be sent.</summary>
    public static string Issue(string email)
    {
        EnsureTable();
        string key = Key(email);
        string code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        string salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));

        using (var con = UserModuleDb.Open())
        using (var cmd = new SqlCommand(
            @"UPDATE OtpCodes SET UsedAt = GETDATE() WHERE Email = @e AND UsedAt IS NULL;
              INSERT INTO OtpCodes (Email, CodeSalt, CodeHash, ExpiresAt)
              VALUES (@e, @s, @h, DATEADD(SECOND, @life, GETDATE()));", con))
        {
            cmd.Parameters.AddWithValue("@e", key);
            cmd.Parameters.AddWithValue("@s", salt);
            cmd.Parameters.AddWithValue("@h", Hash(salt, code));
            cmd.Parameters.AddWithValue("@life", (int)Lifetime.TotalSeconds);
            cmd.ExecuteNonQuery();
        }
        lock (_lock) _lastSent[key] = DateTime.Now;
        return code;
    }

    /// <summary>False while the user must still wait before asking for another code.</summary>
    public static bool CanResend(string email, out int secondsLeft)
    {
        secondsLeft = 0;
        lock (_lock)
        {
            if (!_lastSent.TryGetValue(Key(email), out var sent)) return true;
            double left = (sent + ResendWait - DateTime.Now).TotalSeconds;
            if (left <= 0) return true;
            secondsLeft = (int)Math.Ceiling(left);
            return false;
        }
    }

    public static OtpResult Verify(string email, string code)
    {
        EnsureTable();
        string key = Key(email);
        using var con = UserModuleDb.Open();

        int id, attempts;
        string salt, hash;
        DateTime expires, now;
        using (var cmd = new SqlCommand(
            @"SELECT TOP 1 OtpID, CodeSalt, CodeHash, ExpiresAt, Attempts, GETDATE() AS NowTime
              FROM OtpCodes WHERE Email = @e AND UsedAt IS NULL ORDER BY OtpID DESC", con))
        {
            cmd.Parameters.AddWithValue("@e", key);
            using var rd = cmd.ExecuteReader();
            if (!rd.Read()) return OtpResult.NotRequested;
            id = Convert.ToInt32(rd["OtpID"]);
            salt = rd["CodeSalt"].ToString()!;
            hash = rd["CodeHash"].ToString()!;
            expires = Convert.ToDateTime(rd["ExpiresAt"]);
            attempts = Convert.ToInt32(rd["Attempts"]);
            now = Convert.ToDateTime(rd["NowTime"]);
        }

        if (now > expires) { Close(con, id); return OtpResult.Expired; }
        if (attempts >= MaxAttempts) { Close(con, id); return OtpResult.TooManyAttempts; }

        attempts++;
        byte[] a = Encoding.UTF8.GetBytes(Hash(salt, code.Trim()));
        byte[] b = Encoding.UTF8.GetBytes(hash);
        bool ok = a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);

        using (var upd = new SqlCommand(
            "UPDATE OtpCodes SET Attempts = @n, UsedAt = CASE WHEN @used = 1 THEN GETDATE() ELSE UsedAt END WHERE OtpID = @id", con))
        {
            upd.Parameters.AddWithValue("@n", attempts);
            upd.Parameters.AddWithValue("@used", ok || attempts >= MaxAttempts ? 1 : 0);   // a code works only once
            upd.Parameters.AddWithValue("@id", id);
            upd.ExecuteNonQuery();
        }

        if (ok) return OtpResult.Ok;
        return attempts >= MaxAttempts ? OtpResult.TooManyAttempts : OtpResult.Wrong;
    }

    public static int AttemptsLeft(string email)
    {
        try
        {
            EnsureTable();
            using var con = UserModuleDb.Open();
            using var cmd = new SqlCommand(
                "SELECT TOP 1 Attempts FROM OtpCodes WHERE Email = @e AND UsedAt IS NULL ORDER BY OtpID DESC", con);
            cmd.Parameters.AddWithValue("@e", Key(email));
            object? r = cmd.ExecuteScalar();
            return r == null ? 0 : Math.Max(0, MaxAttempts - Convert.ToInt32(r));
        }
        catch { return 0; }
    }

    private static void Close(SqlConnection con, int id)
    {
        using var cmd = new SqlCommand("UPDATE OtpCodes SET UsedAt = GETDATE() WHERE OtpID = @id", con);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }
}
