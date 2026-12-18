using System.Data.Common;

namespace SmartETicketing.Data;

/// <summary>
/// The one place that decides where the company module keeps its data.
/// The screens ask for a repository here; they never create one themselves.
/// </summary>
public static class CompanyPortal
{
    /// <summary>true = keep data in memory (demo / no database). false = SQL Server (normal).</summary>
    public static bool UseSampleData { get; set; }

    /// <param name="companyId">The signed-in company, or null while a new company is being registered.</param>
    public static ICompanyPortalRepository Repository(int? companyId)
        => UseSampleData
            ? new CompanyPortalRepository()
            : new SqlCompanyPortalRepository(OpenConnection, companyId);

    // >>> The ONLY line that depends on the team's Data/DatabaseHelper.cs <<<
    // It must return a SqlConnection to SmartTicketingDB (open or closed). If your helper's method has another
    // name, change just this line.
    private static DbConnection OpenConnection() => DatabaseHelper.GetConnection();
}