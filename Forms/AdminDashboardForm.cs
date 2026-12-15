#nullable enable
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>
/// Admin dashboard (Module 9): platform totals incl. PLATFORM COMMISSION, company-wise sales,
/// and user management (Module 1: Activate / Deactivate).
/// Company approval is Module 2 and is NOT part of this form.
/// </summary>
public class AdminDashboardForm : Form
{
    private readonly KpiCard _kCommission = new("Platform commission (PKR)", AppTheme.Navy, AppTheme.Amber, AppTheme.OnNavy);
    private readonly KpiCard _kRevenue = new("Total revenue (PKR)", AppTheme.Amber, AppTheme.Navy, AppTheme.Navy);
    private readonly KpiCard _kTickets = new("Tickets sold", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly KpiCard _kEvents = new("Events", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly KpiCard _kUsers = new("Users", Color.White, AppTheme.Navy, AppTheme.Muted);

    private readonly DataGridView _gridSales = AppTheme.MakeGrid();
    private readonly DataGridView _gridUsers = AppTheme.MakeGrid();
    private readonly Label _ratesLabel;
    private readonly TableLayoutPanel[] _sections = new TableLayoutPanel[2];
    private readonly AppButton[] _tabs = new AppButton[2];

    public AdminDashboardForm()
    {
        User user = AppSession.CurrentUser!;
        AppTheme.StyleForm(this, "Admin dashboard");
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(1000, 640);

        TableLayoutPanel header = AppTheme.MakeHeader($"{AppTheme.Greeting()}, {user.FirstName}.", "Admin dashboard  ·  the whole platform", out _, out FlowLayoutPanel bar);
        var btnRefresh = AppTheme.MakeButton("Refresh", Color.White, AppTheme.Navy, AppTheme.Cream, 0, 0, 100, 40);
        var btnProfile = AppTheme.MakeButton("Profile", Color.White, AppTheme.Navy, AppTheme.Cream, 0, 0, 100, 40);
        var btnLogout = AppTheme.MakeButton("Logout", AppTheme.Navy, Color.White, AppTheme.Cream, 0, 0, 100, 40);
        foreach (var b in new[] { btnRefresh, btnProfile, btnLogout }) b.Margin = new Padding(8, 0, 0, 0);
        btnRefresh.BorderColor = AppTheme.Border;
        btnProfile.BorderColor = AppTheme.Border;
        btnRefresh.Click += (s, e) => LoadAll();
        btnProfile.Click += (s, e) => { using var f = new ProfileForm(); f.ShowDialog(this); };
        btnLogout.Click += (s, e) => Close();
        bar.Controls.AddRange(new Control[] { btnRefresh, btnProfile, btnLogout });

        // ---- tab buttons
        var tabBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(0, 6, 0, 0) };
        string[] tabNames = { "Company sales", "Users" };
        for (int i = 0; i < 2; i++)
        {
            int index = i;
            _tabs[i] = AppTheme.MakeButton(tabNames[i], Color.White, AppTheme.Muted, AppTheme.Cream, 0, 0, 150, 38);
            _tabs[i].Margin = new Padding(0, 0, 10, 0);
            _tabs[i].Click += (s, e) => ShowSection(index);
            tabBar.Controls.Add(_tabs[i]);
        }

        // ---- section 0: company-wise sales (with commission and net payout)
        _ratesLabel = AppTheme.MakeLabel("", AppTheme.Hint, AppTheme.Muted, 0, 0);
        _ratesLabel.Dock = DockStyle.Fill;
        _ratesLabel.AutoSize = false;
        _ratesLabel.TextAlign = ContentAlignment.MiddleLeft;
        _sections[0] = MakeSection(_ratesLabel, _gridSales);

        // ---- section 1: users (activate / deactivate)
        var userBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        var btnActivate = AppTheme.SmallButton("Activate", AppTheme.Green, Color.White);
        var btnDeactivate = AppTheme.SmallButton("Deactivate", AppTheme.Red, Color.White);
        btnActivate.Click += (s, e) => ChangeUserActive(true);
        btnDeactivate.Click += (s, e) => ChangeUserActive(false);
        userBar.Controls.AddRange(new Control[] { btnActivate, btnDeactivate });
        _sections[1] = MakeSection(userBar, _gridUsers);

        AppTheme.ColorStatusColumns(_gridSales, "CompanyStatus");
        AppTheme.ColorStatusColumns(_gridUsers, "Account");

        var host = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        foreach (var sec in _sections) host.Controls.Add(sec);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(28, 20, 28, 24), BackColor = AppTheme.Cream };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(AppTheme.MakeKpiRow(_kCommission, _kRevenue, _kTickets, _kEvents, _kUsers), 0, 1);
        root.Controls.Add(tabBar, 0, 2);
        root.Controls.Add(host, 0, 3);
        Controls.Add(root);

        ShowSection(0);
        Shown += (s, e) => LoadAll();
    }

    private static TableLayoutPanel MakeSection(Control topBar, DataGridView grid)
    {
        var s = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Visible = false };
        s.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        s.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        s.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        s.Controls.Add(topBar, 0, 0);
        s.Controls.Add(AppTheme.MakeGridCard(grid), 0, 1);
        return s;
    }

    private void ShowSection(int index)
    {
        for (int i = 0; i < _sections.Length; i++)
        {
            _sections[i].Visible = i == index;
            AppTheme.SetPill(_tabs[i], i == index);
        }
    }

    private void LoadAll()
    {
        try
        {
            DataRow? t = DashboardRepository.PlatformTotals();
            if (t != null)
            {
                _kCommission.SetValue(AppTheme.Money(t["PlatformCommission"]), "earned by the platform");
                _kRevenue.SetValue(AppTheme.Money(t["Revenue"]), "ticket sales");
                _kTickets.SetValue(AppTheme.Money(t["TicketsSold"]), $"{t["TicketsCancelled"]} cancelled");
                _kEvents.SetValue(AppTheme.Money(t["TotalEvents"]), $"{t["TotalCompanies"]} companies");
                _kUsers.SetValue(AppTheme.Money(t["TotalUsers"]), "registered");
            }
            _ratesLabel.Text = DashboardRepository.CommissionRatesText();

            _gridSales.DataSource = DashboardRepository.CompanySales();
            AppTheme.FinishGrid(_gridSales);
            _gridUsers.DataSource = UserRepository.GetAllUsers();
            AppTheme.FinishGrid(_gridUsers);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load the dashboard:\n" + ex.Message +
                            "\n\nHave you run 13_Changes.sql (commission columns) on the database?",
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ChangeUserActive(bool active)
    {
        DataGridViewRow? row = _gridUsers.CurrentRow;
        if (row == null) { MessageBox.Show("Select a user first."); return; }
        int id = Convert.ToInt32(row.Cells["UserID"].Value);
        string name = row.Cells["FullName"].Value?.ToString() ?? "";
        if (!active && id == AppSession.CurrentUser!.UserID) { MessageBox.Show("You cannot deactivate your own account."); return; }
        if (MessageBox.Show($"{(active ? "Activate" : "Deactivate")} '{name}'?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { UserRepository.SetUserActive(id, active); LoadAll(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Error"); }
    }
}
