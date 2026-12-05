namespace SmartETicketing.Models;

/// <summary>One booking = one customer buys N tickets of one ticket type (table Bookings).</summary>
public class Booking
{
    public const int MaxTicketsPerBooking = 6;
    private static readonly string[] ValidStatuses = { "Paid", "Refund Pending", "Refunded" };

    private int _quantity = 1;
    private decimal _unitPrice;
    private string _paymentStatus = "Paid";

    public int BookingID { get; set; }
    public int CustomerID { get; set; }
    public int TicketTypeID { get; set; }

    // shown in the booking history (comes from vw_BookingHistory)
    public int EventID { get; set; }
    public string EventTitle { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public string TierName { get; set; } = string.Empty;
    public DateTime EventStart { get; set; }
    public DateTime BookingDate { get; set; }

    public int Quantity
    {
        get => _quantity;
        set
        {
            if (value < 1 || value > MaxTicketsPerBooking)
                throw new ArgumentOutOfRangeException(nameof(Quantity),
                    $"Quantity must be between 1 and {MaxTicketsPerBooking}.");
            _quantity = value;
        }
    }

    public decimal UnitPrice
    {
        get => _unitPrice;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(UnitPrice), "Unit price cannot be negative.");
            _unitPrice = value;
        }
    }

    public decimal TotalAmount => UnitPrice * Quantity;

    public string PaymentStatus
    {
        get => _paymentStatus;
        set
        {
            if (!ValidStatuses.Contains(value))
                throw new ArgumentException("Payment status must be Paid, Refund Pending or Refunded.", nameof(PaymentStatus));
            _paymentStatus = value;
        }
    }
}
