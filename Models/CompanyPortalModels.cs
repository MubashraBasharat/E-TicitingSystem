using System.Text.RegularExpressions;

namespace SmartETicketing.Models;

// Domain models for the Company module (Hamna).
// Each model knows its own business rules (Validate), so every screen and the repository
// enforce exactly the same rules. Property names match the database columns.

/// <summary>One validation problem, tied to the property (form field) it belongs to.</summary>
public sealed record FieldError(string Field, string Message);

public interface IValidatable
{
    List<FieldError> Validate();
}

/// <summary>Field keys used by the reschedule panel of the event screen.</summary>
public static class RescheduleFields
{
    public const string Date = "RescheduleDate";
    public const string Start = "RescheduleStart";
    public const string End = "RescheduleEnd";
    public const string Venue = "RescheduleVenue";
    public const string Reason = "RescheduleReason";
}

/// <summary>Field keys of the manager login part of the company registration.</summary>
public static class ManagerFields
{
    public const string Name = "ManagerName";
    public const string Email = "ManagerEmail";
    public const string Phone = "ManagerPhone";
    public const string Password = "Password";
    public const string Confirm = "ConfirmPassword";
}

/// <summary>Constants and small rules shared by the models, the repository and the forms.</summary>
public static class PortalRules
{
    public static readonly string[] VenueTypes = { "Stadium", "Concert Hall", "Museum", "Park", "Cinema" };
    public static readonly string[] TierNames = { "VIP", "Standard", "General" };           // premium first
    public static readonly string[] EventStatuses = { "Upcoming", "Active", "Rescheduled", "Completed", "Cancelled" };
    public static readonly string[] CompanyTypes =
        { "Sports & Stadiums", "Concerts & Live Events", "Museums & Exhibitions", "Parks & Family", "Cinema", "Other" };

    public const int MaxVenueCapacity = 1_000_000;
    public const decimal MaxPrice = 10_000_000m;
    public const int MaxDescription = 500;

    /// <summary>After an event is rescheduled, buyers may claim a full refund for this many days (see fn_RefundPercent).</summary>
    public const int RescheduleRefundDays = 7;

    public static readonly Regex RegistrationPattern = new(@"^[A-Za-z0-9\-/]{3,30}$", RegexOptions.Compiled);
    public static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    public static readonly Regex PhonePattern = new(@"^[0-9+\-\s()]{7,20}$", RegexOptions.Compiled);
    public static readonly Regex WebsitePattern = new(@"^(https?://)?[A-Za-z0-9][A-Za-z0-9.\-]*\.[A-Za-z]{2,}(/\S*)?$", RegexOptions.Compiled);
    public static readonly Regex TaxPattern = new(@"^[A-Za-z0-9\-]{5,20}$", RegexOptions.Compiled);

    /// <summary>0 = VIP (most premium), 1 = Standard, 2 = General.</summary>
    public static int TierRank(string tier) => Array.IndexOf(TierNames, tier);

    /// <summary>Upcoming/Rescheduled -> Active -> Completed. Completed and Cancelled events never change again.</summary>
    public static bool CanChangeStatus(string from, string to)
    {
        if (from == to) return true;
        return from switch
        {
            "Upcoming" or "Rescheduled" => to is "Active" or "Completed" or "Cancelled" or "Rescheduled",
            "Active" => to is "Completed" or "Cancelled",
            _ => false
        };
    }

    public static string? NextStatus(string status) => status switch
    {
        "Upcoming" or "Rescheduled" => "Active",
        "Active" => "Completed",
        _ => null
    };

    /// <summary>Only an event that has not started can be moved to another date or venue.</summary>
    public static bool CanReschedule(string status) => status is "Upcoming" or "Rescheduled";

    /// <summary>Plain-words refund rule of a ticket type.</summary>
    public static string RefundPolicyText(int windowDays, int latePercent)
    {
        if (windowDays <= 0) return "Full refund until the event starts.";
        string late = latePercent <= 0 ? "no refund" : $"{latePercent}% refund";
        return $"Full refund up to {windowDays} day{(windowDays == 1 ? "" : "s")} before the event, then {late} until it starts.";
    }
}

