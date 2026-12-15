#nullable enable
using System.Windows.Forms;

namespace SmartETicketing;

public class Admin : User
{
    public override string RoleName => "Admin";
    public override Form CreateHomeForm() => new AdminDashboardForm();
}
