using System.Data;
using Microsoft.Data.SqlClient;
using SmartETicketing.Models;

namespace SmartETicketing.Data;

/// <summary>Module 8: cancel a ticket, list refunds, let the company manager mark a refund as Processed.</summary>
public class RefundRepository : BaseRepository
{
    private const string RefundSelect = @"
SELECT r.RefundID, r.TicketID, t.TicketCode, e.Title AS EventTitle, u.FullName AS CustomerName,
       r.Amount, r.Status, r.CreatedAt, r.ProcessedAt
FROM Refunds r
JOIN Tickets t      ON t.TicketID      = r.TicketID
JOIN Bookings b     ON b.BookingID     = t.BookingID
JOIN Users u        ON u.UserID        = b.CustomerID
JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
JOIN Events e       ON e.EventID       = tt.EventID
JOIN Venues v       ON v.VenueID       = e.VenueID
";

    /// <summary>Refunds of one customer.</summary>
    public List<Refund> GetForCustomer(int customerId) => Query(con =>
    {
        using var cmd = new SqlCommand(RefundSelect + "WHERE b.CustomerID = @CustomerID ORDER BY r.CreatedAt DESC, r.RefundID DESC;", con);
        cmd.Parameters.Add(P("@CustomerID", SqlDbType.Int, customerId));
        return ReadRefunds(cmd);
    });

    /// <summary>
    /// Refunds of the manager's OWN company only (NFR-03: a company never sees another company's data).
    /// Pending refunds come first.
    /// </summary>
    public List<Refund> GetForManager(int managerId) => Query(con =>
    {
        const string where = @"
WHERE v.CompanyID = (SELECT CompanyID FROM Users WHERE UserID = @ManagerID AND RoleID = 2 AND IsActive = 1)
ORDER BY CASE r.Status WHEN 'Pending' THEN 0 ELSE 1 END, r.CreatedAt DESC, r.RefundID DESC;";
        using var cmd = new SqlCommand(RefundSelect + where, con);
        cmd.Parameters.Add(P("@ManagerID", SqlDbType.Int, managerId));
        return ReadRefunds(cmd);
    });

    /// <summary>
    /// Runs usp_CancelTicket: 24-hour rule, ticket becomes Cancelled, a Pending refund is created.
    /// Errors 50030-50032 come back as DatabaseOperationException.
    /// </summary>
    public Refund CancelTicket(int ticketId, int customerId) => Query(con =>
    {
        using var cmd = new SqlCommand("usp_CancelTicket", con) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add(P("@TicketID", SqlDbType.Int, ticketId));
        cmd.Parameters.Add(P("@CustomerID", SqlDbType.Int, customerId));

        using var r = cmd.ExecuteReader();
        if (!r.Read())
            throw new InvalidOperationException("The ticket was cancelled but no refund was returned.");

        return new Refund
        {
            RefundID = (int)r["RefundID"],
            TicketID = (int)r["TicketID"],
            Amount = (decimal)r["Amount"],
            Status = (string)r["Status"]
        };
    });

    /// <summary>Runs usp_ProcessRefund. Errors 50040-50042 come back as DatabaseOperationException.</summary>
    public void ProcessRefund(int refundId, int managerId) => Run(con =>
    {
        using var cmd = new SqlCommand("usp_ProcessRefund", con) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add(P("@RefundID", SqlDbType.Int, refundId));
        cmd.Parameters.Add(P("@ManagerID", SqlDbType.Int, managerId));
        cmd.ExecuteNonQuery();
    });

    private static List<Refund> ReadRefunds(SqlCommand cmd)
    {
        var list = new List<Refund>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Refund
            {
                RefundID = (int)r["RefundID"],
                TicketID = (int)r["TicketID"],
                TicketCode = (string)r["TicketCode"],
                EventTitle = (string)r["EventTitle"],
                CustomerName = (string)r["CustomerName"],
                Amount = (decimal)r["Amount"],
                Status = (string)r["Status"],
                CreatedAt = (DateTime)r["CreatedAt"],
                ProcessedAt = r["ProcessedAt"] as DateTime?
            });
        }
        return list;
    }
}
