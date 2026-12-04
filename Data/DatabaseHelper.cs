using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace SmartETicketing.Data
{
    /// <summary>
    /// The ONLY class that knows the connection string.
    /// Every form/class calls these small methods instead of repeating
    /// SqlConnection / SqlCommand / SqlDataReader code everywhere.
    /// ALWAYS pass user input as parameters (Param) - never build SQL with + (SQL injection!).
    /// </summary>
    public static class DatabaseHelper
    {
        // SQL Server Express:  @"Server=.\SQLEXPRESS;..."
        // LocalDB            :  @"Server=(localdb)\MSSQLLocalDB;..."
        // TrustServerCertificate=True is needed because Microsoft.Data.SqlClient encrypts by default.
        private static readonly string _connectionString =
            @"Server=localhost;Database=SmartTicketingDB;Trusted_Connection=True;TrustServerCertificate=True;";

        public static SqlConnection GetConnection()
        {
            return new SqlConnection(_connectionString);
        }

        /// <summary>Creates a parameter; a C# null becomes SQL NULL.</summary>
        public static SqlParameter Param(string name, object value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }

        /// <summary>Call once at startup to check that the database is reachable.</summary>
        public static bool TestConnection(out string message)
        {
            try
            {
                using (SqlConnection con = GetConnection())
                {
                    con.Open();
                    message = "Connected to " + con.Database + " on " + con.DataSource;
                    return true;
                }
            }
            catch (SqlException ex)
            {
                message = "Database connection failed: " + ex.Message;
                return false;
            }
        }

        // ======================= SIMPLE (auto open/close) =======================

        /// <summary>INSERT / UPDATE / DELETE. Returns the number of rows affected.</summary>
        public static int ExecuteNonQuery(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection con = GetConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddRange(parameters);
                con.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Returns the first column of the first row (COUNT, SUM, SCOPE_IDENTITY...). May be null/DBNull.</summary>
        public static object ExecuteScalar(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection con = GetConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddRange(parameters);
                con.Open();
                return cmd.ExecuteScalar();
            }
        }

        /// <summary>SELECT into a DataTable - perfect for a DataGridView.DataSource.</summary>
        public static DataTable GetDataTable(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection con = GetConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddRange(parameters);
                con.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    DataTable table = new DataTable();
                    table.Load(reader);
                    return table;
                }
            }
        }

        /// <summary>
        /// SELECT where you read row by row into objects:
        ///   using (var r = DatabaseHelper.ExecuteReader("SELECT ...", ...)) { while (r.Read()) { ... } }
        /// The connection closes automatically when you dispose the reader.
        /// </summary>
        public static SqlDataReader ExecuteReader(string sql, params SqlParameter[] parameters)
        {
            SqlConnection con = GetConnection();
            SqlCommand cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddRange(parameters);
            con.Open();
            return cmd.ExecuteReader(CommandBehavior.CloseConnection);
        }

        // ======================= TRANSACTION VERSIONS =======================
        // Used for booking / cancelling: several SQL commands that must ALL succeed or ALL fail.
        //
        //   using (SqlConnection con = DatabaseHelper.GetConnection())
        //   {
        //       con.Open();
        //       using (SqlTransaction tx = con.BeginTransaction())
        //       {
        //           try   { DatabaseHelper.ExecuteNonQueryTx(con, tx, "...");  tx.Commit(); }
        //           catch { tx.Rollback(); throw; }
        //       }
        //   }

        public static int ExecuteNonQueryTx(SqlConnection con, SqlTransaction tx,
                                            string sql, params SqlParameter[] parameters)
        {
            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddRange(parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        public static object ExecuteScalarTx(SqlConnection con, SqlTransaction tx,
                                             string sql, params SqlParameter[] parameters)
        {
            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddRange(parameters);
                return cmd.ExecuteScalar();
            }
        }
    }
}
