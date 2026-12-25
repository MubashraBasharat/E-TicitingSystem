using System.Data;
using Microsoft.Data.SqlClient;
using SmartETicketing.Models;

namespace SmartETicketing.Data;

/// <summary>Module 5: browse events, read availability, book tickets, booking history.</summary>
public class BookingRepository : BaseRepository
{
    /// <summary>Events of ALL approved companies that can still be booked (FR-08: name, company, category, date).</summary>
    public List<EventSummary> SearchEvents(string? text, int? categoryId, DateTime? fromDate) => Query(con =>
    {
        const string sql = @"
SELECT e.EventID, e.Title, e.Description, e.StartTime, e.EndTime, e.Status,
       c.CompanyName, cat.CategoryName, v.VenueName, v.City,
       ISNULL(MIN(tt.Price), 0) AS MinPrice
FROM Events e
JOIN Venues v       ON v.VenueID    = e.VenueID
JOIN Companies c    ON c.CompanyID  = v.CompanyID
JOIN Categories cat ON cat.CategoryID = e.CategoryID
LEFT JOIN TicketTypes tt ON tt.EventID = e.EventID
WHERE e.Status IN ('Upcoming', 'Rescheduled', 'Active')
  AND c.Status = 'Approved'
  AND e.EndTime > GETDATE()
  AND (@Text IS NULL OR e.Title LIKE '%' + @Text + '%' OR c.CompanyName LIKE '%' + @Text + '%')
  AND (@CategoryID IS NULL OR e.CategoryID = @CategoryID)
  AND (@From IS NULL OR e.StartTime >= @From)
GROUP BY e.EventID, e.Title, e.Description, e.StartTime, e.EndTime, e.Status,
         c.CompanyName, cat.CategoryName, v.VenueName, v.City
ORDER BY e.StartTime;";

        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add(P("@Text", SqlDbType.NVarChar, text));
        cmd.Parameters.Add(P("@CategoryID", SqlDbType.Int, categoryId));
        cmd.Parameters.Add(P("@From", SqlDbType.DateTime, fromDate));

        var list = new List<EventSummary>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new EventSummary
            {
                EventID = (int)r["EventID"],
                Title = (string)r["Title"],
                Description = r["Description"] as string ?? string.Empty,
                StartTime = (DateTime)r["StartTime"],
                EndTime = (DateTime)r["EndTime"],
                Status = (string)r["Status"],
                CompanyName = (string)r["CompanyName"],
                CategoryName = (string)r["CategoryName"],
                VenueName = (string)r["VenueName"],
                City = (string)r["City"],
                MinPrice = (decimal)r["MinPrice"]
            });
        }
        return list;
    });

    public List<KeyValuePair<int, string>> GetCategories() => Query(con =>
    {
        using var cmd = new SqlCommand("SELECT CategoryID, CategoryName FROM Categories ORDER BY CategoryName", con);
        var list = new List<KeyValuePair<int, string>>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new((int)r["CategoryID"], (string)r["CategoryName"]));
        return list;
    });

    /// <summary>Ticket types of one event with seats left (view vw_TicketAvailability).</summary>
    public List<TicketTypeOption> GetTicketTypes(int eventId) => Query(con =>
    {
        const string sql = @"
SELECT TicketTypeID, EventID, TierName, Price, Capacity, Sold, Available
FROM vw_TicketAvailability
WHERE EventID = @EventID
ORDER BY Price DESC;";

        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add(P("@EventID", SqlDbType.Int, eventId));

        var list = new List<TicketTypeOption>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new TicketTypeOption
            {
                TicketTypeID = (int)r["TicketTypeID"],
                EventID = (int)r["EventID"],
                TierName = (string)r["TierName"],
                Price = (decimal)r["Price"],
                Capacity = (int)r["Capacity"],
                Sold = (int)r["Sold"],
                Available = (int)r["Available"]
            });
        }
        return list;
    });

    /// <summary>
    /// Runs usp_BookTickets. The procedure opens and commits its own SERIALIZABLE transaction,
    /// so do NOT start another transaction here. Business errors (50010-50015) come back as DatabaseOperationException.
    /// </summary>
    public BookingResult BookTickets(int customerId, int ticketTypeId, int quantity, decimal unitPrice) => Query(con =>
    {
        using var cmd = new SqlCommand("usp_BookTickets", con) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add(P("@CustomerID", SqlDbType.Int, customerId));
        cmd.Parameters.Add(P("@TicketTypeID", SqlDbType.Int, ticketTypeId));
        cmd.Parameters.Add(P("@Quantity", SqlDbType.Int, quantity));
        cmd.Parameters.Add(new SqlParameter("@UnitPrice", SqlDbType.Decimal) { Precision = 10, Scale = 2, Value = unitPrice });
        var bookingId = new SqlParameter("@BookingID", SqlDbType.Int) { Direction = ParameterDirection.Output };
        cmd.Parameters.Add(bookingId);

        var tickets = new List<IssuedTicket>();
        using (var r = cmd.ExecuteReader())
        {
            while (r.Read())
            {
                tickets.Add(new IssuedTicket
                {
                    TicketID = (int)r["TicketID"],
                    TicketCode = (string)r["TicketCode"],
                    Status = (string)r["Status"]
                });
            }
        }   // the reader must be closed before the OUTPUT parameter can be read

        return new BookingResult
        {
            BookingID = (int)bookingId.Value,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Tickets = tickets
        };
    });

    /// <summary>Booking history of one customer (view vw_BookingHistory).</summary>
    public List<Booking> GetBookingHistory(int customerId) => Query(con =>
    {
        const string sql = @"
SELECT BookingID, CustomerID, EventID, EventTitle, StartTime, CompanyName, TierName,
       Quantity, UnitPrice, PaymentStatus, BookingDate
FROM vw_BookingHistory
WHERE CustomerID = @CustomerID
ORDER BY BookingDate DESC, BookingID DESC;";

        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add(P("@CustomerID", SqlDbType.Int, customerId));

        var list = new List<Booking>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Booking
            {
                BookingID = (int)r["BookingID"],
                CustomerID = (int)r["CustomerID"],
                EventID = (int)r["EventID"],
                EventTitle = (string)r["EventTitle"],
                EventStart = (DateTime)r["StartTime"],
                CompanyName = (string)r["CompanyName"],
                TierName = (string)r["TierName"],
                Quantity = (int)r["Quantity"],
                UnitPrice = (decimal)r["UnitPrice"],
                PaymentStatus = (string)r["PaymentStatus"],
                BookingDate = (DateTime)r["BookingDate"]
            });
        }
        return list;
    });

    /// <summary>Tickets of one booking; the customer ID makes sure nobody reads another customer's tickets.</summary>
    public List<IssuedTicket> GetTicketsOfBooking(int bookingId, int customerId) => Query(con =>
    {
        const string sql = @"
SELECT t.TicketID, t.TicketCode, t.Status
FROM Tickets t
JOIN Bookings b ON b.BookingID = t.BookingID
WHERE t.BookingID = @BookingID AND b.CustomerID = @CustomerID
ORDER BY t.TicketID;";

        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add(P("@BookingID", SqlDbType.Int, bookingId));
        cmd.Parameters.Add(P("@CustomerID", SqlDbType.Int, customerId));

        var list = new List<IssuedTicket>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new IssuedTicket
            {
                TicketID = (int)r["TicketID"],
                TicketCode = (string)r["TicketCode"],
                Status = (string)r["Status"]
            });
        }
        return list;
    });
}
