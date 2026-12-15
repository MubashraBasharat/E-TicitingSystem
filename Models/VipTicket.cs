using System;

namespace SmartETicketing.Models
{
    public class VipTicket : Ticket
    {
        public VipTicket(string ticketCode) : base(ticketCode) { }

        public override string TierName { get { return "VIP"; } }

        // VIP adds a 10% service charge
        public override decimal CalculatePrice(decimal basePrice, int quantity)
        {
            return Math.Round(basePrice * 1.10m, 2);
        }
    }
}
