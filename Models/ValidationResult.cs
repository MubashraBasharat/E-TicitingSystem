namespace SmartETicketing.Models
{
    // What usp_ValidateTicket returns for one scan
    public class ValidationResult
    {
        public string Result { get; set; }     // Valid, Invalid, Already Used, Wrong Event, Cancelled
        public string Reason { get; set; }
        public int? TicketID { get; set; }

        public bool IsValid { get { return Result == "Valid"; } }
    }
}