/// <summary>Base class of every saved record: an identity, an IsNew flag and a Validate contract.</summary>
public abstract class PortalEntity : IValidatable
{
    public abstract int Id { get; }
    public bool IsNew => Id == 0;

    public abstract List<FieldError> Validate();

    protected static void Check(List<FieldError> errors, bool valid, string field, string message)
    {
        if (!valid) errors.Add(new FieldError(field, message));
    }
}

/// <summary>
/// A company. Public fields (type, city, about, phone, e-mail, website, address) are what customers see.
/// Admin fields (registration no., tax no., contact person) and the review result are for the platform admin.
/// </summary>
public class CompanyRecord : PortalEntity
{
    public int CompanyID { get; set; }
    public string CompanyName { get; set; } = "";
    public string RegistrationNo { get; set; } = "";
    public string CompanyType { get; set; } = "Other";
    public string City { get; set; } = "";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Website { get; set; }
    public string? Description { get; set; }

    // for the admin's review (never shown to customers)
    public string? TaxNumber { get; set; }
    public string ContactPerson { get; set; } = "";
    public string ContactPhone { get; set; } = "";

    public string Status { get; set; } = "Pending";      // Pending / Approved / Rejected / Suspended
    public DateTime CreatedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }               // the admin's reason when rejected or suspended

    public override int Id => CompanyID;
    public bool CanCreateEvents => Status == "Approved";

    /// <summary>How complete the profile is, 0 to 100. A complete profile helps customers trust the company.</summary>
    public int ProfileCompleteness
    {
        get
        {
            bool[] filled =
            {
                CompanyType != "Other", City.Trim().Length > 0, !string.IsNullOrWhiteSpace(Description),
                !string.IsNullOrWhiteSpace(Address), !string.IsNullOrWhiteSpace(Phone), !string.IsNullOrWhiteSpace(Email),
                !string.IsNullOrWhiteSpace(Website), !string.IsNullOrWhiteSpace(TaxNumber),
                ContactPerson.Trim().Length > 0, ContactPhone.Trim().Length > 0
            };
            return filled.Count(f => f) * 100 / filled.Length;
        }
    }

    public override List<FieldError> Validate()
    {
        var errors = new List<FieldError>();
        Check(errors, CompanyName.Trim().Length is >= 2 and <= 100, nameof(CompanyName),
              "Enter the company name (2 to 100 characters).");
        Check(errors, PortalRules.RegistrationPattern.IsMatch(RegistrationNo.Trim()), nameof(RegistrationNo),
              "Use 3 to 30 letters, numbers or dashes.");
        Check(errors, PortalRules.CompanyTypes.Contains(CompanyType), nameof(CompanyType), "Choose what kind of company you are.");
        Check(errors, City.Trim().Length is >= 2 and <= 50, nameof(City), "Enter the city (2 to 50 characters).");
        Check(errors, (Address?.Trim().Length ?? 0) <= 200, nameof(Address), "Keep the address under 200 characters.");
        Check(errors, (Description?.Trim().Length ?? 0) <= PortalRules.MaxDescription, nameof(Description),
              $"Keep the description under {PortalRules.MaxDescription} characters.");
        Check(errors, ContactPerson.Trim().Length is >= 2 and <= 100, nameof(ContactPerson),
              "Enter the name of a person the admin can contact.");
        Check(errors, PortalRules.PhonePattern.IsMatch(ContactPhone.Trim()), nameof(ContactPhone),
              "Enter a phone number with 7 to 20 digits.");
        if (!string.IsNullOrWhiteSpace(Email))
            Check(errors, Email.Trim().Length <= 100 && PortalRules.EmailPattern.IsMatch(Email.Trim()), nameof(Email),
                  "That email does not look right. Example: name@company.pk");
        if (!string.IsNullOrWhiteSpace(Phone))
            Check(errors, PortalRules.PhonePattern.IsMatch(Phone.Trim()), nameof(Phone),
                  "Enter 7 to 20 digits. Spaces, + and - are fine.");
        if (!string.IsNullOrWhiteSpace(Website))
            Check(errors, Website.Trim().Length <= 150 && PortalRules.WebsitePattern.IsMatch(Website.Trim()), nameof(Website),
                  "Enter a web address like www.company.pk");
        if (!string.IsNullOrWhiteSpace(TaxNumber))
            Check(errors, PortalRules.TaxPattern.IsMatch(TaxNumber.Trim()), nameof(TaxNumber),
                  "Use 5 to 20 letters, numbers or dashes.");
        return errors;
    }
}

