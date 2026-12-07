namespace SmartETicketing.Models;

// Small data classes for the Company Dashboard module (Hamna).
// Property names match the columns in Database/SmartTicketing_Master.sql.

public class CompanyRecord
{
    public int CompanyID { get; set; }
    public string CompanyName { get; set; } = "";
    public string RegistrationNo { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string Status { get; set; } = "Pending";      // Pending / Approved / Rejected / Suspended
    public DateTime CreatedAt { get; set; }
}

public class CategoryItem
{
    public int CategoryID { get; set; }
    public string CategoryName { get; set; } = "";
}

public class VenueItem
{
    public int VenueID { get; set; }
    public int CompanyID { get; set; }
    public string VenueName { get; set; } = "";
    public string VenueType { get; set; } = "";           // Stadium / Concert Hall / Museum / Park / Cinema
    public string City { get; set; } = "";
    public int Capacity { get; set; }
    public int EventCount { get; set; }                   // display only
}

public class EventItem
{
    public int EventID { get; set; }
    public int VenueID { get; set; }
    public int CategoryID { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public string Status { get; set; } = "Upcoming";     // Upcoming / Active / Completed / Cancelled

    // display only
    public string VenueName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public int TicketsSold { get; set; }
    public string DisplayText => $"{Title}  ({StartTime:dd MMM yyyy})";
}

public class TierItem
{
    public int TicketTypeID { get; set; }
    public int EventID { get; set; }
    public string TierName { get; set; } = "";           // VIP / Standard / General
    public decimal Price { get; set; }
    public int Capacity { get; set; }
    public int Sold { get; set; }                         // display only
    public int Available => Capacity - Sold;
}

public class CompanyStats
{
    public int TotalEvents { get; set; }
    public int TicketsSold { get; set; }
    public decimal Revenue { get; set; }
}