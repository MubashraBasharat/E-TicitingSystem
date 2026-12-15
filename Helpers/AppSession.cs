#nullable enable
namespace SmartETicketing;

/// <summary>Holds the logged-in user while the program is running.</summary>
public static class AppSession
{
    public static User? CurrentUser { get; set; }
    public static void Logout() => CurrentUser = null;
}
