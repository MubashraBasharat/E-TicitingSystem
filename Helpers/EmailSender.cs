#nullable enable
using System.Net;
using System.Net.Mail;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;

namespace SmartETicketing;

/// <summary>
/// Sends e-mail through Gmail SMTP. The password is NEVER written in code or GitHub:
/// it is read from Windows environment variables.
///   SMARTET_SMTP_USER  = your Gmail address
///   SMARTET_SMTP_PASS  = Gmail "App password" (16 letters)
///   SMARTET_SMTP_HOST  = optional, default smtp.gmail.com
///   SMARTET_SMTP_PORT  = optional, default 587
/// Two ways are tried, one after the other: port 587 (STARTTLS) and then port 465 (SSL).
/// Some networks block one of them, so the second one often works when the first one fails.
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

        string first;
        try { SendStartTls(host, port, user, pass, to, subject, body); return; }
        catch (Exception ex) { first = ex.Message; }

        try { SendImplicitTls(host, 465, user, pass, to, subject, body); return; }
        catch (Exception ex2)
        {
            throw new InvalidOperationException($"Port {port}: {first}\nPort 465: {ex2.Message}");
        }
    }

    // ---------------------------------------------------------------- port 587
    private static void SendStartTls(string host, int port, string user, string pass, string to, string subject, string body)
    {
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(user, pass),
            Timeout = 12000
        };
        using var msg = new MailMessage(new MailAddress(user, "Smart E-Ticketing"), new MailAddress(to))
        {
            Subject = subject,
            Body = body
        };
        client.Send(msg);
    }

    // ---------------------------------------------------------------- port 465 (SSL from the first byte)
    private static void SendImplicitTls(string host, int port, string user, string pass, string to, string subject, string body)
    {
        using var tcp = new TcpClient();
        if (!tcp.ConnectAsync(host, port).Wait(10000)) throw new TimeoutException($"Could not connect to {host}:{port}.");
        tcp.ReceiveTimeout = 15000;
        tcp.SendTimeout = 15000;

        using var ssl = new SslStream(tcp.GetStream(), false);
        ssl.AuthenticateAsClient(host);
        using var rd = new StreamReader(ssl, Encoding.ASCII);
        using var wr = new StreamWriter(ssl, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };

        void Expect(string code)
        {
            string? line;
            do { line = rd.ReadLine() ?? throw new IOException("The mail server closed the connection."); }
            while (line.Length > 3 && line[3] == '-');
            if (!line.StartsWith(code)) throw new IOException("Mail server said: " + line);
        }
        void Cmd(string text, string code) { wr.WriteLine(text); Expect(code); }
        static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s));

        Expect("220");
        Cmd("EHLO smartticketing", "250");
        Cmd("AUTH LOGIN", "334");
        Cmd(B64(user), "334");
        Cmd(B64(pass), "235");
        Cmd($"MAIL FROM:<{user}>", "250");
        Cmd($"RCPT TO:<{to}>", "250");
        Cmd("DATA", "354");
        wr.WriteLine($"From: Smart E-Ticketing <{user}>");
        wr.WriteLine($"To: <{to}>");
        wr.WriteLine($"Subject: {subject}");
        wr.WriteLine($"Date: {DateTimeOffset.Now:ddd, dd MMM yyyy HH:mm:ss zzz}".Replace("+05:00", "+0500"));
        wr.WriteLine("MIME-Version: 1.0");
        wr.WriteLine("Content-Type: text/plain; charset=utf-8");
        wr.WriteLine();
        foreach (string line in body.Replace("\r", "").Split('\n'))
            wr.WriteLine(line.StartsWith(".") ? "." + line : line);   // dot-stuffing
        Cmd(".", "250");
        wr.WriteLine("QUIT");
    }
}
