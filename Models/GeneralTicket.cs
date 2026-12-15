using System;

namespace SmartETicketing.Models
{
    public class GeneralTicket : Ticket
    {
        public GeneralTicket(string ticketCode) : base(ticketCode) { }

        public override string TierName { get { return "General"; } }

        // General gives 5% off when 5 or more tickets are bought
        public override decimal CalculatePrice(decimal basePrice, int quantity)
        {
            if (quantity >= 5)
                return Math.Round(basePrice * 0.95m, 2);
            return basePrice;
        }
    }
}
