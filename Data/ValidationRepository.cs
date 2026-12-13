using System;
using System.Data;
using Microsoft.Data.SqlClient;
using SmartETicketing.Models;

namespace SmartETicketing.Data
{
    // Database work for the ticket checker (Module 7)
    public class ValidationRepository
    {
        // events of the checker's own company that can still be checked
        public DataTable GetCheckerEvents(int checkerId)
        {
            string sql =
                "SELECT e.EventID, e.Title, e.StartTime " +
                "FROM Events e JOIN Venues v ON v.VenueID = e.VenueID " +
                "WHERE v.CompanyID = (SELECT CompanyID FROM Users WHERE UserID = @checker) " +
                "AND e.Status IN ('Upcoming', 'Active', 'Rescheduled') " +
                "ORDER BY e.StartTime";
            return DatabaseHelper.GetDataTable(sql, DatabaseHelper.Param("@checker", checkerId));
        }

        // runs the stored procedure for one ticket code
        public ValidationResult Validate(string ticketCode, int eventId, int checkerId)
        {
            try
            {
                DataTable t = DatabaseHelper.GetDataTable(
                    "EXEC usp_ValidateTicket @TicketCode = @code, @EventID = @event, @CheckerID = @checker",
                    DatabaseHelper.Param("@code", ticketCode.Trim()),
                    DatabaseHelper.Param("@event", eventId),
                    DatabaseHelper.Param("@checker", checkerId));

                DataRow r = t.Rows[0];
                return new ValidationResult
                {
                    Result = Convert.ToString(r["Result"]),
                    Reason = Convert.ToString(r["Reason"]),
                    TicketID = r["TicketID"] == DBNull.Value ? (int?)null : Convert.ToInt32(r["TicketID"])
                };
            }
            catch (SqlException ex)
            {
                // 50020 and 50021 are the procedure's own messages
                throw new InvalidOperationException(ex.Message);
            }
        }

        // last scans of an event, newest first
        public DataTable GetRecentScans(int eventId)
        {
            string sql =
                "SELECT TOP 15 ScanTime, TicketCode, Result, Reason " +
                "FROM EntryScans WHERE EventID = @event ORDER BY ScanTime DESC";
            return DatabaseHelper.GetDataTable(sql, DatabaseHelper.Param("@event", eventId));
        }
    }
}
