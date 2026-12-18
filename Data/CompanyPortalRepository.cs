using SmartETicketing.Models;

namespace SmartETicketing.Data;

/// <summary>
/// STEP 1 (UI phase): keeps sample data in memory so every screen can be tested without SQL.
/// STEP 2: a SQL Server implementation of ICompanyPortalRepository replaces this one; the forms do not change.
/// The rules below mirror the database (constraints, triggers and usp_RescheduleEvent), and they run the same
/// model validation as the forms.
/// </summary>
public class CompanyPortalRepository : ICompanyPortalRepository
{
    // ---------- sample data (shared by all forms while the app runs) ----------
    private static readonly List<CompanyRecord> Companies = new()
    {
        new() { CompanyID = 1, CompanyName = "Demo Events Co", RegistrationNo = "REG-0001",
                Email = "info@demoevents.pk", Phone = "0300-1234567", Status = "Approved",
                CompanyType = "Concerts & Live Events", City = "Lahore", Website = "www.demoevents.pk",
                Description = "Live music and family events across Lahore.", ContactPerson = "Bilal Ahmed", ContactPhone = "0300-1234567",
                CreatedAt = DateTime.Now.AddDays(-30) }
    };

    private static readonly List<CategoryItem> Categories = new()
    {
        new() { CategoryID = 1, CategoryName = "Sports" },
        new() { CategoryID = 2, CategoryName = "Concert" },
        new() { CategoryID = 3, CategoryName = "Exhibition" },
        new() { CategoryID = 4, CategoryName = "Family and Park" },
        new() { CategoryID = 5, CategoryName = "Cinema" }
    };

    // table CommissionRates: the platform keeps a percentage of every ticket, by ticket type
    private static readonly List<CommissionRate> Rates = new()
    {
        new() { TierName = "VIP", CommissionPercent = 12m },
        new() { TierName = "Standard", CommissionPercent = 10m },
        new() { TierName = "General", CommissionPercent = 8m }
    };

    private static readonly List<VenueItem> Venues = new()
    {
        new() { VenueID = 1, CompanyID = 1, VenueName = "Gaddafi Stadium", VenueType = "Stadium", City = "Lahore", Capacity = 34000 },
        new() { VenueID = 2, CompanyID = 1, VenueName = "Expo Centre Hall", VenueType = "Concert Hall", City = "Lahore", Capacity = 5000 }
    };

    private static readonly List<EventItem> Events = new()
    {
        new() { EventID = 1, VenueID = 2, CategoryID = 2, Title = "Spring Music Night", Description = "An evening of live music.",
                StartTime = DateTime.Today.AddDays(10).AddHours(19), EndTime = DateTime.Today.AddDays(10).AddHours(22), Status = "Upcoming" },
        new() { EventID = 2, VenueID = 1, CategoryID = 1, Title = "Charity Cricket Match",
                StartTime = DateTime.Today.AddDays(-3).AddHours(14), EndTime = DateTime.Today.AddDays(-3).AddHours(19), Status = "Completed" }
    };

    private static readonly List<TierItem> Tiers = new()
    {
        new() { TicketTypeID = 1, EventID = 1, TierName = "VIP", Price = 5000, Capacity = 200, Sold = 12, RefundWindowDays = 7, LateRefundPercent = 50 },
        new() { TicketTypeID = 2, EventID = 1, TierName = "General", Price = 1500, Capacity = 1500, Sold = 140, RefundWindowDays = 3, LateRefundPercent = 25 },
        new() { TicketTypeID = 3, EventID = 2, TierName = "General", Price = 800, Capacity = 20000, Sold = 9200, RefundWindowDays = 3, LateRefundPercent = 25 }
    };

    private static readonly List<EventChange> Changes = new();

    private static int NextId<T>(IEnumerable<T> items, Func<T, int> id) => items.Any() ? items.Max(id) + 1 : 1;

    private static void EnsureValid(IValidatable item)
    {
        var errors = item.Validate();
        if (errors.Count > 0) throw new BusinessRuleException(errors[0].Message, errors[0].Field);
    }

    // ---------- company ----------
    public CompanyRecord? GetCompany(int companyId) => Companies.FirstOrDefault(c => c.CompanyID == companyId);

    private static readonly HashSet<string> ManagerEmails = new(StringComparer.OrdinalIgnoreCase) { "manager@demoevents.pk" };

