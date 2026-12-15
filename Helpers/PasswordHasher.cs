#nullable enable
using System.Security.Cryptography;
using System.Text;

namespace SmartETicketing;

/// <summary>
/// Same rule as the database (03_Users.sql):
/// PasswordHash = SHA-256( PasswordSalt + plainPassword ), written as 64 uppercase hex characters.
/// </summary>
public static class PasswordHasher
{
    /// <summary>32 hex characters (fits CHAR(32)).</summary>
    public static string GenerateSalt() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public static string Hash(string salt, string password)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(salt + password));
        return Convert.ToHexString(bytes);
    }

    public static bool Verify(string salt, string password, string storedHash)
        => string.Equals(Hash(salt, password), storedHash.Trim(), StringComparison.OrdinalIgnoreCase);
}
