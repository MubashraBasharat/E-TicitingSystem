#nullable enable
using System.Data;
using Microsoft.Data.SqlClient;

namespace SmartETicketing;

/// <summary>All Users / Companies SQL of Module 1 (login, register, profile, admin user management).</summary>
public static class UserRepository
{
    private const string UserSelect =
        @"SELECT u.UserID, u.RoleID, u.CompanyID, c.CompanyName, u.FullName, u.Email, u.Phone, u.IsActive
          FROM Users u LEFT JOIN Companies c ON c.CompanyID = u.CompanyID ";

    // ------------------------------------------------------------ login
    public static User? Login(string email, string password, out string error)
    {
        error = "";
        const string sql =
            @"SELECT u.UserID, u.RoleID, u.CompanyID, c.CompanyName, u.FullName, u.Email, u.Phone, u.IsActive,
                     u.PasswordSalt, u.PasswordHash
              FROM Users u LEFT JOIN Companies c ON c.CompanyID = u.CompanyID
              WHERE u.Email = @e";

        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.AddWithValue("@e", email.Trim());
        using var rd = cmd.ExecuteReader();

        if (!rd.Read()) { error = "Email or password is wrong."; return null; }

        string salt = rd["PasswordSalt"].ToString()!.Trim();
        string hash = rd["PasswordHash"].ToString()!.Trim();
        if (!PasswordHasher.Verify(salt, password, hash)) { error = "Email or password is wrong."; return null; }

        User user = Map(rd);
        if (!user.IsActive) { error = "This account is deactivated. Please contact the Admin."; return null; }
        return user;
    }

    private static User Map(SqlDataReader rd)
    {
        User u = User.Create(Convert.ToInt32(rd["RoleID"]));
        u.UserID = Convert.ToInt32(rd["UserID"]);
        u.RoleID = Convert.ToInt32(rd["RoleID"]);
        u.CompanyID = rd["CompanyID"] == DBNull.Value ? null : Convert.ToInt32(rd["CompanyID"]);
        u.CompanyName = rd["CompanyName"] == DBNull.Value ? "" : rd["CompanyName"].ToString()!;
        u.FullName = rd["FullName"].ToString()!;
        u.Email = rd["Email"].ToString()!;
        u.Phone = rd["Phone"] == DBNull.Value ? "" : rd["Phone"].ToString()!;
        u.IsActive = Convert.ToBoolean(rd["IsActive"]);
        return u;
    }

    public static User? GetUser(int userId)
    {
        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand(UserSelect + "WHERE u.UserID = @id", con);
        cmd.Parameters.AddWithValue("@id", userId);
        using var rd = cmd.ExecuteReader();
        return rd.Read() ? Map(rd) : null;
    }

    // ------------------------------------------------------------ register
    /// <summary>Customer = RoleID 4, no company.</summary>
    public static void RegisterCustomer(string fullName, string email, string password, string phone)
    {
        using var con = UserModuleDb.Open();
        try { CreateUser(con, null, 4, null, fullName, email, password, phone); }
        catch (SqlException ex) { throw Translate(ex); }
    }

