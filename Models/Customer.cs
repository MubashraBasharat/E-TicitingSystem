#nullable enable
using System.Windows.Forms;

namespace SmartETicketing;

public class Customer : User
{
    public override string RoleName => "Customer";
    public override Form CreateHomeForm() => new BookingHistoryForm();
}
