namespace SmartETicketing.Models;

/// <summary>A ticket tier of an event with its live availability (view vw_TicketAvailability).</summary>
public class TicketTypeOption
{
    public int TicketTypeID { get; set; }
    public int EventID { get; set; }
    public string TierName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Capacity { get; set; }
    public int Sold { get; set; }
    public int Available { get; set; }

    public override string ToString() => $"{TierName}: PKR {Price:N0} ({Available} left)";
}
