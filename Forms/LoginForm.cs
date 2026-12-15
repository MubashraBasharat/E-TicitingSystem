#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Login with two options: Customer and Event Planner (+ a small "Admin / staff" link).</summary>
public class LoginForm : Form
{
    private enum Mode { Customer, Planner, Staff }
    private Mode _mode = Mode.Customer;

    private readonly AppButton _btnCustomer;
    private readonly AppButton _btnPlanner;
    private readonly AppButton _btnLogin;
    private readonly FieldBox _email;
    private readonly FieldBox _password;
    private readonly Label _lblSub;
    private readonly Label _lblError;
    private readonly CheckBox _chkShow;
    private readonly LinkLabel _lnkRegister;
    private readonly LinkLabel _lnkStaff;

    public LoginForm()
    {
        AppTheme.StyleForm(this, "Smart E-Ticketing - Login");
        ClientSize = new Size(920, 600);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

        // ---------------- left brand panel (navy)
        var left = new Panel { Left = 0, Top = 0, Width = 340, Height = 600, BackColor = AppTheme.Navy };
        left.Controls.Add(AppTheme.MakeLabel("SMART E-TICKETING", AppTheme.Small, AppTheme.Amber, 36, 48));
        left.Controls.Add(AppTheme.MakeLabel("Events,\ntickets,\nentry.", AppTheme.Display, Color.White, 32, 90));
        var tip = new AppPanel { Left = 30, Top = 440, Width = 280, Height = 110, FillColor = AppTheme.Amber, Radius = 18 };
        tip.Controls.Add(AppTheme.MakeLabel("ONE PLACE FOR", AppTheme.Small, AppTheme.Navy, 20, 18));
        tip.Controls.Add(AppTheme.MakeLabel("Book. Cancel. Scan.", AppTheme.H2, AppTheme.Navy, 18, 42));
        tip.Controls.Add(AppTheme.MakeLabel("Customers and event planners", AppTheme.Hint, AppTheme.Navy, 20, 76));
        left.Controls.Add(tip);
        Controls.Add(left);

        // ---------------- right side
        const int x = 410, w = 440;
        Controls.Add(AppTheme.MakeLabel("Welcome back.", AppTheme.Title, AppTheme.Navy, x, 56));
        _lblSub = AppTheme.MakeLabel("Login as a customer to book tickets.", AppTheme.Body, AppTheme.Muted, x + 2, 108);
        Controls.Add(_lblSub);

        _btnCustomer = AppTheme.MakeButton("Customer", AppTheme.Navy, Color.White, AppTheme.Cream, x, 148, 216, 44);
        _btnPlanner = AppTheme.MakeButton("Event Planner", Color.White, AppTheme.Muted, AppTheme.Cream, x + 224, 148, 216, 44);
        _btnCustomer.Click += (s, e) => SetMode(Mode.Customer);
        _btnPlanner.Click += (s, e) => SetMode(Mode.Planner);
        Controls.Add(_btnCustomer);
        Controls.Add(_btnPlanner);

        Controls.Add(AppTheme.MakeLabel("EMAIL", AppTheme.Small, AppTheme.Muted, x + 2, 216));
        _email = new FieldBox(false, "you@example.com") { Left = x, Top = 236, Width = w };
        Controls.Add(_email);

        Controls.Add(AppTheme.MakeLabel("PASSWORD", AppTheme.Small, AppTheme.Muted, x + 2, 292));
        _password = new FieldBox(true, "Your password") { Left = x, Top = 312, Width = w };
        Controls.Add(_password);

        _chkShow = new CheckBox { Text = "Show password", AutoSize = true, Left = x, Top = 362, ForeColor = AppTheme.Muted,
                                  BackColor = Color.Transparent, Cursor = Cursors.Hand };
        _chkShow.CheckedChanged += (s, e) => _password.Input.UseSystemPasswordChar = !_chkShow.Checked;
        Controls.Add(_chkShow);

        _lblError = AppTheme.MakeLabel("", AppTheme.Body, AppTheme.Red, x, 392, w, 40);
        Controls.Add(_lblError);

        _btnLogin = AppTheme.MakeButton("Login", AppTheme.Amber, AppTheme.Navy, AppTheme.Cream, x, 440, w, 50);
        _btnLogin.Click += (s, e) => DoLogin();
        Controls.Add(_btnLogin);
        AcceptButton = _btnLogin;

        _lnkRegister = new LinkLabel { Text = "New here? Create an account", AutoSize = true, Left = x, Top = 510,
                                       LinkColor = AppTheme.Blue, ActiveLinkColor = AppTheme.Navy, BackColor = Color.Transparent };
        _lnkRegister.Click += (s, e) => { using var f = new RegisterForm(); f.ShowDialog(this); };
        Controls.Add(_lnkRegister);

        _lnkStaff = new LinkLabel { Text = "Admin / staff login", AutoSize = true, Left = x, Top = 538,
                                    LinkColor = AppTheme.Muted, ActiveLinkColor = AppTheme.Navy, BackColor = Color.Transparent };
        _lnkStaff.Click += (s, e) => SetMode(Mode.Staff);
        Controls.Add(_lnkStaff);

        SetMode(Mode.Customer);
    }

    private void SetMode(Mode mode)
    {
        _mode = mode;
        AppTheme.SetPill(_btnCustomer, mode == Mode.Customer);
        AppTheme.SetPill(_btnPlanner, mode == Mode.Planner);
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
            if (user == null) { _lblError.Text = error; return; }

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
