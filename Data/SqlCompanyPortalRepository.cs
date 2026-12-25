#nullable enable
using System.Data;
using Microsoft.Data.SqlClient;
using SmartETicketing.Models;

namespace SmartETicketing.Data;

/// <summary>
/// STEP 2 of the company module: the SQL Server version of ICompanyPortalRepository.
/// The forms (VenueForm, EventForm, TicketTypeForm) did not change - they only talk to the interface.
/// Rules live in two places on purpose: the model Validate() methods (friendly messages) and the database
/// (constraints, trg_Events_CheckCompany, trg_Events_Cancel, usp_RescheduleEvent).
/// Needs Database/13_Changes.sql (Rescheduled status, EventChanges, CommissionRates by event type).
/// </summary>
public class SqlCompanyPortalRepository : ICompanyPortalRepository
{
    // ------------------------------------------------------------------ small helpers
    private static DataTable Table(string sql, params SqlParameter[] p) => UserModuleDb.Table(sql, p);

    private static int Exec(string sql, params SqlParameter[] p)
    {
        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.AddRange(p);
        return cmd.ExecuteNonQuery();
    }

    private static object? Scalar(string sql, params SqlParameter[] p)
    {
        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.AddRange(p);
        object? v = cmd.ExecuteScalar();
        return v == DBNull.Value ? null : v;
    }

    private static int Int(object? v) => v == null ? 0 : Convert.ToInt32(v);

    private static SqlParameter P(string name, object? value) => new(name, value ?? DBNull.Value);

    private static void EnsureValid(IValidatable item)
    {
        var errors = item.Validate();
        if (errors.Count > 0) throw new BusinessRuleException(errors[0].Message, errors[0].Field);
    }

    /// <summary>Turns a SQL error into a message the user can understand.</summary>
    private static BusinessRuleException Translate(SqlException ex, string? field = null)
    {
        if (ex.Number is 2627 or 2601)
            return new BusinessRuleException("This name is already used. Choose another one.", field);
        if (ex.Number == 547)
            return new BusinessRuleException("This record is in use (tickets, bookings or events depend on it), so it cannot be changed or deleted.", field);
        if (ex.Number >= 50000)
            return new BusinessRuleException(ex.Message, field);
        return new BusinessRuleException("Database error: " + ex.Message, field);
    }

    private static T Guard<T>(Func<T> work, string? field = null)
    {
        try { return work(); }
        catch (SqlException ex) { throw Translate(ex, field); }
    }

    private static void Guard(Action work, string? field = null) => Guard<int>(() => { work(); return 0; }, field);

    // ------------------------------------------------------------------ company
    // Profile fields and registration come from Hamna's design (needs Database/13_Company_Profile_Registration.sql).
    private readonly int? _companyId;

    /// <param name="companyId">The signed-in company, or null while a new company is being registered.</param>
    public SqlCompanyPortalRepository(int? companyId = null) { _companyId = companyId; }

    private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
    private static string Text(DataRow r, string col) => r[col] == DBNull.Value ? "" : r[col].ToString()!;
    private static string? NText(DataRow r, string col) => r[col] == DBNull.Value ? null : r[col].ToString();

