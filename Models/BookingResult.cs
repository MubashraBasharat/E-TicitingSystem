namespace SmartETicketing.Models;

/// <summary>What usp_BookTickets returns after a successful booking.</summary>
public class BookingResult
{
    public int BookingID { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total => UnitPrice * Quantity;
    public List<IssuedTicket> Tickets { get; set; } = new();
}
