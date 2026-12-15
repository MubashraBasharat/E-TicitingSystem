namespace SmartETicketing.Models
{
    public class StandardTicket : Ticket
    {
        public StandardTicket(string ticketCode) : base(ticketCode) { }

        public override string TierName { get { return "Standard"; } }

        // Standard keeps the base price
        public override decimal CalculatePrice(decimal basePrice, int quantity)
        {
            return basePrice;
        }
    }
}
