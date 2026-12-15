#nullable enable
using System.Windows.Forms;

namespace SmartETicketing;

public class TicketChecker : User
{
    public override string RoleName => "Ticket Checker";

    // TODO (Amna's module): return the ticket scanning form here, e.g.  return new ScanTicketForm();
    // Until then the checker sees his profile screen.
    public override Form CreateHomeForm() => new ProfileForm();
}
