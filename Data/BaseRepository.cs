using System.Data;
using Microsoft.Data.SqlClient;

namespace SmartETicketing.Data;

/// <summary>
/// Shared plumbing for repositories: opens the connection and turns SqlException into DatabaseOperationException.
/// Each teammate whose server is not "localhost" sets a Windows environment variable SMARTTICKETING_CONN
/// instead of editing code, so nobody commits a personal connection string.
/// </summary>
public abstract class BaseRepository
{
    private static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("SMARTTICKETING_CONN")
        ?? "Server=localhost;Database=SmartTicketingDB;Trusted_Connection=True;TrustServerCertificate=True;";

    protected static SqlParameter P(string name, SqlDbType type, object? value)
        => new(name, type) { Value = value ?? DBNull.Value };

    protected static T Query<T>(Func<SqlConnection, T> work)
    {
        try
        {
            using var con = new SqlConnection(ConnectionString);
            con.Open();
            return work(con);
        }
        catch (SqlException ex)
        {
            throw new DatabaseOperationException(Friendly(ex), ex.Number, ex);
        }
    }

    protected static void Run(Action<SqlConnection> work) => Query(con => { work(con); return true; });

    private static string Friendly(SqlException ex) => ex.Number switch
    {
        1205 => "Another booking was being processed at the same moment. Please try again.",
        -1 or 2 or 53 => "Cannot reach the database. Check that SQL Server is running.",
        _ => ex.Message
    };
}
