using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using SmartETicketing.Models;

namespace SmartETicketing.Data;

/// <summary>
/// SQL Server implementation of the company module's storage. Parameterised SQL only (NFR-02).
/// Every read and write is limited to the company this repository was created for (NFR-03): a manager can never
/// read or change another company's venues, events or ticket types, even by passing a foreign ID.
/// It works with any ADO.NET provider, because the connection comes from a factory (see CompanyPortal).
/// </summary>
public class SqlCompanyPortalRepository : ICompanyPortalRepository
{
    private readonly Func<DbConnection> _connect;
    private readonly int? _companyId;

    /// <param name="connect">Returns a connection (open or closed) to SmartTicketingDB.</param>
    /// <param name="companyId">The signed-in company. null only while a new company is being registered.</param>
    public SqlCompanyPortalRepository(Func<DbConnection> connect, int? companyId)
    {
        _connect = connect;
        _companyId = companyId;
    }

    private int Owner => _companyId ?? throw new BusinessRuleException("No company is selected.");

    // =====================================================================================
    //  small ADO.NET helpers
    // =====================================================================================
    private DbConnection Open()
    {
        var connection = _connect();
        if (connection.State != ConnectionState.Open) connection.Open();
        return connection;
    }

    private static void AddParameter(DbCommand command, string name, object? value,
                                     ParameterDirection direction = ParameterDirection.Input, DbType? type = null)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        parameter.Direction = direction;
        if (type != null) parameter.DbType = type.Value;
        command.Parameters.Add(parameter);
    }

    private List<T> Query<T>(string sql, Func<DbDataReader, T> map, params (string Name, object? Value)[] args)
    {
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in args) AddParameter(command, name, value);
            using var reader = command.ExecuteReader();
            var list = new List<T>();
            while (reader.Read()) list.Add(map(reader));
            return list;
        }
        catch (DbException ex)
        {
            throw Translate(ex);
        }
    }

    private int Execute(string sql, params (string Name, object? Value)[] args)
    {
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in args) AddParameter(command, name, value);
            return command.ExecuteNonQuery();
        }
        catch (DbException ex)
        {
            throw Translate(ex);
        }
    }

    private int ScalarInt(string sql, params (string Name, object? Value)[] args)
    {
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in args) AddParameter(command, name, value);
            var result = command.ExecuteScalar();
            return result == null || result is DBNull ? 0 : Convert.ToInt32(result);
        }
        catch (DbException ex)
        {
            throw Translate(ex);
        }
    }

    // reading a column by name
    private static string Str(DbDataReader r, string column) => r.GetString(r.GetOrdinal(column));
    private static string? NStr(DbDataReader r, string column) { int i = r.GetOrdinal(column); return r.IsDBNull(i) ? null : r.GetString(i); }
    private static int Int(DbDataReader r, string column) => r.GetInt32(r.GetOrdinal(column));
    private static decimal Dec(DbDataReader r, string column) => r.GetDecimal(r.GetOrdinal(column));
    private static DateTime Date(DbDataReader r, string column) => r.GetDateTime(r.GetOrdinal(column));
    private static DateTime? NDate(DbDataReader r, string column) { int i = r.GetOrdinal(column); return r.IsDBNull(i) ? null : r.GetDateTime(i); }

    private static void EnsureValid(IValidatable item)
    {
        var errors = item.Validate();
        if (errors.Count > 0) throw new BusinessRuleException(errors[0].Message, errors[0].Field);
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Turns a SQL Server error into a message the user can understand. Error numbers: 2627/2601 duplicate, 547 in use, 50000+ our own THROW.</summary>
    private static Exception Translate(DbException ex)
    {
        int number = ex.GetType().GetProperty("Number")?.GetValue(ex) is int n ? n : 0;
        string message = ex.Message;

        if (number is 2627 or 2601)
        {
            if (message.Contains("UQ_Companies_RegNo")) return new BusinessRuleException("A company with this registration number already exists.", nameof(CompanyRecord.RegistrationNo));
            if (message.Contains("UQ_Venues_Company_Name")) return new BusinessRuleException("You already have a venue with this name.", nameof(VenueItem.VenueName));
            if (message.Contains("UQ_TicketTypes_Event_Tier")) return new BusinessRuleException("This event already has that ticket type.", nameof(TierItem.TierName));
            if (message.Contains("UQ_Users_Email")) return new BusinessRuleException("This e-mail is already registered.", ManagerFields.Email);
        }
        if (number == 547)
            return new BusinessRuleException("This record is used by other data (for example events or bookings), so it cannot be changed or deleted.");
        if (number >= 50000)
            return new BusinessRuleException(message, FieldFor(number));
        return ex;
    }

    private static string? FieldFor(int number) => number switch
    {
        50060 => nameof(CompanyRecord.RegistrationNo),
        50061 => ManagerFields.Email,
        50053 => RescheduleFields.End,
        50054 or 50058 => RescheduleFields.Date,
        50055 => RescheduleFields.Reason,
        50056 or 50057 => RescheduleFields.Venue,
        _ => null
    };

    // =====================================================================================
    //  company
    // =====================================================================================
    private static CompanyRecord MapCompany(DbDataReader r) => new()
    {
        CompanyID = Int(r, "CompanyID"),
        CompanyName = Str(r, "CompanyName"),
        RegistrationNo = Str(r, "RegistrationNo"),
        CompanyType = Str(r, "CompanyType"),
        City = NStr(r, "City") ?? "",
        Address = NStr(r, "Address"),
        Phone = NStr(r, "Phone"),
        Email = NStr(r, "Email"),
        Website = NStr(r, "Website"),
        Description = NStr(r, "Description"),
        TaxNumber = NStr(r, "TaxNumber"),
        ContactPerson = NStr(r, "ContactPerson") ?? "",
        ContactPhone = NStr(r, "ContactPhone") ?? "",
        Status = Str(r, "Status"),
        CreatedAt = Date(r, "CreatedAt"),
        ReviewedAt = NDate(r, "ReviewedAt"),
        ReviewNote = NStr(r, "ReviewNote")
    };

    public CompanyRecord? GetCompany(int companyId)
    {
        if (_companyId != null && companyId != _companyId) return null;      // never another company's profile
        return Query(@"SELECT CompanyID, CompanyName, RegistrationNo, CompanyType, City, Address, Phone, Email, Website,
                              Description, TaxNumber, ContactPerson, ContactPhone, Status, CreatedAt, ReviewedAt, ReviewNote
                       FROM Companies WHERE CompanyID = @CompanyID",
                     MapCompany, ("@CompanyID", companyId)).FirstOrDefault();
    }

    public int RegisterCompany(CompanyRecord company, ManagerAccount manager)
    {
        EnsureValid(company);
        EnsureValid(manager);

        // salted SHA-256, exactly as 03_Users.sql describes: Hash = SHA-256(Salt + Password), 64 hex characters
        string salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(salt + manager.Password)));

        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandType = CommandType.StoredProcedure;
            command.CommandText = "usp_RegisterCompany";
            AddParameter(command, "@CompanyName", company.CompanyName.Trim());
            AddParameter(command, "@RegistrationNo", company.RegistrationNo.Trim());
            AddParameter(command, "@CompanyType", company.CompanyType);
            AddParameter(command, "@City", company.City.Trim());
            AddParameter(command, "@Address", Blank(company.Address));
            AddParameter(command, "@Phone", Blank(company.Phone));
            AddParameter(command, "@Email", Blank(company.Email));
            AddParameter(command, "@Website", Blank(company.Website));
            AddParameter(command, "@Description", Blank(company.Description));
            AddParameter(command, "@TaxNumber", Blank(company.TaxNumber));
            AddParameter(command, "@ContactPerson", company.ContactPerson.Trim());
            AddParameter(command, "@ContactPhone", company.ContactPhone.Trim());
            AddParameter(command, "@ManagerName", manager.FullName.Trim());
            AddParameter(command, "@ManagerEmail", manager.Email.Trim());
            AddParameter(command, "@ManagerPhone", Blank(manager.Phone));
            AddParameter(command, "@PasswordSalt", salt);
            AddParameter(command, "@PasswordHash", hash);
            AddParameter(command, "@CompanyID", null, ParameterDirection.Output, DbType.Int32);
            command.ExecuteNonQuery();
            return Convert.ToInt32(command.Parameters["@CompanyID"].Value);
        }
        catch (DbException ex)
        {
            throw Translate(ex);
        }
    }

    public void UpdateCompany(CompanyRecord company)
    {
        EnsureValid(company);
        if (company.CompanyID != Owner) throw new BusinessRuleException("You can only edit your own company.");

        // a rejected company that is edited goes back to Pending, so the admin reviews it again
        int rows = Execute(@"UPDATE Companies
                             SET CompanyName = @Name, CompanyType = @Type, City = @City, Address = @Address, Phone = @Phone,
                                 Email = @Email, Website = @Website, Description = @Description, TaxNumber = @Tax,
                                 ContactPerson = @Person, ContactPhone = @PersonPhone,
                                 Status     = CASE WHEN Status = 'Rejected' THEN 'Pending' ELSE Status END,
                                 ReviewNote = CASE WHEN Status = 'Rejected' THEN NULL ELSE ReviewNote END
                             WHERE CompanyID = @Id",
            ("@Name", company.CompanyName.Trim()), ("@Type", company.CompanyType), ("@City", company.City.Trim()),
            ("@Address", Blank(company.Address)), ("@Phone", Blank(company.Phone)), ("@Email", Blank(company.Email)),
            ("@Website", Blank(company.Website)), ("@Description", Blank(company.Description)),
            ("@Tax", Blank(company.TaxNumber)), ("@Person", company.ContactPerson.Trim()),
            ("@PersonPhone", company.ContactPhone.Trim()), ("@Id", company.CompanyID));
        if (rows == 0) throw new BusinessRuleException("Company not found.");
    }

    public CompanyStats GetStats(int companyId)
    {
        if (companyId != Owner) throw new BusinessRuleException("You can only see your own company's numbers.");
        return Query(@"SELECT COUNT(*) AS Events, ISNULL(SUM(TicketsSold), 0) AS Sold, ISNULL(SUM(Revenue), 0) AS Revenue
                       FROM vw_EventSales WHERE CompanyID = @CompanyID",
                     r => new CompanyStats { TotalEvents = Int(r, "Events"), TicketsSold = Int(r, "Sold"), Revenue = Dec(r, "Revenue") },
                     ("@CompanyID", companyId)).First();
    }

    // =====================================================================================
    //  lookups
    // =====================================================================================
    public List<CategoryItem> GetCategories()
        => Query("SELECT CategoryID, CategoryName FROM Categories ORDER BY CategoryName",
                 r => new CategoryItem { CategoryID = Int(r, "CategoryID"), CategoryName = Str(r, "CategoryName") });

    public List<CommissionRate> GetCommissionRates()
        => Query("SELECT TierName, CommissionPercent FROM CommissionRates",
                 r => new CommissionRate { TierName = Str(r, "TierName"), CommissionPercent = Dec(r, "CommissionPercent") });

    // =====================================================================================
    //  venues
    // =====================================================================================
    public List<VenueItem> GetVenues(int companyId)
    {
        if (companyId != Owner) return new List<VenueItem>();
        return Query(@"SELECT v.VenueID, v.CompanyID, v.VenueName, v.VenueType, v.City, v.Capacity,
                              (SELECT COUNT(*) FROM Events e WHERE e.VenueID = v.VenueID) AS EventCount
                       FROM Venues v WHERE v.CompanyID = @CompanyID ORDER BY v.VenueName",
                     r => new VenueItem
                     {
                         VenueID = Int(r, "VenueID"), CompanyID = Int(r, "CompanyID"), VenueName = Str(r, "VenueName"),
                         VenueType = Str(r, "VenueType"), City = Str(r, "City"), Capacity = Int(r, "Capacity"),
                         EventCount = Int(r, "EventCount")
                     },
                     ("@CompanyID", companyId));
    }

    public int SaveVenue(VenueItem venue)
    {
        EnsureValid(venue);
        if (venue.CompanyID != Owner) throw new BusinessRuleException("You can only change your own venues.");

        if (venue.IsNew)
        {
            return ScalarInt(@"INSERT INTO Venues (CompanyID, VenueName, VenueType, City, Capacity)
                               VALUES (@Company, @Name, @Type, @City, @Capacity);
                               SELECT CAST(SCOPE_IDENTITY() AS INT);",
                ("@Company", Owner), ("@Name", venue.VenueName.Trim()), ("@Type", venue.VenueType),
                ("@City", venue.City.Trim()), ("@Capacity", venue.Capacity));
        }

        int allocated = ScalarInt(@"SELECT ISNULL(MAX(x.Total), 0)
                                    FROM (SELECT SUM(tt.Capacity) AS Total
                                          FROM Events e JOIN TicketTypes tt ON tt.EventID = e.EventID
                                          WHERE e.VenueID = @Id AND e.Status IN ('Upcoming', 'Active', 'Rescheduled')
                                          GROUP BY e.EventID) x",
                                  ("@Id", venue.VenueID));
        if (allocated > venue.Capacity)
            throw new BusinessRuleException(
                $"An event at this venue already has {allocated:N0} seats in its ticket types, so capacity cannot be lower than that.",
                nameof(VenueItem.Capacity));

        int rows = Execute(@"UPDATE Venues SET VenueName = @Name, VenueType = @Type, City = @City, Capacity = @Capacity
                             WHERE VenueID = @Id AND CompanyID = @Company",
            ("@Name", venue.VenueName.Trim()), ("@Type", venue.VenueType), ("@City", venue.City.Trim()),
            ("@Capacity", venue.Capacity), ("@Id", venue.VenueID), ("@Company", Owner));
        if (rows == 0) throw new BusinessRuleException("Venue not found.");
        return venue.VenueID;
    }

    public void DeleteVenue(int venueId)
    {
        if (ScalarInt("SELECT COUNT(*) FROM Events WHERE VenueID = @Id", ("@Id", venueId)) > 0)
            throw new BusinessRuleException("This venue has events, so it cannot be deleted. Move or remove those events first.");
        int rows = Execute("DELETE FROM Venues WHERE VenueID = @Id AND CompanyID = @Company", ("@Id", venueId), ("@Company", Owner));
        if (rows == 0) throw new BusinessRuleException("Venue not found.");
    }

    // =====================================================================================
    //  events
    // =====================================================================================
    private static EventItem MapEvent(DbDataReader r) => new()
    {
        EventID = Int(r, "EventID"), VenueID = Int(r, "VenueID"), CategoryID = Int(r, "CategoryID"),
        Title = Str(r, "Title"), Description = NStr(r, "Description"),
        StartTime = Date(r, "StartTime"), EndTime = Date(r, "EndTime"), Status = Str(r, "Status"),
        VenueName = Str(r, "VenueName"), CategoryName = Str(r, "CategoryName"), TicketsSold = Int(r, "TicketsSold")
    };

    public List<EventItem> GetEvents(int companyId)
    {
        if (companyId != Owner) return new List<EventItem>();
        return Query(@"SELECT e.EventID, e.VenueID, e.CategoryID, e.Title, e.Description, e.StartTime, e.EndTime, e.Status,
                              v.VenueName, c.CategoryName,
                              (SELECT COUNT(*) FROM Tickets t
                               JOIN Bookings b     ON b.BookingID     = t.BookingID
                               JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
                               WHERE tt.EventID = e.EventID AND t.Status IN ('Active', 'Used')) AS TicketsSold
                       FROM Events e
                       JOIN Venues v     ON v.VenueID    = e.VenueID
                       JOIN Categories c ON c.CategoryID = e.CategoryID
                       WHERE v.CompanyID = @CompanyID
                       ORDER BY e.StartTime DESC",
                     MapEvent, ("@CompanyID", companyId));
    }

    private EventItem? GetOwnedEvent(int eventId) => GetEvents(Owner).FirstOrDefault(e => e.EventID == eventId);

    public EventItem? FindClash(EventItem ev)
        => Query(@"SELECT TOP 1 x.EventID, x.VenueID, x.CategoryID, x.Title, x.Description, x.StartTime, x.EndTime, x.Status,
                          v.VenueName, '' AS CategoryName, 0 AS TicketsSold
                   FROM Events x JOIN Venues v ON v.VenueID = x.VenueID
                   WHERE x.VenueID = @Venue AND x.EventID <> @Id AND v.CompanyID = @Company
                     AND x.Status NOT IN ('Cancelled', 'Completed')
                     AND x.StartTime < @End AND @Start < x.EndTime",
                 MapEvent, ("@Venue", ev.VenueID), ("@Id", ev.EventID), ("@Company", Owner),
                 ("@Start", ev.StartTime), ("@End", ev.EndTime)).FirstOrDefault();

    public int SaveEvent(EventItem ev, int companyId)
    {
        EnsureValid(ev);
        if (companyId != Owner) throw new BusinessRuleException("You can only change your own events.");
        var venue = GetVenues(companyId).FirstOrDefault(v => v.VenueID == ev.VenueID)
                    ?? throw new BusinessRuleException("Choose one of your own venues.", nameof(EventItem.VenueID));

        if (ev.IsNew)
        {
            // the trigger trg_Events_CheckCompany refuses a company that is not Approved (error 50002)
            return ScalarInt(@"INSERT INTO Events (VenueID, CategoryID, Title, Description, StartTime, EndTime, Status)
                               VALUES (@Venue, @Category, @Title, @Description, @Start, @End, 'Upcoming');
                               SELECT CAST(SCOPE_IDENTITY() AS INT);",
                ("@Venue", ev.VenueID), ("@Category", ev.CategoryID), ("@Title", ev.Title.Trim()),
                ("@Description", Blank(ev.Description)), ("@Start", ev.StartTime), ("@End", ev.EndTime));
        }

        var current = GetOwnedEvent(ev.EventID) ?? throw new BusinessRuleException("Event not found.");
        if (!current.IsEditable) throw new BusinessRuleException("Cancelled or completed events cannot be edited.");

        bool moved = current.StartTime != ev.StartTime || current.EndTime != ev.EndTime || current.VenueID != ev.VenueID;
        if (moved && current.TicketsSold > 0)
            throw new BusinessRuleException(
                "Tickets are already sold. Use Reschedule to change the date, time or venue, so customers are told and can claim a refund.",
                nameof(EventItem.StartTime));

        int allocated = ScalarInt("SELECT ISNULL(SUM(Capacity), 0) FROM TicketTypes WHERE EventID = @Id", ("@Id", ev.EventID));
        if (allocated > venue.Capacity)
            throw new BusinessRuleException(
                $"{venue.VenueName} holds {venue.Capacity:N0} people but this event already has {allocated:N0} seats in its ticket types.",
                nameof(EventItem.VenueID));

        Execute(@"UPDATE Events SET VenueID = @Venue, CategoryID = @Category, Title = @Title, Description = @Description,
                                    StartTime = @Start, EndTime = @End
                  WHERE EventID = @Id",
            ("@Venue", ev.VenueID), ("@Category", ev.CategoryID), ("@Title", ev.Title.Trim()),
            ("@Description", Blank(ev.Description)), ("@Start", ev.StartTime), ("@End", ev.EndTime), ("@Id", ev.EventID));
        return ev.EventID;
    }

    public void ChangeStatus(int eventId, string status)
    {
        var current = GetOwnedEvent(eventId) ?? throw new BusinessRuleException("Event not found.");
        if (!PortalRules.CanChangeStatus(current.Status, status))
            throw new BusinessRuleException($"A {current.Status.ToLowerInvariant()} event cannot become {status.ToLowerInvariant()}.");
        // for 'Cancelled' the trigger trg_Events_Cancel cancels the tickets and creates the refunds
        Execute("UPDATE Events SET Status = @Status WHERE EventID = @Id", ("@Status", status), ("@Id", eventId));
    }

    public void CancelEvent(int eventId) => ChangeStatus(eventId, "Cancelled");

    public int RescheduleEvent(int eventId, int companyId, DateTime newStart, DateTime newEnd, int? newVenueId, string reason)
    {
        if (companyId != Owner) throw new BusinessRuleException("You can only change your own events.");
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandType = CommandType.StoredProcedure;
            command.CommandText = "usp_RescheduleEvent";
            AddParameter(command, "@EventID", eventId);
            AddParameter(command, "@CompanyID", companyId);
            AddParameter(command, "@NewStartTime", newStart);
            AddParameter(command, "@NewEndTime", newEnd);
            AddParameter(command, "@Reason", reason.Trim());
            AddParameter(command, "@NewVenueID", newVenueId);
            AddParameter(command, "@ChangeID", null, ParameterDirection.Output, DbType.Int32);
            command.ExecuteNonQuery();
            return Convert.ToInt32(command.Parameters["@ChangeID"].Value);
        }
        catch (DbException ex)
        {
            throw Translate(ex);
        }
    }

    public List<EventChange> GetEventChanges(int eventId)
        => Query(@"SELECT c.ChangeID, c.EventID, c.OldStartTime, c.OldEndTime, c.NewStartTime, c.NewEndTime,
                          c.OldVenueID, c.NewVenueID, ov.VenueName AS OldVenueName, nv.VenueName AS NewVenueName,
                          c.Reason, c.ChangedAt
                   FROM EventChanges c
                   JOIN Events e  ON e.EventID  = c.EventID
                   JOIN Venues v  ON v.VenueID  = e.VenueID
                   JOIN Venues ov ON ov.VenueID = c.OldVenueID
                   JOIN Venues nv ON nv.VenueID = c.NewVenueID
                   WHERE c.EventID = @Id AND v.CompanyID = @Company
                   ORDER BY c.ChangedAt DESC",
                 r => new EventChange
                 {
                     ChangeID = Int(r, "ChangeID"), EventID = Int(r, "EventID"),
                     OldStartTime = Date(r, "OldStartTime"), OldEndTime = Date(r, "OldEndTime"),
                     NewStartTime = Date(r, "NewStartTime"), NewEndTime = Date(r, "NewEndTime"),
                     OldVenueID = Int(r, "OldVenueID"), NewVenueID = Int(r, "NewVenueID"),
                     OldVenueName = Str(r, "OldVenueName"), NewVenueName = Str(r, "NewVenueName"),
                     Reason = Str(r, "Reason"), ChangedAt = Date(r, "ChangedAt")
                 },
                 ("@Id", eventId), ("@Company", Owner));

    // =====================================================================================
    //  ticket types
    // =====================================================================================
    public List<TierItem> GetTiers(int eventId)
        => Query(@"SELECT tt.TicketTypeID, tt.EventID, tt.TierName, tt.Price, tt.Capacity,
                          tt.RefundWindowDays, tt.LateRefundPercent,
                          (SELECT COUNT(*) FROM Tickets t JOIN Bookings b ON b.BookingID = t.BookingID
                           WHERE b.TicketTypeID = tt.TicketTypeID AND t.Status IN ('Active', 'Used')) AS Sold,
                          ISNULL(cr.CommissionPercent, 0) AS CommissionPercent
                   FROM TicketTypes tt
                   JOIN Events e ON e.EventID = tt.EventID
                   JOIN Venues v ON v.VenueID = e.VenueID
                   LEFT JOIN CommissionRates cr ON cr.TierName = tt.TierName
                   WHERE tt.EventID = @Event AND v.CompanyID = @Company
                   ORDER BY CASE tt.TierName WHEN 'VIP' THEN 0 WHEN 'Standard' THEN 1 ELSE 2 END",
                 r => new TierItem
                 {
                     TicketTypeID = Int(r, "TicketTypeID"), EventID = Int(r, "EventID"), TierName = Str(r, "TierName"),
                     Price = Dec(r, "Price"), Capacity = Int(r, "Capacity"),
                     RefundWindowDays = Int(r, "RefundWindowDays"), LateRefundPercent = Int(r, "LateRefundPercent"),
                     Sold = Int(r, "Sold"), CommissionPercent = Dec(r, "CommissionPercent")
                 },
                 ("@Event", eventId), ("@Company", Owner));

    public (int VenueCapacity, int Allocated) GetCapacityInfo(int eventId)
    {
        var rows = Query(@"SELECT v.Capacity AS VenueCapacity,
                                  ISNULL((SELECT SUM(tt.Capacity) FROM TicketTypes tt WHERE tt.EventID = e.EventID), 0) AS Allocated
                           FROM Events e JOIN Venues v ON v.VenueID = e.VenueID
                           WHERE e.EventID = @Event AND v.CompanyID = @Company",
                         r => (VenueCapacity: Int(r, "VenueCapacity"), Allocated: Int(r, "Allocated")),
                         ("@Event", eventId), ("@Company", Owner));
        if (rows.Count == 0) throw new BusinessRuleException("Event not found.");
        return rows[0];
    }

    public int SaveTier(TierItem tier)
    {
        EnsureValid(tier);
        var ev = GetOwnedEvent(tier.EventID) ?? throw new BusinessRuleException("Event not found.");
        if (!ev.IsEditable) throw new BusinessRuleException("Ticket types can only be changed for upcoming, rescheduled or active events.");

        var (venueCap, allocated) = GetCapacityInfo(tier.EventID);
        int ownSeats = tier.IsNew ? 0 : ScalarInt("SELECT ISNULL(MAX(Capacity), 0) FROM TicketTypes WHERE TicketTypeID = @Id AND EventID = @Event",
                                                  ("@Id", tier.TicketTypeID), ("@Event", tier.EventID));
        int others = allocated - ownSeats;
        if (others + tier.Capacity > venueCap)
            throw new BusinessRuleException(
                $"The venue holds {venueCap:N0} people. You can give at most {Math.Max(0, venueCap - others):N0} seats to this ticket type.",
                nameof(TierItem.Capacity));

        if (tier.IsNew)
        {
            return ScalarInt(@"INSERT INTO TicketTypes (EventID, TierName, Price, Capacity, RefundWindowDays, LateRefundPercent)
                               VALUES (@Event, @Tier, @Price, @Capacity, @Days, @Late);
                               SELECT CAST(SCOPE_IDENTITY() AS INT);",
                ("@Event", tier.EventID), ("@Tier", tier.TierName), ("@Price", tier.Price), ("@Capacity", tier.Capacity),
                ("@Days", tier.RefundWindowDays), ("@Late", tier.LateRefundPercent));
        }

        int sold = ScalarInt(@"SELECT COUNT(*) FROM Tickets t JOIN Bookings b ON b.BookingID = t.BookingID
                               WHERE b.TicketTypeID = @Id AND t.Status IN ('Active', 'Used')", ("@Id", tier.TicketTypeID));
        if (tier.Capacity < sold)
            throw new BusinessRuleException($"{sold:N0} tickets are already sold, so seats cannot go below that.", nameof(TierItem.Capacity));

        int rows = Execute(@"UPDATE TicketTypes SET Price = @Price, Capacity = @Capacity,
                                    RefundWindowDays = @Days, LateRefundPercent = @Late
                             WHERE TicketTypeID = @Id AND EventID = @Event",
            ("@Price", tier.Price), ("@Capacity", tier.Capacity), ("@Days", tier.RefundWindowDays),
            ("@Late", tier.LateRefundPercent), ("@Id", tier.TicketTypeID), ("@Event", tier.EventID));
        if (rows == 0) throw new BusinessRuleException("Ticket type not found.");
        return tier.TicketTypeID;
    }

    public void DeleteTier(int ticketTypeId)
    {
        int owned = ScalarInt(@"SELECT COUNT(*) FROM TicketTypes tt
                                JOIN Events e ON e.EventID = tt.EventID JOIN Venues v ON v.VenueID = e.VenueID
                                WHERE tt.TicketTypeID = @Id AND v.CompanyID = @Company",
                              ("@Id", ticketTypeId), ("@Company", Owner));
        if (owned == 0) throw new BusinessRuleException("Ticket type not found.");
        if (ScalarInt("SELECT COUNT(*) FROM Bookings WHERE TicketTypeID = @Id", ("@Id", ticketTypeId)) > 0)
            throw new BusinessRuleException("This ticket type already has bookings, so it cannot be deleted.");
        Execute("DELETE FROM TicketTypes WHERE TicketTypeID = @Id", ("@Id", ticketTypeId));
    }
}