    public CompanyRecord? GetCompany(int companyId) => Guard(() =>
    {
        if (_companyId != null && companyId != _companyId) return null;      // never another company's profile
        DataTable t = Table(
            @"SELECT CompanyID, CompanyName, RegistrationNo, CompanyType, City, Address, Phone, Email, Website, Description,
                     TaxNumber, ContactPerson, ContactPhone, Status, CreatedAt, ReviewedAt, ReviewNote
              FROM Companies WHERE CompanyID = @c", P("@c", companyId));
        if (t.Rows.Count == 0) return null;
        DataRow r = t.Rows[0];
        return new CompanyRecord
        {
            CompanyID = Convert.ToInt32(r["CompanyID"]),
            CompanyName = Text(r, "CompanyName"),
            RegistrationNo = Text(r, "RegistrationNo"),
            CompanyType = Text(r, "CompanyType") is { Length: > 0 } ct ? ct : "Other",
            City = Text(r, "City"),
            Address = NText(r, "Address"),
            Phone = NText(r, "Phone"),
            Email = NText(r, "Email"),
            Website = NText(r, "Website"),
            Description = NText(r, "Description"),
            TaxNumber = NText(r, "TaxNumber"),
            ContactPerson = Text(r, "ContactPerson"),
            ContactPhone = Text(r, "ContactPhone"),
            Status = Text(r, "Status"),
            CreatedAt = Convert.ToDateTime(r["CreatedAt"]),
            ReviewedAt = r["ReviewedAt"] == DBNull.Value ? null : Convert.ToDateTime(r["ReviewedAt"]),
            ReviewNote = NText(r, "ReviewNote")
        };
    });

    /// <summary>Company (Pending) + its manager login in one transaction (usp_RegisterCompany).</summary>
    public int RegisterCompany(CompanyRecord company, ManagerAccount manager)
    {
        EnsureValid(company);
        EnsureValid(manager);

        // salted SHA-256, exactly as 03_Users.sql describes: Hash = SHA-256(Salt + Password), 64 hex characters
        string salt = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                          System.Text.Encoding.UTF8.GetBytes(salt + manager.Password)));
        try
        {
            using var con = UserModuleDb.Open();
            using var cmd = new SqlCommand("usp_RegisterCompany", con) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@CompanyName", company.CompanyName.Trim());
            cmd.Parameters.AddWithValue("@RegistrationNo", company.RegistrationNo.Trim());
            cmd.Parameters.AddWithValue("@CompanyType", company.CompanyType);
            cmd.Parameters.AddWithValue("@City", company.City.Trim());
            cmd.Parameters.AddWithValue("@Address", (object?)Blank(company.Address) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Phone", (object?)Blank(company.Phone) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Email", (object?)Blank(company.Email) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Website", (object?)Blank(company.Website) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Description", (object?)Blank(company.Description) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@TaxNumber", (object?)Blank(company.TaxNumber) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ContactPerson", company.ContactPerson.Trim());
            cmd.Parameters.AddWithValue("@ContactPhone", company.ContactPhone.Trim());
            cmd.Parameters.AddWithValue("@ManagerName", manager.FullName.Trim());
            cmd.Parameters.AddWithValue("@ManagerEmail", manager.Email.Trim());
            cmd.Parameters.AddWithValue("@ManagerPhone", (object?)Blank(manager.Phone) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@PasswordSalt", salt);
            cmd.Parameters.AddWithValue("@PasswordHash", hash);
            var id = new SqlParameter("@CompanyID", SqlDbType.Int) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(id);
            cmd.ExecuteNonQuery();
            return Convert.ToInt32(id.Value);
        }
        catch (SqlException ex)
        {
            // 50060 = registration number used, 50061 = e-mail used
            string? field = ex.Number switch { 50060 => nameof(CompanyRecord.RegistrationNo), 50061 => ManagerFields.Email, _ => null };
            throw new BusinessRuleException(ex.Number >= 50000 ? ex.Message : "Database error: " + ex.Message, field);
        }
    }

    public void UpdateCompany(CompanyRecord company)
    {
        EnsureValid(company);
        if (_companyId != null && company.CompanyID != _companyId)
            throw new BusinessRuleException("You can only edit your own company.");

        // a rejected company that is edited goes back to Pending, so the admin reviews it again
        int rows = Guard(() => Exec(
            @"UPDATE Companies
              SET CompanyName = @n, CompanyType = @t, City = @city, Address = @a, Phone = @ph, Email = @e, Website = @w,
                  Description = @d, TaxNumber = @tax, ContactPerson = @cp, ContactPhone = @cph,
                  Status     = CASE WHEN Status = 'Rejected' THEN 'Pending' ELSE Status END,
                  ReviewNote = CASE WHEN Status = 'Rejected' THEN NULL ELSE ReviewNote END
              WHERE CompanyID = @id",
            P("@n", company.CompanyName.Trim()), P("@t", company.CompanyType), P("@city", company.City.Trim()),
            P("@a", Blank(company.Address)), P("@ph", Blank(company.Phone)), P("@e", Blank(company.Email)),
            P("@w", Blank(company.Website)), P("@d", Blank(company.Description)), P("@tax", Blank(company.TaxNumber)),
            P("@cp", company.ContactPerson.Trim()), P("@cph", company.ContactPhone.Trim()), P("@id", company.CompanyID)));
        if (rows == 0) throw new BusinessRuleException("Company not found.");
    }

