namespace SmartETicketing.Models;

/// <summary>A ticket created by a booking: its ID, random code (the QR text) and status.</summary>
public class IssuedTicket
{
    public int TicketID { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}
