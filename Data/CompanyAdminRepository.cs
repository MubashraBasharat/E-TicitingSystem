#nullable enable
using System.Data;
using Microsoft.Data.SqlClient;

namespace SmartETicketing;

/// <summary>Admin side of Module 2: review queue and decisions (needs 13_Company_Profile_Registration.sql).</summary>
public static class CompanyAdminRepository
{
    public static DataTable GetCompanies() => UserModuleDb.Table(
        @"SELECT CompanyID, CompanyName, CompanyType, City, RegistrationNo, TaxNumber,
                 ManagerName, ManagerEmail, ContactPerson, ContactPhone,
                 Status AS CompanyStatus, CreatedAt, ReviewNote
          FROM vw_CompanyReviewQueue
          ORDER BY CASE Status WHEN 'Pending' THEN 0 ELSE 1 END, CreatedAt DESC");

    public static int PendingCount()
    {
        DataTable t = UserModuleDb.Table("SELECT COUNT(*) FROM Companies WHERE Status = 'Pending'");
        return Convert.ToInt32(t.Rows[0][0]);
    }

    /// <summary>Allowed moves: Pending to Approved/Rejected, Approved to Suspended, Suspended to Approved.</summary>
    public static bool CanMove(string from, string to) => (from, to) switch
    {
        ("Pending", "Approved") or ("Pending", "Rejected") => true,
        ("Approved", "Suspended") => true,
        ("Suspended", "Approved") => true,
        _ => false
    };

    /// <summary>usp_ReviewCompany. A note (min 5 characters) is required for Rejected and Suspended; the company sees it.</summary>
    public static void Review(int companyId, string decision, string? note)
    {
        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand("usp_ReviewCompany", con) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@CompanyID", companyId);
        cmd.Parameters.AddWithValue("@AdminUserID", AppSession.CurrentUser!.UserID);
        cmd.Parameters.AddWithValue("@Decision", decision);
        cmd.Parameters.AddWithValue("@Note", (object?)note ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }
}