/// <summary>The login of the person who registers the company (becomes its Company Manager).</summary>
public class ManagerAccount : IValidatable
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string Password { get; set; } = "";

    public List<FieldError> Validate()
    {
        var errors = new List<FieldError>();
        if (FullName.Trim().Length is < 2 or > 100)
            errors.Add(new FieldError(ManagerFields.Name, "Enter your full name."));
        if (Email.Trim().Length > 100 || !PortalRules.EmailPattern.IsMatch(Email.Trim()))
            errors.Add(new FieldError(ManagerFields.Email, "Enter a valid e-mail address. You will sign in with it."));
        if (!string.IsNullOrWhiteSpace(Phone) && !PortalRules.PhonePattern.IsMatch(Phone.Trim()))
            errors.Add(new FieldError(ManagerFields.Phone, "Enter 7 to 20 digits."));
        if (Password.Length is < 8 or > 64 || !Password.Any(char.IsLetter) || !Password.Any(char.IsDigit))
            errors.Add(new FieldError(ManagerFields.Password, "Use 8 to 64 characters with at least one letter and one number."));
        return errors;
    }
}

public class CategoryItem
{
    public int CategoryID { get; set; }
    public string CategoryName { get; set; } = "";
}

public class VenueItem : PortalEntity
{
    public int VenueID { get; set; }
    public int CompanyID { get; set; }
    public string VenueName { get; set; } = "";
    public string VenueType { get; set; } = "";          // Stadium / Concert Hall / Museum / Park / Cinema
    public string City { get; set; } = "";
    public int Capacity { get; set; }
    public int EventCount { get; set; }                   // display only

    public override int Id => VenueID;

    public override List<FieldError> Validate()
    {
        var errors = new List<FieldError>();
        Check(errors, VenueName.Trim().Length is >= 2 and <= 100, nameof(VenueName),
              "Enter the venue name (2 to 100 characters).");
        Check(errors, PortalRules.VenueTypes.Contains(VenueType), nameof(VenueType), "Choose the type of venue.");
        Check(errors, City.Trim().Length is >= 2 and <= 50, nameof(City), "Enter the city (2 to 50 characters).");
        Check(errors, Capacity is >= 1 and <= PortalRules.MaxVenueCapacity, nameof(Capacity),
              $"Capacity must be between 1 and {PortalRules.MaxVenueCapacity:N0}.");
        return errors;
    }
}

