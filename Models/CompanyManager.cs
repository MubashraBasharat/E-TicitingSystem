#nullable enable
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Called "Event Planner" on the login screen.</summary>
public class CompanyManager : User
{
    public override string RoleName => "Company Manager";
    public override string DisplayRole => "Event Planner";
    public override Form CreateHomeForm() => new CompanyDashboardForm();
}