    /// <summary>
    /// Event Planner = a new Company (status Pending) + its Company Manager (RoleID 2), in ONE transaction.
    /// </summary>
    public static void RegisterPlanner(string companyName, string registrationNo, string companyEmail, string companyPhone,
                                       string fullName, string email, string password, string phone)
    {
        using var con = UserModuleDb.Open();
        using var tx = con.BeginTransaction();
        try
        {
            int companyId;
            using (var cmd = new SqlCommand(
                @"INSERT INTO Companies (CompanyName, RegistrationNo, Email, Phone)
                  OUTPUT INSERTED.CompanyID
                  VALUES (@n, @r, @e, @p)", con, tx))
            {
                cmd.Parameters.AddWithValue("@n", companyName.Trim());
                cmd.Parameters.AddWithValue("@r", registrationNo.Trim());
                cmd.Parameters.AddWithValue("@e", NullIfEmpty(companyEmail));
                cmd.Parameters.AddWithValue("@p", NullIfEmpty(companyPhone));
                companyId = (int)cmd.ExecuteScalar()!;
            }
            CreateUser(con, tx, 2, companyId, fullName, email, password, phone);
            tx.Commit();
        }
        catch (SqlException ex)
        {
            tx.Rollback();
            throw Translate(ex);
        }
    }

    private static void CreateUser(SqlConnection con, SqlTransaction? tx, int roleId, int? companyId,
                                   string fullName, string email, string password, string phone)
    {
        string salt = PasswordHasher.GenerateSalt();
        string hash = PasswordHasher.Hash(salt, password);

        using var cmd = new SqlCommand(
            @"INSERT INTO Users (RoleID, CompanyID, FullName, Email, PasswordSalt, PasswordHash, Phone)
              VALUES (@r, @c, @n, @e, @s, @h, @p)", con, tx);
        cmd.Parameters.AddWithValue("@r", roleId);
        cmd.Parameters.AddWithValue("@c", (object?)companyId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@n", fullName.Trim());
        cmd.Parameters.AddWithValue("@e", email.Trim());
        cmd.Parameters.AddWithValue("@s", salt);
        cmd.Parameters.AddWithValue("@h", hash);
        cmd.Parameters.AddWithValue("@p", NullIfEmpty(phone));
        cmd.ExecuteNonQuery();
    }

    private static object NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? DBNull.Value : s.Trim();

    /// <summary>Turns database constraint errors into friendly messages.</summary>
    private static Exception Translate(SqlException ex)
    {
        if (ex.Number is 2627 or 2601)
        {
            if (ex.Message.Contains("UQ_Users_Email")) return new InvalidOperationException("This email is already registered.");
            if (ex.Message.Contains("UQ_Companies_RegNo")) return new InvalidOperationException("This registration number is already used.");
        }
        if (ex.Number == 547 && ex.Message.Contains("CK_Users_Email"))
            return new InvalidOperationException("The email address is not valid.");
        return ex;
    }

    // ------------------------------------------------------------ profile
    public static void UpdateProfile(int userId, string fullName, string phone)
    {
        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand("UPDATE Users SET FullName = @n, Phone = @p WHERE UserID = @id", con);
        cmd.Parameters.AddWithValue("@n", fullName.Trim());
        cmd.Parameters.AddWithValue("@p", NullIfEmpty(phone));
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Returns an error text, or null when the password was changed.</summary>
    public static string? ChangePassword(int userId, string currentPassword, string newPassword)
    {
        using var con = UserModuleDb.Open();
        string salt, hash;
        using (var cmd = new SqlCommand("SELECT PasswordSalt, PasswordHash FROM Users WHERE UserID = @id", con))
        {
            cmd.Parameters.AddWithValue("@id", userId);
            using var rd = cmd.ExecuteReader();
            if (!rd.Read()) return "User not found.";
            salt = rd["PasswordSalt"].ToString()!.Trim();
            hash = rd["PasswordHash"].ToString()!.Trim();
        }
        if (!PasswordHasher.Verify(salt, currentPassword, hash)) return "Current password is wrong.";

        string newSalt = PasswordHasher.GenerateSalt();
        string newHash = PasswordHasher.Hash(newSalt, newPassword);
        using var upd = new SqlCommand("UPDATE Users SET PasswordSalt = @s, PasswordHash = @h WHERE UserID = @id", con);
        upd.Parameters.AddWithValue("@s", newSalt);
        upd.Parameters.AddWithValue("@h", newHash);
        upd.Parameters.AddWithValue("@id", userId);
        upd.ExecuteNonQuery();
        return null;
    }

    /// <summary>True when an account with this e-mail exists.</summary>
    public static bool EmailExists(string email)
    {
        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand("SELECT COUNT(*) FROM Users WHERE Email = @e", con);
        cmd.Parameters.AddWithValue("@e", email.Trim());
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    /// <summary>Sets a new password after the e-mail code was verified. Returns an error text, or null when done.</summary>
    public static string? ResetPassword(string email, string newPassword)
    {
        string newSalt = PasswordHasher.GenerateSalt();
        string newHash = PasswordHasher.Hash(newSalt, newPassword);
        using var con = UserModuleDb.Open();
        using var upd = new SqlCommand("UPDATE Users SET PasswordSalt = @s, PasswordHash = @h WHERE Email = @e", con);
        upd.Parameters.AddWithValue("@s", newSalt);
        upd.Parameters.AddWithValue("@h", newHash);
        upd.Parameters.AddWithValue("@e", email.Trim());
        return upd.ExecuteNonQuery() == 1 ? null : "Account not found.";
    }

    // ------------------------------------------------------------ admin: users
    public static DataTable GetAllUsers() => UserModuleDb.Table(
        @"SELECT u.UserID, u.FullName, u.Email, r.RoleName, ISNULL(c.CompanyName, '-') AS CompanyName,
                 CASE WHEN u.IsActive = 1 THEN 'Active' ELSE 'Deactivated' END AS Account, u.CreatedAt
          FROM Users u
          JOIN Roles r ON r.RoleID = u.RoleID
          LEFT JOIN Companies c ON c.CompanyID = u.CompanyID
          ORDER BY u.UserID");

    public static void SetUserActive(int userId, bool active)
    {
        using var con = UserModuleDb.Open();
        using var cmd = new SqlCommand("UPDATE Users SET IsActive = @a WHERE UserID = @id", con);
        cmd.Parameters.AddWithValue("@a", active);
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }
}
