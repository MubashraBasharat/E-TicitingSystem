using System;

namespace SmartETicketing.Models
{
    // Base class for every ticket tier. Each tier prices itself differently.
    public abstract class Ticket
    {
        private string _ticketCode;
        private string _status = "Active";

        protected Ticket(string ticketCode)
        {
            TicketCode = ticketCode;
        }

        public string TicketCode
        {
            get { return _ticketCode; }
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("Ticket code cannot be empty.");
                _ticketCode = value.Trim();
            }
        }

        public string Status
        {
            get { return _status; }
            set
            {
                if (value != "Active" && value != "Used" && value != "Cancelled")
                    throw new ArgumentException("Status must be Active, Used or Cancelled.");
                _status = value;
            }
        }

        public abstract string TierName { get; }

        // price of ONE ticket for this tier
        public abstract decimal CalculatePrice(decimal basePrice, int quantity);

        // creates the right subclass for a tier name stored in the database
        public static Ticket ForTier(string tierName, string ticketCode)
        {
            switch (tierName)
            {
                case "VIP": return new VipTicket(ticketCode);
                case "Standard": return new StandardTicket(ticketCode);
                case "General": return new GeneralTicket(ticketCode);
                default: throw new ArgumentException("Unknown ticket tier: " + tierName);
            }
        }
    }
}
