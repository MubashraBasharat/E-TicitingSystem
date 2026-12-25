using SmartETicketing.Models;

namespace SmartETicketing.Data;

/// <summary>
/// A business rule was broken (duplicate name, venue in use, seats over capacity...).
/// The message is written for the user. Field names the property it belongs to, so a form can show it
/// under the right input.
/// </summary>
public class BusinessRuleException : Exception
{
    public string? Field { get; }

    public BusinessRuleException(string message, string? field = null) : base(message)
    {
        Field = field;
    }
}

/// <summary>
/// Everything the company screens need from storage. The forms depend only on this interface,
/// so the sample-data implementation can be replaced by the SQL Server one without touching any form.
/// </summary>
public interface ICompanyPortalRepository
{
    // company
    CompanyRecord? GetCompany(int companyId);
    /// <summary>Creates the company as Pending together with its manager login, in one step (usp_RegisterCompany).</summary>
    int RegisterCompany(CompanyRecord company, ManagerAccount manager);
    void UpdateCompany(CompanyRecord company);
    CompanyStats GetStats(int companyId);

    // lookups
    List<CategoryItem> GetCategories();
    List<CommissionRate> GetCommissionRates();

    /// <summary>Platform commission (percent) for events of one category (table CommissionRates, 10 to 20 percent).</summary>
    decimal CommissionForCategory(int categoryId) => GetCommissionRates().FirstOrDefault()?.CommissionPercent ?? 0m;

    // venues
    List<VenueItem> GetVenues(int companyId);
    int SaveVenue(VenueItem venue);
    void DeleteVenue(int venueId);

    // events
    List<EventItem> GetEvents(int companyId);
    EventItem? FindClash(EventItem ev);
    int SaveEvent(EventItem ev, int companyId);
    void ChangeStatus(int eventId, string status);
    void CancelEvent(int eventId);

    /// <summary>Moves an event to a new time and/or venue, marks it Rescheduled and records the change (usp_RescheduleEvent).</summary>
    int RescheduleEvent(int eventId, int companyId, DateTime newStart, DateTime newEnd, int? newVenueId, string reason);
    List<EventChange> GetEventChanges(int eventId);

    // ticket types
    List<TierItem> GetTiers(int eventId);
    (int VenueCapacity, int Allocated) GetCapacityInfo(int eventId);
    int SaveTier(TierItem tier);
    void DeleteTier(int ticketTypeId);
}