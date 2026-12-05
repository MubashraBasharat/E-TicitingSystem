namespace SmartETicketing.Models;

/// <summary>One refund per cancelled ticket (table Refunds). No real money moves: Pending -> Processed.</summary>
public class Refund
{
    private decimal _amount;
    private string _status = "Pending";

    public int RefundID { get; set; }
    public int TicketID { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string EventTitle { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }

    public decimal Amount
    {
        get => _amount;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(Amount), "Refund amount cannot be negative.");
            _amount = value;
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            if (value != "Pending" && value != "Processed")
                throw new ArgumentException("Refund status must be Pending or Processed.", nameof(Status));
            _status = value;
        }
    }

    public bool IsPending => Status == "Pending";
}
