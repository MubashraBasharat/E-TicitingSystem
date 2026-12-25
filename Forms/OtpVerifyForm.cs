#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Small dialog: the user types the 6-digit code that was e-mailed to them.</summary>
public class OtpVerifyForm : Form
{
    private readonly string _email;
    private readonly FieldBox _code;
    private readonly Label _lblError;
    private readonly Label _lblTimer;
    private readonly LinkLabel _lnkResend;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private DateTime _expires;

    /// <summary>Sends a code to the e-mail, shows the dialog and returns true only when the code was entered correctly.</summary>
    public static bool Verify(IWin32Window? owner, string email, string title = "Verify your email")
    {
        using var f = new OtpVerifyForm(email, title);
        if (!f.SendCode()) return false;
        return f.ShowDialog(owner) == DialogResult.OK;
    }

    private OtpVerifyForm(string email, string title)
    {
        _email = email.Trim();
        AppTheme.StyleForm(this, "Smart E-Ticketing - " + title);
        ClientSize = new Size(460, 420);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;

        const int x = 40, w = 380;
        Controls.Add(AppTheme.MakeLabel(title, AppTheme.Title, AppTheme.Navy, x, 30));
        Controls.Add(AppTheme.MakeLabel("We sent a 6-digit code to\n" + Mask(_email) + "\nEnter it below. It works for 5 minutes.",
                                        AppTheme.Body, AppTheme.Muted, x + 2, 90, w, 70));

        Controls.Add(AppTheme.MakeLabel("VERIFICATION CODE", AppTheme.Small, AppTheme.Muted, x + 2, 176));
        _code = new FieldBox(false, "6-digit code") { Left = x, Top = 196, Width = w };
        _code.Input.MaxLength = 6;
        _code.Input.TextAlign = HorizontalAlignment.Center;
        Controls.Add(_code);

        _lblError = AppTheme.MakeLabel("", AppTheme.Body, AppTheme.Red, x, 248, w, 40);
        Controls.Add(_lblError);

        var btnVerify = AppTheme.MakeButton("Verify", AppTheme.Amber, AppTheme.Navy, AppTheme.Cream, x, 296, w, 48);
        btnVerify.Click += (s, e) => DoVerify();
        Controls.Add(btnVerify);
        AcceptButton = btnVerify;

        _lnkResend = new LinkLabel { Text = "Resend code", AutoSize = true, Left = x, Top = 360,
                                     LinkColor = AppTheme.Blue, ActiveLinkColor = AppTheme.Navy, BackColor = Color.Transparent };
        _lnkResend.Click += (s, e) => Resend();
        Controls.Add(_lnkResend);

        var lnkCancel = new LinkLabel { Text = "Cancel", AutoSize = true, Left = x + w - 40, Top = 360,
                                        LinkColor = AppTheme.Muted, ActiveLinkColor = AppTheme.Navy, BackColor = Color.Transparent };
        lnkCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(lnkCancel);

        _lblTimer = AppTheme.MakeLabel("", AppTheme.Hint, AppTheme.Muted, x + 2, 386, w, 22);
        Controls.Add(_lblTimer);

        _timer.Tick += (s, e) => UpdateTimers();
        _timer.Start();
    }

    private static string Mask(string email)
    {
        int at = email.IndexOf('@');
        if (at < 2) return email;
        return email.Substring(0, 2) + new string('*', Math.Max(1, at - 2)) + email.Substring(at);
    }

    /// <summary>Creates a code and e-mails it. Without SMTP settings it runs in DEMO mode and shows the code on screen.</summary>
    private bool SendCode()
    {
        string code;
        try { code = OtpService.Issue(_email); }
        catch (Exception ex)
        {
            MessageBox.Show("The code could not be saved in the database.\n\n" + ex.Message,
                            "Database error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        _expires = DateTime.Now + OtpService.Lifetime;
        string body = $"Your Smart E-Ticketing verification code is: {code}\n\n" +
                      "It is valid for 5 minutes. If you did not ask for this code, ignore this e-mail.";
        if (EmailSender.IsConfigured)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                EmailSender.Send(_email, "Your Smart E-Ticketing verification code", body);
            }
            catch (Exception ex)
            {
                MessageBox.Show("The verification e-mail could not be sent.\n\n" + ex.Message,
                                "E-mail error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            finally { Cursor = Cursors.Default; }
        }
        else
        {
            MessageBox.Show("DEMO MODE (e-mail is not set up on this PC).\n\nYour verification code is: " + code,
                            "Demo OTP", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        return true;
    }

    private void Resend()
    {
        if (!OtpService.CanResend(_email, out int left)) return;
        _lblError.Text = "";
        if (SendCode()) { _code.Input.Clear(); _code.Input.Focus(); UpdateTimers(); }
    }

    private void DoVerify()
    {
        _lblError.Text = "";
        string code = _code.Input.Text.Trim();
        if (code.Length != 6 || !code.All(char.IsDigit)) { _lblError.Text = "Please enter the 6-digit code."; return; }

        OtpResult result;
        try { result = OtpService.Verify(_email, code); }
        catch (Exception ex) { _lblError.Text = "Database error: " + ex.Message; return; }

        switch (result)
        {
            case OtpResult.Ok:
                DialogResult = DialogResult.OK;
                Close();
                break;
            case OtpResult.Wrong:
                _lblError.Text = $"Wrong code. {OtpService.AttemptsLeft(_email)} attempt(s) left.";
                _code.Input.SelectAll();
                break;
            case OtpResult.Expired:
                _lblError.Text = "This code has expired. Click Resend code.";
                break;
            case OtpResult.TooManyAttempts:
                _lblError.Text = "Too many wrong tries. Click Resend code to get a new one.";
                break;
            default:
                _lblError.Text = "No code is active. Click Resend code.";
                break;
        }
    }

    private void UpdateTimers()
    {
        bool can = OtpService.CanResend(_email, out int left);
        _lnkResend.Enabled = can;
        _lnkResend.Text = can ? "Resend code" : $"Resend code (wait {left}s)";
        TimeSpan remain = _expires - DateTime.Now;
        _lblTimer.Text = remain.TotalSeconds > 0 ? $"Code expires in {(int)remain.TotalMinutes}:{remain.Seconds:D2}" : "Code expired.";
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        base.OnFormClosed(e);
    }
}