    public CompanyStats GetStats(int companyId) => Guard(() =>
    {
        DataTable t = Table(
            @"SELECT (SELECT COUNT(*) FROM Events e JOIN Venues v ON v.VenueID = e.VenueID WHERE v.CompanyID = @c) AS TotalEvents,
                     COUNT(t.TicketID) AS TicketsSold,
                     ISNULL(SUM(b.UnitPrice), 0) AS Revenue
              FROM Tickets t
              JOIN Bookings b     ON b.BookingID = t.BookingID
              JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
              JOIN Events e       ON e.EventID = tt.EventID
              JOIN Venues v       ON v.VenueID = e.VenueID
              WHERE v.CompanyID = @c AND t.Status IN ('Active', 'Used')", P("@c", companyId));
        DataRow r = t.Rows[0];
        return new CompanyStats
        {
            TotalEvents = Convert.ToInt32(r["TotalEvents"]),
            TicketsSold = Convert.ToInt32(r["TicketsSold"]),
            Revenue = Convert.ToDecimal(r["Revenue"])
        };
    });

    // ------------------------------------------------------------------ lookups
    public List<CategoryItem> GetCategories() => Guard(() =>
        Table("SELECT CategoryID, CategoryName FROM Categories ORDER BY CategoryName").Rows.Cast<DataRow>()
            .Select(r => new CategoryItem { CategoryID = Convert.ToInt32(r["CategoryID"]), CategoryName = r["CategoryName"].ToString()! })
            .ToList());

    /// <summary>The default platform rate, shown for every ticket type. The exact rate of an event depends on its type: see CommissionForCategory.</summary>
    public List<CommissionRate> GetCommissionRates()
    {
        decimal rate = Guard(() => Scalar("SELECT RatePercent FROM CommissionRates WHERE CategoryID IS NULL") is { } v ? Convert.ToDecimal(v) : 10m);
        return PortalRules.TierNames.Select(n => new CommissionRate { TierName = n, CommissionPercent = rate }).ToList();
    }

    public decimal CommissionForCategory(int categoryId) => Guard(() =>
    {
        object? v = Scalar(
            @"SELECT COALESCE((SELECT RatePercent FROM CommissionRates WHERE CategoryID = @k),
                              (SELECT RatePercent FROM CommissionRates WHERE CategoryID IS NULL), 10)", P("@k", categoryId));
        return v == null ? 10m : Convert.ToDecimal(v);
    });

    // ------------------------------------------------------------------ venues
    public List<VenueItem> GetVenues(int companyId) => Guard(() =>
        Table(@"SELECT v.VenueID, v.CompanyID, v.VenueName, v.VenueType, v.City, v.Capacity,
                       (SELECT COUNT(*) FROM Events e WHERE e.VenueID = v.VenueID) AS EventCount
                FROM Venues v WHERE v.CompanyID = @c ORDER BY v.VenueName", P("@c", companyId))
            .Rows.Cast<DataRow>().Select(r => new VenueItem
            {
                VenueID = Convert.ToInt32(r["VenueID"]),
                CompanyID = Convert.ToInt32(r["CompanyID"]),
                VenueName = r["VenueName"].ToString()!,
                VenueType = r["VenueType"].ToString()!,
                City = r["City"].ToString()!,
                Capacity = Convert.ToInt32(r["Capacity"]),
                EventCount = Convert.ToInt32(r["EventCount"])
            }).ToList());

    public int SaveVenue(VenueItem venue)
    {
        EnsureValid(venue);
        if (venue.IsNew)
        {
            return Guard(() => Int(Scalar(
                @"INSERT INTO Venues (CompanyID, VenueName, VenueType, City, Capacity) VALUES (@c, @n, @t, @city, @cap);
                  SELECT CAST(SCOPE_IDENTITY() AS INT);",
                P("@c", venue.CompanyID), P("@n", venue.VenueName.Trim()), P("@t", venue.VenueType),
                P("@city", venue.City.Trim()), P("@cap", venue.Capacity))),
                nameof(VenueItem.VenueName));
        }

        // an existing venue may not become smaller than the seats already given to its events
        DataTable events = Table(
            @"SELECT e.Title, ISNULL((SELECT SUM(tt.Capacity) FROM TicketTypes tt WHERE tt.EventID = e.EventID), 0) AS Allocated
              FROM Events e WHERE e.VenueID = @v AND e.Status NOT IN ('Cancelled', 'Completed')", P("@v", venue.VenueID));
        foreach (DataRow r in events.Rows)
        {
            int allocated = Convert.ToInt32(r["Allocated"]);
            if (allocated > venue.Capacity)
                throw new BusinessRuleException(
                    $"'{r["Title"]}' already has {allocated:N0} seats in its ticket types, so capacity cannot be lower than that.",
                    nameof(VenueItem.Capacity));
        }

        int rows = Guard(() => Exec(
            @"UPDATE Venues SET VenueName = @n, VenueType = @t, City = @city, Capacity = @cap
              WHERE VenueID = @v AND CompanyID = @c",
            P("@n", venue.VenueName.Trim()), P("@t", venue.VenueType), P("@city", venue.City.Trim()),
            P("@cap", venue.Capacity), P("@v", venue.VenueID), P("@c", venue.CompanyID)),
            nameof(VenueItem.VenueName));
        if (rows == 0) throw new BusinessRuleException("Venue not found.");
        return venue.VenueID;
    }

    public void DeleteVenue(int venueId)
    {
        if (Int(Scalar("SELECT COUNT(*) FROM Events WHERE VenueID = @v", P("@v", venueId))) > 0)
            throw new BusinessRuleException("This venue has events, so it cannot be deleted. Move or remove those events first.");
        Guard(() => Exec("DELETE FROM Venues WHERE VenueID = @v", P("@v", venueId)));
    }

    // ------------------------------------------------------------------ events
    private const string EventSelect =
        @"SELECT e.EventID, e.VenueID, e.CategoryID, e.Title, e.Description, e.StartTime, e.EndTime, e.Status,
                 v.VenueName, c.CategoryName,
                 (SELECT COUNT(*) FROM Tickets t JOIN Bookings b ON b.BookingID = t.BookingID
                    JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
                  WHERE tt.EventID = e.EventID AND t.Status IN ('Active', 'Used')) AS TicketsSold
          FROM Events e
          JOIN Venues v ON v.VenueID = e.VenueID
          JOIN Categories c ON c.CategoryID = e.CategoryID ";

    private static EventItem MapEvent(DataRow r) => new()
    {
        EventID = Convert.ToInt32(r["EventID"]),
        VenueID = Convert.ToInt32(r["VenueID"]),
        CategoryID = Convert.ToInt32(r["CategoryID"]),
        Title = r["Title"].ToString()!,
        Description = r["Description"] as string,
        StartTime = Convert.ToDateTime(r["StartTime"]),
        EndTime = Convert.ToDateTime(r["EndTime"]),
        Status = r["Status"].ToString()!,
        VenueName = r["VenueName"].ToString()!,
        CategoryName = r["CategoryName"].ToString()!,
        TicketsSold = Convert.ToInt32(r["TicketsSold"])
    };

    public List<EventItem> GetEvents(int companyId) => Guard(() =>
        Table(EventSelect + "WHERE v.CompanyID = @c ORDER BY e.StartTime DESC", P("@c", companyId))
            .Rows.Cast<DataRow>().Select(MapEvent).ToList());

    public EventItem? FindClash(EventItem ev) => Guard(() =>
    {
        DataTable t = Table(
            EventSelect + @"WHERE e.VenueID = @v AND e.EventID <> @id AND e.Status NOT IN ('Cancelled', 'Completed')
                              AND e.StartTime < @end AND @start < e.EndTime",
            P("@v", ev.VenueID), P("@id", ev.EventID), P("@start", ev.StartTime), P("@end", ev.EndTime));
        return t.Rows.Count == 0 ? null : MapEvent(t.Rows[0]);
    });

    private EventItem? GetEvent(int eventId) => Guard(() =>
    {
        DataTable t = Table(EventSelect + "WHERE e.EventID = @e", P("@e", eventId));
        return t.Rows.Count == 0 ? null : MapEvent(t.Rows[0]);
    });

    private VenueItem? GetVenue(int venueId, int companyId) =>
        GetVenues(companyId).FirstOrDefault(v => v.VenueID == venueId);

    private static int Allocated(int eventId) =>
        Int(Scalar("SELECT ISNULL(SUM(Capacity), 0) FROM TicketTypes WHERE EventID = @e", P("@e", eventId)));

    public int SaveEvent(EventItem ev, int companyId)
    {
        EnsureValid(ev);
        VenueItem venue = GetVenue(ev.VenueID, companyId)
                          ?? throw new BusinessRuleException("Choose one of your own venues.", nameof(EventItem.VenueID));

        if (ev.IsNew)
        {
            string status = Convert.ToString(Scalar("SELECT Status FROM Companies WHERE CompanyID = @c", P("@c", companyId))) ?? "";
            if (status != "Approved")
                throw new BusinessRuleException("Only an approved company can create events. Please wait for the Admin to approve your company.");

            return Guard(() => Int(Scalar(
                @"INSERT INTO Events (VenueID, CategoryID, Title, Description, StartTime, EndTime, Status)
                  VALUES (@v, @cat, @t, @d, @s, @e, 'Upcoming');
                  SELECT CAST(SCOPE_IDENTITY() AS INT);",
                P("@v", ev.VenueID), P("@cat", ev.CategoryID), P("@t", ev.Title.Trim()),
                P("@d", string.IsNullOrWhiteSpace(ev.Description) ? null : ev.Description.Trim()),
                P("@s", ev.StartTime), P("@e", ev.EndTime))));
        }

        EventItem row = GetEvent(ev.EventID) ?? throw new BusinessRuleException("Event not found.");
        if (!row.IsEditable) throw new BusinessRuleException("Cancelled or completed events cannot be edited.");

        bool moved = row.StartTime != ev.StartTime || row.EndTime != ev.EndTime || row.VenueID != ev.VenueID;
        if (moved && row.TicketsSold > 0)
            throw new BusinessRuleException(
                "Tickets are already sold. Use Reschedule to change the date, time or venue, so customers are told and can claim a refund.",
                nameof(EventItem.StartTime));

        int allocated = Allocated(ev.EventID);
        if (allocated > venue.Capacity)
            throw new BusinessRuleException(
                $"{venue.VenueName} holds {venue.Capacity:N0} people but this event already has {allocated:N0} seats in its ticket types.",
                nameof(EventItem.VenueID));

        // the status is changed only through ChangeStatus / RescheduleEvent / CancelEvent
        Guard(() => Exec(
            @"UPDATE Events SET VenueID = @v, CategoryID = @cat, Title = @t, Description = @d, StartTime = @s, EndTime = @e
              WHERE EventID = @id",
            P("@v", ev.VenueID), P("@cat", ev.CategoryID), P("@t", ev.Title.Trim()),
            P("@d", string.IsNullOrWhiteSpace(ev.Description) ? null : ev.Description.Trim()),
            P("@s", ev.StartTime), P("@e", ev.EndTime), P("@id", ev.EventID)));
        return ev.EventID;
    }

    public void ChangeStatus(int eventId, string status)
    {
        EventItem row = GetEvent(eventId) ?? throw new BusinessRuleException("Event not found.");
        if (!PortalRules.CanChangeStatus(row.Status, status))
            throw new BusinessRuleException($"A {row.Status.ToLowerInvariant()} event cannot become {status.ToLowerInvariant()}.");
        // for 'Cancelled' this UPDATE fires trg_Events_Cancel: tickets are cancelled and refunds are created
        Guard(() => Exec("UPDATE Events SET Status = @s WHERE EventID = @e", P("@s", status), P("@e", eventId)));
    }

    public void CancelEvent(int eventId) => ChangeStatus(eventId, "Cancelled");

    /// <summary>Uses Mubashra's usp_RescheduleEvent (history row, status Rescheduled, 48 hours for customers to claim a refund).</summary>
    public int RescheduleEvent(int eventId, int companyId, DateTime newStart, DateTime newEnd, int? newVenueId, string reason)
    {
        EventItem row = GetEvent(eventId) ?? throw new BusinessRuleException("Event not found.");
        VenueItem oldVenue = GetVenue(row.VenueID, companyId)
                             ?? throw new BusinessRuleException("This event belongs to another company.");
        if (!row.CanReschedule)
            throw new BusinessRuleException("Only an upcoming or already rescheduled event can be rescheduled.");
        if (newEnd <= newStart)
            throw new BusinessRuleException("The event must end after it starts.", RescheduleFields.End);
        if (newStart <= DateTime.Now)
            throw new BusinessRuleException("The new start must be in the future.", RescheduleFields.Date);
        if (reason.Trim().Length is < 5 or > 200)
            throw new BusinessRuleException("Tell customers why (5 to 200 characters).", RescheduleFields.Reason);

        int venueId = newVenueId ?? row.VenueID;
        VenueItem venue = GetVenue(venueId, companyId)
                          ?? throw new BusinessRuleException("Choose one of your own venues.", RescheduleFields.Venue);
        if (newStart == row.StartTime && newEnd == row.EndTime && venueId == row.VenueID)
            throw new BusinessRuleException("Nothing has changed.", RescheduleFields.Date);

        int allocated = Allocated(eventId);
        if (allocated > venue.Capacity)
            throw new BusinessRuleException(
                $"{venue.VenueName} holds {venue.Capacity:N0} people but this event has {allocated:N0} seats in its ticket types.",
                RescheduleFields.Venue);

        int managerId = ManagerOf(companyId);
        int changeId;
        try
        {
            using var con = UserModuleDb.Open();
            using var cmd = new SqlCommand("usp_RescheduleEvent", con) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@EventID", eventId);
            cmd.Parameters.AddWithValue("@ManagerID", managerId);
            cmd.Parameters.AddWithValue("@NewStart", newStart);
            cmd.Parameters.AddWithValue("@NewEnd", newEnd);
            cmd.Parameters.AddWithValue("@Reason", reason.Trim());
            object? first = null;
            using (var rd = cmd.ExecuteReader())
                if (rd.Read()) first = rd["ChangeID"];
            changeId = Int(first);
        }
        catch (SqlException ex)
        {
            throw Translate(ex, RescheduleFields.Date);
        }

        if (venueId != oldVenue.VenueID)
            Guard(() => Exec("UPDATE Events SET VenueID = @v WHERE EventID = @e", P("@v", venueId), P("@e", eventId)));
        return changeId;
    }

    /// <summary>The logged-in manager of this company, or the first active manager of it.</summary>
    private static int ManagerOf(int companyId)
    {
        User? u = AppSession.CurrentUser;
        if (u != null && u.CompanyID == companyId) return u.UserID;
        return Int(Scalar("SELECT TOP 1 UserID FROM Users WHERE CompanyID = @c AND RoleID = 2 AND IsActive = 1 ORDER BY UserID", P("@c", companyId)));
    }

    public List<EventChange> GetEventChanges(int eventId) => Guard(() =>
    {
        EventItem? ev = GetEvent(eventId);
        int venueId = ev?.VenueID ?? 0;
        string venueName = ev?.VenueName ?? "";
        return Table(
            @"SELECT ChangeID, EventID, OldStart, OldEnd, NewStart, NewEnd, Reason, ChangedAt
              FROM EventChanges WHERE EventID = @e ORDER BY ChangeID DESC", P("@e", eventId))
            .Rows.Cast<DataRow>().Select(r => new EventChange
            {
                ChangeID = Convert.ToInt32(r["ChangeID"]),
                EventID = eventId,
                OldStartTime = Convert.ToDateTime(r["OldStart"]),
                OldEndTime = Convert.ToDateTime(r["OldEnd"]),
                NewStartTime = Convert.ToDateTime(r["NewStart"]),
                NewEndTime = Convert.ToDateTime(r["NewEnd"]),
                OldVenueID = venueId, NewVenueID = venueId,
                OldVenueName = venueName, NewVenueName = venueName,
                Reason = r["Reason"] as string ?? "",
                ChangedAt = Convert.ToDateTime(r["ChangedAt"])
            }).ToList();
    });

    // ------------------------------------------------------------------ ticket types
    public List<TierItem> GetTiers(int eventId) => Guard(() =>
    {
        int categoryId = Int(Scalar("SELECT CategoryID FROM Events WHERE EventID = @e", P("@e", eventId)));
        decimal percent = CommissionForCategory(categoryId);
        return Table(
            @"SELECT tt.TicketTypeID, tt.EventID, tt.TierName, tt.Price, tt.Capacity,
                     (SELECT COUNT(*) FROM Tickets t JOIN Bookings b ON b.BookingID = t.BookingID
                      WHERE b.TicketTypeID = tt.TicketTypeID AND t.Status IN ('Active', 'Used')) AS Sold
              FROM TicketTypes tt WHERE tt.EventID = @e", P("@e", eventId))
            .Rows.Cast<DataRow>().Select(r => new TierItem
            {
                TicketTypeID = Convert.ToInt32(r["TicketTypeID"]),
                EventID = Convert.ToInt32(r["EventID"]),
                TierName = r["TierName"].ToString()!,
                Price = Convert.ToDecimal(r["Price"]),
                Capacity = Convert.ToInt32(r["Capacity"]),
                Sold = Convert.ToInt32(r["Sold"]),
                RefundWindowDays = 3,            // platform policy: 72 hours = full refund
                LateRefundPercent = 50,          // 24 to 72 hours = 50 percent
                CommissionPercent = percent
            })
            .OrderBy(t => PortalRules.TierRank(t.TierName)).ToList();
    });

    public (int VenueCapacity, int Allocated) GetCapacityInfo(int eventId) => Guard(() =>
    {
        int cap = Int(Scalar("SELECT v.Capacity FROM Events e JOIN Venues v ON v.VenueID = e.VenueID WHERE e.EventID = @e", P("@e", eventId)));
        return (cap, Allocated(eventId));
    });

    public int SaveTier(TierItem tier)
    {
        EnsureValid(tier);
        EventItem ev = GetEvent(tier.EventID) ?? throw new BusinessRuleException("Event not found.");
        if (!ev.IsEditable)
            throw new BusinessRuleException("Ticket types can only be changed for upcoming, rescheduled or active events.");

        var existing = GetTiers(tier.EventID);
        if (existing.Any(x => x.TicketTypeID != tier.TicketTypeID && x.TierName == tier.TierName))
            throw new BusinessRuleException($"This event already has a {tier.TierName} ticket type.", nameof(TierItem.TierName));

        var (venueCap, allocated) = GetCapacityInfo(tier.EventID);
        int mine = existing.FirstOrDefault(x => x.TicketTypeID == tier.TicketTypeID)?.Capacity ?? 0;
        int others = allocated - mine;
        if (others + tier.Capacity > venueCap)
            throw new BusinessRuleException(
                $"The venue holds {venueCap:N0} people. You can give at most {Math.Max(0, venueCap - others):N0} seats to this ticket type.",
                nameof(TierItem.Capacity));

        if (tier.IsNew)
        {
            return Guard(() => Int(Scalar(
                @"INSERT INTO TicketTypes (EventID, TierName, Price, Capacity) VALUES (@e, @t, @p, @c);
                  SELECT CAST(SCOPE_IDENTITY() AS INT);",
                P("@e", tier.EventID), P("@t", tier.TierName), P("@p", tier.Price), P("@c", tier.Capacity))),
                nameof(TierItem.TierName));
        }

        TierItem row = existing.FirstOrDefault(x => x.TicketTypeID == tier.TicketTypeID)
                       ?? throw new BusinessRuleException("Ticket type not found.");
        if (tier.Capacity < row.Sold)
            throw new BusinessRuleException($"{row.Sold:N0} tickets are already sold, so seats cannot go below that.", nameof(TierItem.Capacity));

        Guard(() => Exec("UPDATE TicketTypes SET Price = @p, Capacity = @c WHERE TicketTypeID = @id",
            P("@p", tier.Price), P("@c", tier.Capacity), P("@id", tier.TicketTypeID)));
        return tier.TicketTypeID;
    }

    public void DeleteTier(int ticketTypeId)
    {
        int sold = Int(Scalar(
            @"SELECT COUNT(*) FROM Tickets t JOIN Bookings b ON b.BookingID = t.BookingID
              WHERE b.TicketTypeID = @t AND t.Status IN ('Active', 'Used')", P("@t", ticketTypeId)));
        if (sold > 0)
            throw new BusinessRuleException("Tickets of this type are already sold, so it cannot be deleted.");
        Guard(() => Exec("DELETE FROM TicketTypes WHERE TicketTypeID = @t", P("@t", ticketTypeId)));
    }
}
