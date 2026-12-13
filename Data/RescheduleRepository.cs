using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace SmartETicketing.Data
{
    // What the customer would get if he cancels now
    public class CancelPreview
    {
        public bool CanCancel { get; set; }
        public decimal RefundPercent { get; set; }
        public decimal RefundAmount { get; set; }
        public decimal PenaltyAmount { get; set; }
    }

    // Database work for cancellation preview and rescheduled events
    public class RescheduleRepository
    {
        public CancelPreview GetCancelPreview(int ticketId, int customerId)
        {
            try
            {
                DataTable t = DatabaseHelper.GetDataTable(
                    "EXEC usp_CancelPreview @TicketID = @t, @CustomerID = @c",
                    DatabaseHelper.Param("@t", ticketId), DatabaseHelper.Param("@c", customerId));
                DataRow r = t.Rows[0];
                return new CancelPreview
                {
                    CanCancel = Convert.ToBoolean(r["CanCancel"]),
                    RefundPercent = Convert.ToDecimal(r["RefundPercent"]),
                    RefundAmount = Convert.ToDecimal(r["RefundAmount"]),
                    PenaltyAmount = Convert.ToDecimal(r["PenaltyAmount"])
                };
            }
            catch (SqlException ex) { throw new InvalidOperationException(ex.Message); }
        }

        // tickets of a customer whose event was moved
        public DataTable GetNotices(int customerId)
        {
            return DatabaseHelper.GetDataTable(
                "SELECT TicketID, Title, OldStart, NewStart, ResponseDeadline, CanRefund " +
                "FROM vw_RescheduleNotices WHERE CustomerID = @c ORDER BY NewStart",
                DatabaseHelper.Param("@c", customerId));
        }

        public void RefundRescheduled(int ticketId, int customerId)
        {
            try
            {
                DatabaseHelper.GetDataTable(
                    "EXEC usp_RefundRescheduled @TicketID = @t, @CustomerID = @c",
                    DatabaseHelper.Param("@t", ticketId), DatabaseHelper.Param("@c", customerId));
            }
            catch (SqlException ex) { throw new InvalidOperationException(ex.Message); }
        }

        // events of the manager's company that can be moved
        public DataTable GetManagerEvents(int managerId)
        {
            return DatabaseHelper.GetDataTable(
                "SELECT e.EventID, e.Title, e.StartTime, e.EndTime " +
                "FROM Events e JOIN Venues v ON v.VenueID = e.VenueID " +
                "WHERE v.CompanyID = (SELECT CompanyID FROM Users WHERE UserID = @m) " +
                "AND e.Status IN ('Upcoming', 'Rescheduled') ORDER BY e.StartTime",
                DatabaseHelper.Param("@m", managerId));
        }

        public void RescheduleEvent(int eventId, int managerId, DateTime newStart, DateTime newEnd, string reason)
        {
            try
            {
                DatabaseHelper.GetDataTable(
                    "EXEC usp_RescheduleEvent @EventID = @e, @ManagerID = @m, @NewStart = @s, @NewEnd = @n, @Reason = @r",
                    DatabaseHelper.Param("@e", eventId), DatabaseHelper.Param("@m", managerId),
                    DatabaseHelper.Param("@s", newStart), DatabaseHelper.Param("@n", newEnd),
                    DatabaseHelper.Param("@r", string.IsNullOrWhiteSpace(reason) ? (object)DBNull.Value : reason.Trim()));
            }
            catch (SqlException ex) { throw new InvalidOperationException(ex.Message); }
        }
    }
}
