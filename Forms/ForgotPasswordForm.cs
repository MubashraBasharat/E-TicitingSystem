#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Forgot password: type e-mail -> verify the e-mailed 6-digit code -> choose a new password.</summary>
public class ForgotPasswordForm : Form
{
    private readonly FieldBox _email;
    private readonly FieldBox _pass;
    private readonly FieldBox _confirm;
    private readonly Label _lblError;
    private readonly AppButton _btn;
    private bool _verified;
    private string _verifiedEmail = "";

    public ForgotPasswordForm(string email = "")
    {
        AppTheme.StyleForm(this, "Smart E-Ticketing - Forgot password");
        ClientSize = new Size(460, 560);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;

        const int x = 40, w = 380;
        Controls.Add(AppTheme.MakeLabel("Reset password.", AppTheme.Title, AppTheme.Navy, x, 30));
        Controls.Add(AppTheme.MakeLabel("Enter your account e-mail. We will send a 6-digit code to it.",
                                        AppTheme.Body, AppTheme.Muted, x + 2, 86, w, 44));

        Controls.Add(AppTheme.MakeLabel("EMAIL", AppTheme.Small, AppTheme.Muted, x + 2, 146));
        _email = new FieldBox(false, "you@example.com") { Left = x, Top = 166, Width = w };
        _email.Input.Text = email;
        Controls.Add(_email);

        Controls.Add(AppTheme.MakeLabel("NEW PASSWORD", AppTheme.Small, AppTheme.Muted, x + 2, 224));
        _pass = new FieldBox(true, "At least 8 characters, letters + numbers") { Left = x, Top = 244, Width = w };
        Controls.Add(_pass);

        Controls.Add(AppTheme.MakeLabel("CONFIRM NEW PASSWORD", AppTheme.Small, AppTheme.Muted, x + 2, 302));
        _confirm = new FieldBox(true, "Type the new password again") { Left = x, Top = 322, Width = w };
        Controls.Add(_confirm);

        _lblError = AppTheme.MakeLabel("", AppTheme.Body, AppTheme.Red, x, 382, w, 56);
        Controls.Add(_lblError);

        _btn = AppTheme.MakeButton("Send code and reset", AppTheme.Amber, AppTheme.Navy, AppTheme.Cream, x, 450, w, 48);
        _btn.Click += (s, e) => DoReset();
        Controls.Add(_btn);
        AcceptButton = _btn;

        var lnkCancel = new LinkLabel { Text = "Back to login", AutoSize = true, Left = x, Top = 510,
                                        LinkColor = AppTheme.Muted, ActiveLinkColor = AppTheme.Navy, BackColor = Color.Transparent };
        lnkCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(lnkCancel);
    }

    private void DoReset()
    {
        _lblError.Text = "";
        string email = _email.Input.Text.Trim();
        if (!Validators.IsEmail(email)) { _lblError.Text = "Please enter a valid e-mail."; return; }
        string? problem = Validators.PasswordProblem(_pass.Input.Text);
        if (problem != null) { _lblError.Text = problem; return; }
        if (_pass.Input.Text != _confirm.Input.Text) { _lblError.Text = "The two passwords are not the same."; return; }

        try
        {
            // the code is sent only to an e-mail that really has an account (the screen never says which one exists)
            if (!UserRepository.EmailExists(email))
            {
                _lblError.Text = "No account was found with this e-mail.";
                return;
            }

            if (!(_verified && _verifiedEmail.Equals(email, StringComparison.OrdinalIgnoreCase)))
            {
                if (!OtpVerifyForm.Verify(this, email, "Reset password"))
                {
                    _lblError.Text = "The code was not verified. Password was not changed.";
                    return;
                }
                _verified = true;
                _verifiedEmail = email;
            }

            string? err = UserRepository.ResetPassword(email, _pass.Input.Text);
            if (err != null) { _lblError.Text = err; return; }

            MessageBox.Show("Your password was changed. You can login with the new password now.",
                            "Password changed", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _lblError.Text = "Could not reach the database: " + ex.Message;
        }
    }
}
