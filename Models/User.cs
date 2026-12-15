#nullable enable
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Abstract base class of every account (Roles table: 1 Admin, 2 Company Manager, 3 Ticket Checker, 4 Customer).</summary>
public abstract class User
{
    public int UserID { get; set; }
    public int RoleID { get; set; }
    public int? CompanyID { get; set; }
    public string CompanyName { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public bool IsActive { get; set; } = true;

    /// <summary>Exactly the RoleName stored in the Roles table.</summary>
    public abstract string RoleName { get; }

    /// <summary>Name shown on screen (a Company Manager is called Event Planner in the UI).</summary>
    public virtual string DisplayRole => RoleName;

    /// <summary>Each role opens its own first screen after login.</summary>
    public abstract Form CreateHomeForm();

    public string FirstName =>
        string.IsNullOrWhiteSpace(FullName) ? "" : FullName.Trim().Split(' ')[0];

    public static User Create(int roleId) => roleId switch
    {
        1 => new Admin(),
        2 => new CompanyManager(),
        3 => new TicketChecker(),
        4 => new Customer(),
        _ => throw new ArgumentException("Unknown role id " + roleId)
    };
}