public class EventItem : PortalEntity
{
    public int EventID { get; set; }
    public int VenueID { get; set; }
    public int CategoryID { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public string Status { get; set; } = "Upcoming";     // Upcoming / Active / Rescheduled / Completed / Cancelled

    // display only
    public string VenueName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public int TicketsSold { get; set; }

    public override int Id => EventID;
    public bool IsEditable => Status is "Upcoming" or "Active" or "Rescheduled";
    public bool CanReschedule => PortalRules.CanReschedule(Status);
    public TimeSpan Duration => EndTime - StartTime;
    public string DisplayText => $"{Title}  ({StartTime:dd MMM yyyy})";

    public override List<FieldError> Validate()
    {
        var errors = new List<FieldError>();
        Check(errors, Title.Trim().Length is >= 3 and <= 150, nameof(Title), "Enter a title (3 to 150 characters).");
        Check(errors, (Description?.Length ?? 0) <= PortalRules.MaxDescription, nameof(Description),
              $"Keep the description under {PortalRules.MaxDescription} characters.");
        Check(errors, CategoryID > 0, nameof(CategoryID), "Choose a category.");
        Check(errors, VenueID > 0, nameof(VenueID), "Choose a venue.");
        Check(errors, EndTime > StartTime, nameof(EndTime), "The event must end after it starts.");
        Check(errors, !IsNew || StartTime >= DateTime.Now, nameof(StartTime), "A new event must start in the future.");
        Check(errors, PortalRules.EventStatuses.Contains(Status), nameof(Status), "Unknown event status.");
        return errors;
    }
}

public class TierItem : PortalEntity
{
    public int TicketTypeID { get; set; }
    public int EventID { get; set; }
    public string TierName { get; set; } = "";           // VIP / Standard / General
    public decimal Price { get; set; }
    public int Capacity { get; set; }

    /// <summary>Full refund is given until this many days before the event.</summary>
    public int RefundWindowDays { get; set; } = 7;

    /// <summary>Percent of the price refunded after the window has closed (and before the event starts).</summary>
    public int LateRefundPercent { get; set; } = 50;

    // display only
    public int Sold { get; set; }
    public decimal CommissionPercent { get; set; }

    public override int Id => TicketTypeID;
    public int Available => Capacity - Sold;
    public decimal Commission => Math.Round(Price * CommissionPercent / 100m, 2);
    public decimal NetPerTicket => Price - Commission;
    public string RefundPolicyText => PortalRules.RefundPolicyText(RefundWindowDays, LateRefundPercent);
    public string RefundShort => RefundWindowDays <= 0 ? "Full till start" : $"{RefundWindowDays}d, then {LateRefundPercent}%";

    public override List<FieldError> Validate()
    {
        var errors = new List<FieldError>();
        Check(errors, PortalRules.TierNames.Contains(TierName), nameof(TierName), "Choose the ticket type.");
        Check(errors, Price is >= 0 and <= PortalRules.MaxPrice, nameof(Price),
              $"Price must be between 0 and {PortalRules.MaxPrice:N0}.");
        Check(errors, Capacity >= 1, nameof(Capacity), "Give this ticket type at least 1 seat.");
        Check(errors, Capacity >= Sold, nameof(Capacity),
              $"{Sold:N0} tickets are already sold, so seats cannot go below that.");
        Check(errors, RefundWindowDays is >= 0 and <= 365, nameof(RefundWindowDays), "Use 0 to 365 days.");
        Check(errors, LateRefundPercent is >= 0 and <= 100, nameof(LateRefundPercent), "Use 0 to 100 percent.");
        return errors;
    }
}

/// <summary>Platform commission for one ticket type (table CommissionRates). Read-only for companies.</summary>
public class CommissionRate
{
    public string TierName { get; set; } = "";
    public decimal CommissionPercent { get; set; }
}

/// <summary>One row of the change history of an event (table EventChanges).</summary>
public class EventChange
{
    public int ChangeID { get; set; }
    public int EventID { get; set; }
    public DateTime OldStartTime { get; set; }
    public DateTime OldEndTime { get; set; }
    public DateTime NewStartTime { get; set; }
    public DateTime NewEndTime { get; set; }
    public int OldVenueID { get; set; }
    public int NewVenueID { get; set; }
    public string OldVenueName { get; set; } = "";
    public string NewVenueName { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime ChangedAt { get; set; }

    public string Summary
    {
        get
        {
            string when = $"{OldStartTime:ddd dd MMM, h:mm tt} to {NewStartTime:ddd dd MMM, h:mm tt}";
            return OldVenueID == NewVenueID ? when : $"{when} (venue: {OldVenueName} to {NewVenueName})";
        }
    }
}

public class CompanyStats
{
    public int TotalEvents { get; set; }
    public int TicketsSold { get; set; }
    public decimal Revenue { get; set; }
}