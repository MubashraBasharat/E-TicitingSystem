#nullable enable
using System.Net;
using System.Net.Mail;

namespace SmartETicketing;

/// <summary>
/// Sends e-mail through SMTP (Gmail by default). The password is NEVER written in code or GitHub:
/// it is read from Windows environment variables (see OTP_GUIDE.md).
///   SMARTET_SMTP_USER  = your Gmail address
///   SMARTET_SMTP_PASS  = Gmail "App password" (16 letters)
///   SMARTET_SMTP_HOST  = optional, default smtp.gmail.com
///   SMARTET_SMTP_PORT  = optional, default 587
/// </summary>
public static class EmailSender
{
    private static string? Env(string name)
    {
        string? v = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(v)) v = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User);
        return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
    }

    public static bool IsConfigured => Env("SMARTET_SMTP_USER") != null && Env("SMARTET_SMTP_PASS") != null;

    /// <summary>Throws an exception if the mail could not be sent.</summary>
    public static void Send(string to, string subject, string body)
    {
        string user = Env("SMARTET_SMTP_USER") ?? throw new InvalidOperationException("SMTP user is not set.");
        string pass = (Env("SMARTET_SMTP_PASS") ?? "").Replace(" ", "");
        string host = Env("SMARTET_SMTP_HOST") ?? "smtp.gmail.com";
        int port = int.TryParse(Env("SMARTET_SMTP_PORT"), out int p) ? p : 587;

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(user, pass),
            Timeout = 15000
        };
        using var msg = new MailMessage(new MailAddress(user, "Smart E-Ticketing"), new MailAddress(to))
        {
            Subject = subject,
            Body = body
        };
        client.Send(msg);
    }
}
