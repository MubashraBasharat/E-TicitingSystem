#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Full-screen login: Customer, Event Planner and Admin / Staff.</summary>
public class LoginForm : Form
{
    private enum Mode { Customer, Planner, Staff }
    private Mode _mode = Mode.Customer;

    private readonly AppButton _btnCustomer;
    private readonly AppButton _btnPlanner;
    private readonly AppButton _btnStaff;
    private readonly AppButton _btnLogin;
    private readonly FieldBox _email;
    private readonly FieldBox _password;
    private readonly Label _lblSub;
    private readonly Label _lblError;
    private readonly CheckBox _chkShow;
    private readonly LinkLabel _lnkRegister;
    private readonly LinkLabel _lnkForgot;
    private int _failedTries;
    private string _failedEmail = "";

    private readonly Panel _left;
    private readonly Panel _right;
    private readonly Control _card;
    private readonly AppPanel _tip;

    public LoginForm()
    {
        AppTheme.StyleForm(this, "Smart E-Ticketing - Login");
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(960, 640);
        WindowState = FormWindowState.Maximized;

        // ---------------- left brand panel (navy, 42% of the width). Auto-sized labels: they never get cut, at any DPI.
        _left = new Panel { Dock = DockStyle.Left, Width = 520, BackColor = AppTheme.Navy };
        _left.Controls.Add(AppTheme.MakeLabel("SMART E-TICKETING", AppTheme.BodyBold, AppTheme.Amber, 56, 60));
        var big = new Font("Georgia", 36f, FontStyle.Bold);
        _left.Controls.Add(AppTheme.MakeLabel("Events,\ntickets,\nentry.", big, Color.White, 52, 110));
        _tip = new AppPanel { Left = 56, Width = 420, Height = 160, FillColor = AppTheme.Amber, Radius = 18 };
        _tip.Controls.Add(AppTheme.MakeLabel("ONE PLACE FOR", AppTheme.Small, AppTheme.Navy, 24, 20));
        _tip.Controls.Add(AppTheme.MakeLabel("Book. Cancel. Scan.", AppTheme.H2, AppTheme.Navy, 22, 50));
        _tip.Controls.Add(AppTheme.MakeLabel("Customers and event planners", AppTheme.Body, AppTheme.Navy, 24, 104));
        _left.Controls.Add(_tip);

        // ---------------- right side: a card kept in the middle of the screen.
        // The card is a table whose rows size themselves, so nothing can overlap or be clipped.
        _right = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Cream };
        const int w = 460;
        var table = new TableLayoutPanel
        {
            ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent, GrowStyle = TableLayoutPanelGrowStyle.AddRows
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, w));
        _card = table;
        _right.Controls.Add(_card);

        void AddRow(Control c, int bottom)
        {
            c.Margin = new Padding(0, 0, 0, bottom);
            c.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(c, 0, table.RowCount++);
        }
        table.RowCount = 0;

        var welcome = new Font("Georgia", 26f, FontStyle.Bold);
        AddRow(AppTheme.MakeLabel("Welcome back.", welcome, AppTheme.Navy, 0, 0), 4);
        _lblSub = AppTheme.MakeLabel("Login as a customer to book tickets.", AppTheme.Body, AppTheme.Muted, 0, 0);
        AddRow(_lblSub, 22);

        var pills = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
        _btnCustomer = AppTheme.MakeButton("Customer", AppTheme.Navy, Color.White, AppTheme.Cream, 0, 0, 146, 46);
        _btnPlanner = AppTheme.MakeButton("Event Planner", Color.White, AppTheme.Muted, AppTheme.Cream, 0, 0, 146, 46);
        _btnStaff = AppTheme.MakeButton("Admin / Staff", Color.White, AppTheme.Muted, AppTheme.Cream, 0, 0, 148, 46);
        foreach (var b in new[] { _btnCustomer, _btnPlanner }) b.Margin = new Padding(0, 0, 10, 0);
        _btnStaff.Margin = new Padding(0);
        _btnCustomer.Click += (s, e) => SetMode(Mode.Customer);
        _btnPlanner.Click += (s, e) => SetMode(Mode.Planner);
        _btnStaff.Click += (s, e) => SetMode(Mode.Staff);
        pills.Controls.AddRange(new Control[] { _btnCustomer, _btnPlanner, _btnStaff });
        AddRow(pills, 26);

        AddRow(AppTheme.MakeLabel("EMAIL", AppTheme.Small, AppTheme.Muted, 0, 0), 4);
        _email = new FieldBox(false, "you@example.com") { Width = w };
        AddRow(_email, 16);

        AddRow(AppTheme.MakeLabel("PASSWORD", AppTheme.Small, AppTheme.Muted, 0, 0), 4);
        _password = new FieldBox(true, "Your password") { Width = w };
        AddRow(_password, 10);

        _chkShow = new CheckBox { Text = "Show password", AutoSize = true, ForeColor = AppTheme.Muted,
                                  BackColor = Color.Transparent, Cursor = Cursors.Hand };
        _chkShow.CheckedChanged += (s, e) => _password.Input.UseSystemPasswordChar = !_chkShow.Checked;
        // "Forgot password?" sits in the same row as "Show password", on the right. Visible only after 3 wrong passwords.
        _lnkForgot = new LinkLabel { Text = "Forgot password?", AutoSize = false, Width = 220, Height = 28, Left = w - 220, Top = 0,
                                     TextAlign = ContentAlignment.MiddleRight, Visible = false, Cursor = Cursors.Hand,
                                     Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                                     LinkColor = AppTheme.Red, ActiveLinkColor = AppTheme.Navy, BackColor = Color.Transparent };
        _lnkForgot.Click += (s, e) =>
        {
            using var f = new ForgotPasswordForm(_email.Input.Text.Trim());
            if (f.ShowDialog(this) == DialogResult.OK)
            {
                _failedTries = 0;
                _lnkForgot.Visible = false;
                _password.Input.Clear();
                _lblError!.Text = "";
            }
        };

        var showRow = new Panel { Width = w, Height = 32, BackColor = Color.Transparent };
        _chkShow.Left = 0; _chkShow.Top = 4;
        showRow.Controls.Add(_chkShow);
        showRow.Controls.Add(_lnkForgot);
        AddRow(showRow, 10);

        _lblError = AppTheme.MakeLabel("", AppTheme.Body, AppTheme.Red, 0, 0, w, 44);
        AddRow(_lblError, 10);

        _btnLogin = AppTheme.MakeButton("Login", AppTheme.Amber, AppTheme.Navy, AppTheme.Cream, 0, 0, w, 54);
        _btnLogin.Click += (s, e) => DoLogin();
        AddRow(_btnLogin, 20);
        AcceptButton = _btnLogin;

        _lnkRegister = new LinkLabel { Text = "New here? Create an account", AutoSize = true,
                                       LinkColor = AppTheme.Blue, ActiveLinkColor = AppTheme.Navy, BackColor = Color.Transparent };
        _lnkRegister.Click += (s, e) =>
        {
            if (_mode == Mode.Planner) { using var c = new SmartETicketing.Forms.CompanyRegisterForm(); c.ShowDialog(this); }
            else { using var f = new RegisterForm(); f.ShowDialog(this); }
        };
        AddRow(_lnkRegister, 0);


        Controls.Add(_right);
        Controls.Add(_left);      // added last so the navy panel docks to the left first

        Resize += (s, e) => LayoutScreen();
        Shown += (s, e) => LayoutScreen();
        SetMode(Mode.Customer);
        LayoutScreen();
    }

    /// <summary>Keeps the navy panel at 42% of the width, the card in the centre and the tip card at the bottom.</summary>
    private void LayoutScreen()
    {
        _left.Width = Math.Max(420, (int)(ClientSize.Width * 0.42));
        _tip.Top = Math.Max(340, _left.Height - _tip.Height - 70);
        _tip.Width = Math.Min(420, _left.Width - 112);
        _card.PerformLayout();
        _card.Left = Math.Max(20, (_right.ClientSize.Width - _card.Width) / 2);
        _card.Top = Math.Max(20, (_right.ClientSize.Height - _card.Height) / 2);
    }

    private void SetMode(Mode mode)
    {
        _mode = mode;
        AppTheme.SetPill(_btnCustomer, mode == Mode.Customer);
        AppTheme.SetPill(_btnPlanner, mode == Mode.Planner);
        AppTheme.SetPill(_btnStaff, mode == Mode.Staff);
        _lnkRegister.Text = mode == Mode.Planner ? "New company? Register as an Event Planner" : "New here? Create an account";
        _lnkRegister.Visible = mode != Mode.Staff;
        _lblSub.Text = mode switch
        {
            Mode.Customer => "Login as a customer to book tickets.",
            Mode.Planner => "Login as an event planner to manage your sales.",
            _ => "Staff login: Admin or Ticket Checker."
        };
        _lblError.Text = "";
    }

    private void DoLogin()
    {
        _lblError.Text = "";
        string email = _email.Input.Text.Trim();
        string password = _password.Input.Text;
        if (email.Length == 0 || password.Length == 0)
        {
            _lblError.Text = "Please enter your email and password.";
            return;
        }

        try
        {
            User? user = UserRepository.Login(email, password, out string error);
            if (user == null)
            {
                if (!string.Equals(_failedEmail, email, StringComparison.OrdinalIgnoreCase)) { _failedEmail = email; _failedTries = 0; }
                _failedTries++;
                _lblError.Text = error;
                if (_failedTries >= 3)
                {
                    _lnkForgot.Visible = true;
                    _lblError.Text = error + "  (" + _failedTries + " wrong tries)";
                    LayoutScreen();
                }
                return;
            }
            _failedTries = 0;
            _lnkForgot.Visible = false;

            bool rightOption = _mode switch
            {
                Mode.Customer => user is Customer,
                Mode.Planner => user is CompanyManager,
                _ => user is Admin || user is TicketChecker
            };
            if (!rightOption)
            {
                _lblError.Text = $"This account is a {user.DisplayRole}. Please use the correct login option.";
                return;
            }

            if (OtpService.RequireLoginOtp && !OtpVerifyForm.Verify(this, user.Email, "Login verification"))
            {
                _lblError.Text = "Login was cancelled: the code was not verified.";
                return;
            }

            AppSession.CurrentUser = user;
            Form home = user.CreateHomeForm();
            home.FormClosed += (s, e) =>
            {
                AppSession.Logout();
                _password.Input.Clear();
                Show();
            };
            Hide();
            home.Show();
        }
        catch (Exception ex)
        {
            _lblError.Text = "Could not reach the database: " + ex.Message;
        }
    }
}
