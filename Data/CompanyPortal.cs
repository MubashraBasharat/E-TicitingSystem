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
            : new SqlCompanyPortalRepository(companyId);
}