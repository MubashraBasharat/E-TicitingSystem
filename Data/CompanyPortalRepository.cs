using SmartETicketing.Models;

namespace SmartETicketing.Data;

/// <summary>
/// Data access for the Company Dashboard module.
/// STEP 1 (UI phase): works on in-memory sample data so every screen can be tested without SQL.
/// STEP 2: only the bodies of these methods are replaced with SQL; the forms stay unchanged.
/// The business rules below mirror the database constraints, so users see friendly messages.
/// </summary>
public class CompanyPortalRepository
{
    // ---------- sample data (shared by all forms while the app is running) ----------
    private static readonly List<CompanyRecord> Companies = new()
    {
        new() { CompanyID = 1, CompanyName = "Demo Events Co", RegistrationNo = "REG-0001",
                Email = "info@demoevents.pk", Phone = "0300-1234567", Status = "Approved",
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

    private static readonly List<VenueItem> Venues = new()
    {
        new() { VenueID = 1, CompanyID = 1, VenueName = "Gaddafi Stadium", VenueType = "Stadium", City = "Lahore", Capacity = 34000 },
        new() { VenueID = 2, CompanyID = 1, VenueName = "Expo Centre Hall", VenueType = "Concert Hall", City = "Lahore", Capacity = 5000 }
    };

    private static readonly List<EventItem> Events = new()
    {
        new() { EventID = 1, VenueID = 2, CategoryID = 2, Title = "Spring Music Night", Description = "An evening of live music.",
                StartTime = DateTime.Today.AddDays(10).AddHours(19), EndTime = DateTime.Today.AddDays(10).AddHours(22), Status = "Upcoming" }
    };

    private static readonly List<TierItem> Tiers = new()
    {
        new() { TicketTypeID = 1, EventID = 1, TierName = "VIP", Price = 5000, Capacity = 200, Sold = 12 },
        new() { TicketTypeID = 2, EventID = 1, TierName = "General", Price = 1500, Capacity = 1500, Sold = 140 }
    };

    private static int NextId<T>(IEnumerable<T> items, Func<T, int> id) => items.Any() ? items.Max(id) + 1 : 1;

    // ---------- company ----------
    public CompanyRecord? GetCompany(int companyId) => Companies.FirstOrDefault(c => c.CompanyID == companyId);

    public int RegisterCompany(CompanyRecord c)
    {
        if (Companies.Any(x => x.RegistrationNo.Equals(c.RegistrationNo, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("A company with this registration number already exists.");
        c.CompanyID = NextId(Companies, x => x.CompanyID);
        c.Status = "Pending";
        c.CreatedAt = DateTime.Now;
        Companies.Add(c);
        return c.CompanyID;
    }

    public void UpdateCompany(CompanyRecord c)
    {
        var row = GetCompany(c.CompanyID) ?? throw new InvalidOperationException("Company not found.");
        row.CompanyName = c.CompanyName;
        row.Email = c.Email;
        row.Phone = c.Phone;
    }

    public CompanyStats GetStats(int companyId)
    {
        var events = GetEvents(companyId);
        var ids = events.Select(e => e.EventID).ToHashSet();
        var tiers = Tiers.Where(t => ids.Contains(t.EventID)).ToList();
        return new CompanyStats
        {
            TotalEvents = events.Count,
            TicketsSold = tiers.Sum(t => t.Sold),
            Revenue = tiers.Sum(t => t.Sold * t.Price)
        };
    }

    // ---------- categories ----------
    public List<CategoryItem> GetCategories() => Categories.ToList();

    // ---------- venues ----------
    public List<VenueItem> GetVenues(int companyId)
    {
        var list = Venues.Where(v => v.CompanyID == companyId).OrderBy(v => v.VenueName).ToList();
        foreach (var v in list) v.EventCount = Events.Count(e => e.VenueID == v.VenueID);
        return list;
    }

    /// <summary>Inserts (VenueID = 0) or updates a venue and returns its id.</summary>
    public int SaveVenue(VenueItem v)
    {
        if (Venues.Any(x => x.CompanyID == v.CompanyID && x.VenueID != v.VenueID &&
                            x.VenueName.Equals(v.VenueName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("You already have a venue with this name.");

        if (v.VenueID == 0)
        {
            v.VenueID = NextId(Venues, x => x.VenueID);
            Venues.Add(v);
            return v.VenueID;
        }

        var row = Venues.First(x => x.VenueID == v.VenueID);
        foreach (var ev in Events.Where(e => e.VenueID == v.VenueID))
        {
            int allocated = Tiers.Where(t => t.EventID == ev.EventID).Sum(t => t.Capacity);
            if (allocated > v.Capacity)
                throw new InvalidOperationException(
                    $"'{ev.Title}' already has {allocated:N0} tickets set up. Capacity cannot be lower than that.");
        }
        row.VenueName = v.VenueName;
        row.VenueType = v.VenueType;
        row.City = v.City;
        row.Capacity = v.Capacity;
        return row.VenueID;
    }

    public void DeleteVenue(int venueId)
    {
        if (Events.Any(e => e.VenueID == venueId))
            throw new InvalidOperationException("This venue has events and cannot be deleted. Remove or move its events first.");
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

    /// <summary>Inserts (EventID = 0) or updates an event and returns its id.</summary>
    public int SaveEvent(EventItem e, int companyId)
    {
        var company = GetCompany(companyId);
        if (e.EventID == 0 && company?.Status != "Approved")
            throw new InvalidOperationException("Only an approved company can create events.");

        if (e.EndTime <= e.StartTime)
            throw new InvalidOperationException("The event must end after it starts.");

        bool clash = Events.Any(x => x.VenueID == e.VenueID && x.EventID != e.EventID && x.Status != "Cancelled"
                                     && x.StartTime < e.EndTime && e.StartTime < x.EndTime);
        if (clash)
            throw new InvalidOperationException("This venue is already booked for another event at that time.");

        if (e.EventID == 0)
        {
            e.EventID = NextId(Events, x => x.EventID);
            e.Status = "Upcoming";
            Events.Add(e);
            return e.EventID;
        }

        var row = Events.First(x => x.EventID == e.EventID);
        if (row.Status == "Cancelled") throw new InvalidOperationException("A cancelled event cannot be edited.");
        int allocated = Tiers.Where(t => t.EventID == row.EventID).Sum(t => t.Capacity);
        var venue = Venues.First(v => v.VenueID == e.VenueID);
        if (allocated > venue.Capacity)
            throw new InvalidOperationException($"That venue holds {venue.Capacity:N0} people but this event has {allocated:N0} tickets set up.");

        row.VenueID = e.VenueID;
        row.CategoryID = e.CategoryID;
        row.Title = e.Title;
        row.Description = e.Description;
        row.StartTime = e.StartTime;
        row.EndTime = e.EndTime;
        row.Status = e.Status;
        return row.EventID;
    }

    /// <summary>In SQL this single UPDATE fires trg_Events_Cancel, which cancels tickets and creates the refunds.</summary>
    public void CancelEvent(int eventId)
    {
        var row = Events.First(e => e.EventID == eventId);
        row.Status = "Cancelled";
    }

    // ---------- ticket types ----------
    public List<TierItem> GetTiers(int eventId)
    {
        string[] order = { "VIP", "Standard", "General" };
        return Tiers.Where(t => t.EventID == eventId).OrderBy(t => Array.IndexOf(order, t.TierName)).ToList();
    }

    /// <summary>How many seats the venue holds and how many are already given to ticket types of this event.</summary>
    public (int VenueCapacity, int Allocated) GetCapacityInfo(int eventId)
    {
        var ev = Events.First(e => e.EventID == eventId);
        var venue = Venues.First(v => v.VenueID == ev.VenueID);
        return (venue.Capacity, Tiers.Where(t => t.EventID == eventId).Sum(t => t.Capacity));
    }

    public int SaveTier(TierItem t)
    {
        if (t.Price < 0) throw new InvalidOperationException("Price cannot be negative.");
        if (t.Capacity <= 0) throw new InvalidOperationException("Capacity must be at least 1.");
        if (Tiers.Any(x => x.EventID == t.EventID && x.TicketTypeID != t.TicketTypeID && x.TierName == t.TierName))
            throw new InvalidOperationException($"This event already has a {t.TierName} ticket type.");

        var (venueCap, allocated) = GetCapacityInfo(t.EventID);
        int others = allocated - (Tiers.FirstOrDefault(x => x.TicketTypeID == t.TicketTypeID)?.Capacity ?? 0);
        if (others + t.Capacity > venueCap)
            throw new InvalidOperationException($"The venue holds {venueCap:N0} people. You can give at most {venueCap - others:N0} seats to this ticket type.");

        if (t.TicketTypeID == 0)
        {
            t.TicketTypeID = NextId(Tiers, x => x.TicketTypeID);
            Tiers.Add(t);
            return t.TicketTypeID;
        }

        var row = Tiers.First(x => x.TicketTypeID == t.TicketTypeID);
        if (t.Capacity < row.Sold)
            throw new InvalidOperationException($"{row.Sold:N0} tickets are already sold, so capacity cannot go below that.");
        row.Price = t.Price;
        row.Capacity = t.Capacity;
        return row.TicketTypeID;
    }

    public void DeleteTier(int ticketTypeId)
    {
        var row = Tiers.First(x => x.TicketTypeID == ticketTypeId);
        if (row.Sold > 0) throw new InvalidOperationException("Tickets of this type are already sold, so it cannot be deleted.");
        Tiers.Remove(row);
    }
}