    public int RegisterCompany(CompanyRecord company, ManagerAccount manager)
    {
        EnsureValid(company);
        EnsureValid(manager);
        if (!ManagerEmails.Add(manager.Email.Trim()))
            throw new BusinessRuleException("This e-mail is already registered.", ManagerFields.Email);
        if (Companies.Any(x => x.RegistrationNo.Equals(company.RegistrationNo.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new BusinessRuleException("A company with this registration number already exists.", nameof(CompanyRecord.RegistrationNo));

        company.CompanyID = NextId(Companies, x => x.CompanyID);
        company.Status = "Pending";
        company.CreatedAt = DateTime.Now;
        Companies.Add(company);
        return company.CompanyID;
    }

    public void UpdateCompany(CompanyRecord company)
    {
        EnsureValid(company);
        var row = GetCompany(company.CompanyID) ?? throw new BusinessRuleException("Company not found.");
        row.CompanyName = company.CompanyName.Trim();
        row.CompanyType = company.CompanyType;
        row.City = company.City.Trim();
        row.Address = company.Address;
        row.Email = company.Email;
        row.Phone = company.Phone;
        row.Website = company.Website;
        row.Description = company.Description;
        row.TaxNumber = company.TaxNumber;
        row.ContactPerson = company.ContactPerson.Trim();
        row.ContactPhone = company.ContactPhone.Trim();
        if (row.Status == "Rejected") { row.Status = "Pending"; row.ReviewNote = null; }   // editing a rejected company sends it for review again
    }

    public CompanyStats GetStats(int companyId)
    {
        var ids = GetEvents(companyId).Select(e => e.EventID).ToHashSet();
        var tiers = Tiers.Where(t => ids.Contains(t.EventID)).ToList();
        return new CompanyStats
        {
            TotalEvents = ids.Count,
            TicketsSold = tiers.Sum(t => t.Sold),
            Revenue = tiers.Sum(t => t.Sold * t.Price)
        };
    }

    // ---------- lookups ----------
    public List<CategoryItem> GetCategories() => Categories.ToList();

    public List<CommissionRate> GetCommissionRates() => Rates.ToList();

    // ---------- venues ----------
    public List<VenueItem> GetVenues(int companyId)
    {
        var list = Venues.Where(v => v.CompanyID == companyId).OrderBy(v => v.VenueName).ToList();
        foreach (var v in list) v.EventCount = Events.Count(e => e.VenueID == v.VenueID);
        return list;
    }

    public int SaveVenue(VenueItem venue)
    {
        EnsureValid(venue);
        if (Venues.Any(x => x.CompanyID == venue.CompanyID && x.VenueID != venue.VenueID &&
                            x.VenueName.Equals(venue.VenueName.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new BusinessRuleException("You already have a venue with this name.", nameof(VenueItem.VenueName));

        if (venue.IsNew)
        {
            venue.VenueID = NextId(Venues, x => x.VenueID);
            venue.VenueName = venue.VenueName.Trim();
            venue.City = venue.City.Trim();
            Venues.Add(venue);
            return venue.VenueID;
        }

        var row = Venues.FirstOrDefault(x => x.VenueID == venue.VenueID && x.CompanyID == venue.CompanyID)
                  ?? throw new BusinessRuleException("Venue not found.");
        foreach (var ev in Events.Where(e => e.VenueID == row.VenueID))
        {
            int allocated = Tiers.Where(t => t.EventID == ev.EventID).Sum(t => t.Capacity);
            if (allocated > venue.Capacity)
                throw new BusinessRuleException(
                    $"'{ev.Title}' already has {allocated:N0} seats in its ticket types, so capacity cannot be lower than that.",
                    nameof(VenueItem.Capacity));
        }
        row.VenueName = venue.VenueName.Trim();
        row.VenueType = venue.VenueType;
        row.City = venue.City.Trim();
        row.Capacity = venue.Capacity;
        return row.VenueID;
    }

    public void DeleteVenue(int venueId)
    {
        if (Events.Any(e => e.VenueID == venueId))
            throw new BusinessRuleException("This venue has events, so it cannot be deleted. Move or remove those events first.");
        Venues.RemoveAll(v => v.VenueID == venueId);
    }

    // ---------- events ----------
    public List<EventItem> GetEvents(int companyId)
    {
        var venues = Venues.Where(v => v.CompanyID == companyId).ToDictionary(v => v.VenueID);
        var list = Events.Where(e => venues.ContainsKey(e.VenueID)).OrderByDescending(e => e.StartTime).ToList();
        foreach (var e in list)
        {
            e.VenueName = venues[e.VenueID].VenueName;
            e.CategoryName = Categories.FirstOrDefault(c => c.CategoryID == e.CategoryID)?.CategoryName ?? "";
            e.TicketsSold = Tiers.Where(t => t.EventID == e.EventID).Sum(t => t.Sold);
        }
        return list;
    }

    /// <summary>Another live event at the same venue and time. This is a warning for the user, not a database rule.</summary>
    public EventItem? FindClash(EventItem ev)
    {
        var clash = Events.FirstOrDefault(x => x.VenueID == ev.VenueID && x.EventID != ev.EventID
                                               && x.Status is not ("Cancelled" or "Completed")
                                               && x.StartTime < ev.EndTime && ev.StartTime < x.EndTime);
        if (clash != null)
            clash.VenueName = Venues.FirstOrDefault(v => v.VenueID == clash.VenueID)?.VenueName ?? "";
        return clash;
    }

    public int SaveEvent(EventItem ev, int companyId)
    {
        EnsureValid(ev);
        var venue = Venues.FirstOrDefault(v => v.VenueID == ev.VenueID && v.CompanyID == companyId)
                    ?? throw new BusinessRuleException("Choose one of your own venues.", nameof(EventItem.VenueID));

        if (ev.IsNew)
        {
            if (GetCompany(companyId)?.CanCreateEvents != true)
                throw new BusinessRuleException("Only an approved company can create events.");
            ev.EventID = NextId(Events, x => x.EventID);
            ev.Title = ev.Title.Trim();
            ev.Status = "Upcoming";
            Events.Add(ev);
            return ev.EventID;
        }

        var row = Events.FirstOrDefault(x => x.EventID == ev.EventID) ?? throw new BusinessRuleException("Event not found.");
        if (!row.IsEditable) throw new BusinessRuleException("Cancelled or completed events cannot be edited.");

        bool moved = row.StartTime != ev.StartTime || row.EndTime != ev.EndTime || row.VenueID != ev.VenueID;
        if (moved && Tiers.Any(t => t.EventID == row.EventID && t.Sold > 0))
            throw new BusinessRuleException(
                "Tickets are already sold. Use Reschedule to change the date, time or venue, so customers are told and can claim a refund.",
                nameof(EventItem.StartTime));

        int allocated = Tiers.Where(t => t.EventID == row.EventID).Sum(t => t.Capacity);
        if (allocated > venue.Capacity)
            throw new BusinessRuleException(
                $"{venue.VenueName} holds {venue.Capacity:N0} people but this event already has {allocated:N0} seats in its ticket types.",
                nameof(EventItem.VenueID));

        row.VenueID = ev.VenueID;
        row.CategoryID = ev.CategoryID;
        row.Title = ev.Title.Trim();
        row.Description = ev.Description;
        row.StartTime = ev.StartTime;
        row.EndTime = ev.EndTime;      // the status is changed only through ChangeStatus / RescheduleEvent / CancelEvent
        return row.EventID;
    }

    public void ChangeStatus(int eventId, string status)
    {
        var row = Events.FirstOrDefault(e => e.EventID == eventId) ?? throw new BusinessRuleException("Event not found.");
        if (!PortalRules.CanChangeStatus(row.Status, status))
            throw new BusinessRuleException($"A {row.Status.ToLowerInvariant()} event cannot become {status.ToLowerInvariant()}.");
        row.Status = status;
    }

    /// <summary>In SQL this single UPDATE fires trg_Events_Cancel, which cancels tickets and creates the refunds.</summary>
    public void CancelEvent(int eventId) => ChangeStatus(eventId, "Cancelled");

    /// <summary>Mirrors usp_RescheduleEvent.</summary>
    public int RescheduleEvent(int eventId, int companyId, DateTime newStart, DateTime newEnd, int? newVenueId, string reason)
    {
        var row = Events.FirstOrDefault(e => e.EventID == eventId) ?? throw new BusinessRuleException("Event not found.");
        var oldVenue = Venues.First(v => v.VenueID == row.VenueID);
        if (oldVenue.CompanyID != companyId)
            throw new BusinessRuleException("This event belongs to another company.");
        if (!row.CanReschedule)
            throw new BusinessRuleException("Only an upcoming or already rescheduled event can be rescheduled.");
        if (newEnd <= newStart)
            throw new BusinessRuleException("The event must end after it starts.", RescheduleFields.End);
        if (newStart <= DateTime.Now)
            throw new BusinessRuleException("The new start must be in the future.", RescheduleFields.Date);
        if (reason.Trim().Length is < 5 or > 200)
            throw new BusinessRuleException("Tell customers why (5 to 200 characters).", RescheduleFields.Reason);

        int venueId = newVenueId ?? row.VenueID;
        var venue = Venues.FirstOrDefault(v => v.VenueID == venueId && v.CompanyID == companyId)
                    ?? throw new BusinessRuleException("Choose one of your own venues.", RescheduleFields.Venue);
        if (newStart == row.StartTime && newEnd == row.EndTime && venueId == row.VenueID)
            throw new BusinessRuleException("Nothing has changed.", RescheduleFields.Date);

        int allocated = Tiers.Where(t => t.EventID == eventId).Sum(t => t.Capacity);
        if (allocated > venue.Capacity)
            throw new BusinessRuleException(
                $"{venue.VenueName} holds {venue.Capacity:N0} people but this event has {allocated:N0} seats in its ticket types.",
                RescheduleFields.Venue);

        var change = new EventChange
        {
            ChangeID = NextId(Changes, c => c.ChangeID),
            EventID = eventId,
            OldStartTime = row.StartTime,
            OldEndTime = row.EndTime,
            NewStartTime = newStart,
            NewEndTime = newEnd,
            OldVenueID = row.VenueID,
            NewVenueID = venueId,
            Reason = reason.Trim(),
            ChangedAt = DateTime.Now
        };
        Changes.Add(change);

        row.StartTime = newStart;
        row.EndTime = newEnd;
        row.VenueID = venueId;
        row.Status = "Rescheduled";
        return change.ChangeID;
    }

    public List<EventChange> GetEventChanges(int eventId)
    {
        var list = Changes.Where(c => c.EventID == eventId).OrderByDescending(c => c.ChangedAt).ToList();
        foreach (var c in list)
        {
            c.OldVenueName = Venues.FirstOrDefault(v => v.VenueID == c.OldVenueID)?.VenueName ?? "";
            c.NewVenueName = Venues.FirstOrDefault(v => v.VenueID == c.NewVenueID)?.VenueName ?? "";
        }
        return list;
    }

    // ---------- ticket types ----------
    public List<TierItem> GetTiers(int eventId)
    {
        var list = Tiers.Where(t => t.EventID == eventId).OrderBy(t => PortalRules.TierRank(t.TierName)).ToList();
        foreach (var t in list)
            t.CommissionPercent = Rates.FirstOrDefault(r => r.TierName == t.TierName)?.CommissionPercent ?? 0m;
        return list;
    }

    public (int VenueCapacity, int Allocated) GetCapacityInfo(int eventId)
    {
        var ev = Events.First(e => e.EventID == eventId);
        var venue = Venues.First(v => v.VenueID == ev.VenueID);
        return (venue.Capacity, Tiers.Where(t => t.EventID == eventId).Sum(t => t.Capacity));
    }

    public int SaveTier(TierItem tier)
    {
        EnsureValid(tier);
        var ev = Events.FirstOrDefault(e => e.EventID == tier.EventID) ?? throw new BusinessRuleException("Event not found.");
        if (!ev.IsEditable) throw new BusinessRuleException("Ticket types can only be changed for upcoming, rescheduled or active events.");

        if (Tiers.Any(x => x.EventID == tier.EventID && x.TicketTypeID != tier.TicketTypeID && x.TierName == tier.TierName))
            throw new BusinessRuleException($"This event already has a {tier.TierName} ticket type.", nameof(TierItem.TierName));

        var (venueCap, allocated) = GetCapacityInfo(tier.EventID);
        int others = allocated - (Tiers.FirstOrDefault(x => x.TicketTypeID == tier.TicketTypeID)?.Capacity ?? 0);
        if (others + tier.Capacity > venueCap)
            throw new BusinessRuleException(
                $"The venue holds {venueCap:N0} people. You can give at most {Math.Max(0, venueCap - others):N0} seats to this ticket type.",
                nameof(TierItem.Capacity));

        if (tier.IsNew)
        {
            tier.TicketTypeID = NextId(Tiers, x => x.TicketTypeID);
            tier.Sold = 0;
            Tiers.Add(tier);
            return tier.TicketTypeID;
        }

        var row = Tiers.First(x => x.TicketTypeID == tier.TicketTypeID);
        if (tier.Capacity < row.Sold)
            throw new BusinessRuleException($"{row.Sold:N0} tickets are already sold, so seats cannot go below that.", nameof(TierItem.Capacity));
        row.Price = tier.Price;
        row.Capacity = tier.Capacity;
        row.RefundWindowDays = tier.RefundWindowDays;
        row.LateRefundPercent = tier.LateRefundPercent;
        return row.TicketTypeID;
    }

    public void DeleteTier(int ticketTypeId)
    {
        var row = Tiers.FirstOrDefault(x => x.TicketTypeID == ticketTypeId) ?? throw new BusinessRuleException("Ticket type not found.");
        if (row.Sold > 0)
            throw new BusinessRuleException("Tickets of this type are already sold, so it cannot be deleted.");
        Tiers.Remove(row);
    }
}