#nullable enable
using System.Data;
using System.Linq;
using Microsoft.Data.SqlClient;

namespace SmartETicketing;

/// <summary>
/// Module 9: dashboard queries. They only READ the views of the database
/// (vw_PlatformTotals, vw_CompanySales, vw_EventSales, vw_BookingHistory).
/// Commission / NetPayout / PlatformCommission columns come from 13_Changes.sql.
/// </summary>
public static class DashboardRepository
{
    // ---- Admin dashboard
    public static DataRow? PlatformTotals()
    {
        DataTable t = UserModuleDb.Table("SELECT * FROM vw_PlatformTotals");
        return t.Rows.Count > 0 ? t.Rows[0] : null;
    }

    public static DataTable CompanySales() => UserModuleDb.Table(
        @"SELECT CompanyName, CompanyStatus, TotalEvents, TicketsSold, Revenue, TicketsCancelled, Commission, NetPayout
          FROM vw_CompanySales ORDER BY Revenue DESC, CompanyName");

    /// <summary>One line like: Commission rates:  Cinema 20%  |  Concert 15%  |  Sports 12% ...</summary>
    public static string CommissionRatesText()
    {
        DataTable t = UserModuleDb.Table(
            @"SELECT c.CategoryName AS Name, cr.RatePercent
              FROM CommissionRates cr JOIN Categories c ON c.CategoryID = cr.CategoryID
              ORDER BY c.CategoryName");
        if (t.Rows.Count == 0) return "";
        return "Commission rates:   " + string.Join("   |   ",
            t.Rows.Cast<DataRow>().Select(r => $"{r["Name"]} {Convert.ToDecimal(r["RatePercent"]):0.##}%"));
    }

    // ---- Company (Event Planner) dashboard
    public static DataRow? CompanyTotals(int companyId)
    {
        DataTable t = UserModuleDb.Table(
            @"SELECT CompanyName, CompanyStatus, TotalEvents, TicketsSold, Revenue, TicketsCancelled, Commission, NetPayout
              FROM vw_CompanySales WHERE CompanyID = @c",
            new SqlParameter("@c", companyId));
        return t.Rows.Count > 0 ? t.Rows[0] : null;
    }

    public static DataTable EventSales(int companyId) => UserModuleDb.Table(
        @"SELECT EventID, Title, EventStatus, TicketsSold, Revenue, TicketsCancelled, PenaltyIncome, Commission, NetPayout
          FROM vw_EventSales WHERE CompanyID = @c ORDER BY EventID DESC",
        new SqlParameter("@c", companyId));

    // ---- Customer booking history
    public static DataTable BookingHistory(int customerId) => UserModuleDb.Table(
        @"SELECT BookingID, EventTitle, StartTime, CompanyName, TierName, Quantity, UnitPrice, TotalAmount, PaymentStatus, BookingDate
          FROM vw_BookingHistory WHERE CustomerID = @c ORDER BY BookingDate DESC",
        new SqlParameter("@c", customerId));
}
