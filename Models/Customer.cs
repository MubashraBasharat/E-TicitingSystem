#nullable enable
using System.Windows.Forms;

namespace SmartETicketing;

public class Customer : User
{
    public override string RoleName => "Customer";

    // Home screen with "Browse events" and "My bookings" (booking, cancel, refund, QR, rescheduled events)
    public override Form CreateHomeForm() => new SmartETicketing.Forms.MainMenuForm(UserID, FullName, RoleName);
}
