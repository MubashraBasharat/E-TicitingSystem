#nullable enable
using System.Data;
using Microsoft.Data.SqlClient;

namespace SmartETicketing;

/// <summary>
/// Small helper used ONLY by the User + Dashboard module.
/// It does NOT keep its own connection string: it uses the team's shared
/// SmartETicketing.Data.DatabaseHelper, so everyone's own server name stays in ONE place.
/// </summary>
public static class UserModuleDb
{
    public static SqlConnection Open()
    {
        SqlConnection con = SmartETicketing.Data.DatabaseHelper.GetConnection();
        if (con.State != ConnectionState.Open) con.Open();
        return con;
    }

    public static DataTable Table(string sql, params SqlParameter[] parameters)
    {
        using var con = Open();
        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.AddRange(parameters);
        var table = new DataTable();
        using var adapter = new SqlDataAdapter(cmd);
        adapter.Fill(table);
        return table;
    }
}
