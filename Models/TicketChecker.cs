#nullable enable
using System.Windows.Forms;

namespace SmartETicketing;

public class TicketChecker : User
{
    public override string RoleName => "Ticket Checker";

    // Gate screen (Amna's Module 7): the checker validates ticket codes of his own company's events.
    public override Form CreateHomeForm() => new SmartETicketing.Forms.TicketValidationForm(UserID);
}
