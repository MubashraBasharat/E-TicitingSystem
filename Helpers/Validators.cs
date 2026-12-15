#nullable enable
using System.Linq;
using System.Text.RegularExpressions;

namespace SmartETicketing;

public static class Validators
{
    private static readonly Regex EmailRx = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PhoneRx = new(@"^[0-9+\-\s]{7,20}$", RegexOptions.Compiled);

    public static bool IsEmail(string s) => EmailRx.IsMatch(s.Trim());

    /// <summary>Empty phone is allowed (column is NULL-able).</summary>
    public static bool IsPhone(string s) => s.Trim().Length == 0 || PhoneRx.IsMatch(s.Trim());

    /// <summary>Returns an error text, or null when the password is fine.</summary>
    public static string? PasswordProblem(string p)
    {
        if (p.Length < 8) return "Password must be at least 8 characters.";
        if (!p.Any(char.IsLetter) || !p.Any(char.IsDigit)) return "Password must contain a letter and a number.";
        return null;
    }
}
