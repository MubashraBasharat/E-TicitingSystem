#nullable enable
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>
/// Admin dashboard (Module 9): platform totals incl. PLATFORM COMMISSION, company-wise sales,
/// and user management (Module 1: Activate / Deactivate).
/// Company approvals (Approve / Reject / Suspend) are the first tab.
/// </summary>
public class AdminDashboardForm : Form
{
    private readonly KpiCard _kCommission = new("Platform commission (PKR)", AppTheme.Navy, AppTheme.Amber, AppTheme.OnNavy);
    private readonly KpiCard _kRevenue = new("Total revenue (PKR)", AppTheme.Amber, AppTheme.Navy, AppTheme.Navy);
    private readonly KpiCard _kTickets = new("Tickets sold", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly KpiCard _kEvents = new("Events", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly KpiCard _kUsers = new("Users", Color.White, AppTheme.Navy, AppTheme.Muted);

    private readonly DataGridView _gridCompanies = AppTheme.MakeGrid();
    private readonly DataGridView _gridSales = AppTheme.MakeGrid();
    private readonly DataGridView _gridUsers = AppTheme.MakeGrid();
    private readonly Label _ratesLabel;
    private readonly Label _approvalsLabel;
    private bool _firstLoad = true;
    private readonly TableLayoutPanel[] _sections = new TableLayoutPanel[3];
    private readonly AppButton[] _tabs = new AppButton[3];

    public AdminDashboardForm()
    {
        User user = AppSession.CurrentUser!;
        AppTheme.StyleForm(this, "Admin dashboard");
        ClientSize = new Size(1180, 760);
        WindowState = FormWindowState.Maximized;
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
        string[] tabNames = { "Company approvals", "Company sales", "Users" };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            _tabs[i] = AppTheme.MakeButton(tabNames[i], Color.White, AppTheme.Muted, AppTheme.Cream, 0, 0, 190, 38);
            _tabs[i].Margin = new Padding(0, 0, 10, 0);
            _tabs[i].Click += (s, e) => ShowSection(index);
            tabBar.Controls.Add(_tabs[i]);
        }

        // ---- section 0: company approvals
        _approvalsLabel = AppTheme.MakeLabel("", AppTheme.BodyBold, AppTheme.Orange, 0, 0);
        _approvalsLabel.AutoSize = false;
        _approvalsLabel.Width = 330;
        _approvalsLabel.Dock = DockStyle.Left;
        _approvalsLabel.TextAlign = ContentAlignment.MiddleLeft;
        var compBar = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var compButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        var btnApprove = AppTheme.SmallButton("Approve", AppTheme.Green, Color.White);
        var btnReject = AppTheme.SmallButton("Reject", AppTheme.Red, Color.White);
        var btnSuspend = AppTheme.SmallButton("Suspend", AppTheme.Orange, Color.White);
        btnApprove.Click += (s, e) => ChangeCompany("Approved");
        btnReject.Click += (s, e) => ChangeCompany("Rejected");
        btnSuspend.Click += (s, e) => ChangeCompany("Suspended");
        compButtons.Controls.AddRange(new Control[] { btnApprove, btnReject, btnSuspend });
        compBar.Controls.Add(compButtons);
        compBar.Controls.Add(_approvalsLabel);
        _sections[0] = MakeSection(compBar, _gridCompanies);

        // ---- section 1: company-wise sales (with commission and net payout)
        _ratesLabel = AppTheme.MakeLabel("", AppTheme.Hint, AppTheme.Muted, 0, 0);
        _ratesLabel.Dock = DockStyle.Fill;
        _ratesLabel.AutoSize = false;
        _ratesLabel.TextAlign = ContentAlignment.MiddleLeft;
        _sections[1] = MakeSection(_ratesLabel, _gridSales);

        // ---- section 2: users (activate / deactivate)
        var userBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        var btnActivate = AppTheme.SmallButton("Activate", AppTheme.Green, Color.White);
        var btnDeactivate = AppTheme.SmallButton("Deactivate", AppTheme.Red, Color.White);
        btnActivate.Click += (s, e) => ChangeUserActive(true);
        btnDeactivate.Click += (s, e) => ChangeUserActive(false);
        userBar.Controls.AddRange(new Control[] { btnActivate, btnDeactivate });
        _sections[2] = MakeSection(userBar, _gridUsers);

        AppTheme.ColorStatusColumns(_gridCompanies, "CompanyStatus");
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
        var problems = new List<string>();
        void Part(string name, Action load)
        {
            try { load(); }
            catch (Exception ex) { problems.Add($"{name}: {ex.Message}"); }
        }

        Part("Totals", () =>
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
        });

        Part("Company approvals", () =>
        {
            _gridCompanies.DataSource = CompanyAdminRepository.GetCompanies();
            AppTheme.FinishGrid(_gridCompanies);
            int pending = CompanyAdminRepository.PendingCount();
            _approvalsLabel.Text = pending == 0 ? "No company is waiting for approval." : $"{pending} company(ies) waiting for approval";
            _approvalsLabel.ForeColor = pending == 0 ? AppTheme.Muted : AppTheme.Orange;
            _tabs[0].Text = pending == 0 ? "Company approvals" : $"Company approvals ({pending})";
        });

        Part("Company sales", () =>
        {
            _gridSales.DataSource = DashboardRepository.CompanySales();
            AppTheme.FinishGrid(_gridSales);
        });

        Part("Users", () =>
        {
            _gridUsers.DataSource = UserRepository.GetAllUsers();
            AppTheme.FinishGrid(_gridUsers);
        });

        if (_firstLoad) { _firstLoad = false; ShowSection(0); }

        if (problems.Count > 0)
            MessageBox.Show("Some data could not be loaded:\n\n" + string.Join("\n\n", problems) +
                            "\n\nCheck that 13_Changes.sql and 13_Company_Profile_Registration.sql were run in SSMS.",
                            "Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void ChangeCompany(string newStatus)
    {
        DataGridViewRow? row = _gridCompanies.CurrentRow;
        if (row == null) { MessageBox.Show("Select a company first."); return; }
        int id = Convert.ToInt32(row.Cells["CompanyID"].Value);
        string name = row.Cells["CompanyName"].Value?.ToString() ?? "";
        string current = row.Cells["CompanyStatus"].Value?.ToString() ?? "";
        if (!CompanyAdminRepository.CanMove(current, newStatus))
        {
            MessageBox.Show($"'{name}' is {current}. It cannot be changed to {newStatus} from here.\n\n" +
                            "Pending: Approve or Reject.   Approved: Suspend.   Suspended: Approve again.   (A rejected company must edit its profile and apply again.)",
                            "Not allowed", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        string msg = newStatus switch
        {
            "Approved" => $"Approve '{name}'? Its Event Planner can then create events and sell tickets.",
            "Rejected" => $"Reject '{name}'? It will not be able to create events.",
            _ => $"Suspend '{name}'? It will not be able to create new events or sell tickets."
        };
        if (MessageBox.Show(msg, "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string? note = null;
        if (newStatus is "Rejected" or "Suspended")
        {
            note = AskReason($"Reason for {(newStatus == "Rejected" ? "rejecting" : "suspending")} '{name}' (the company will see it):");
            if (note == null) return;
        }
        try { CompanyAdminRepository.Review(id, newStatus, note); LoadAll(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Error"); }
    }

    /// <summary>Small dialog asking for a reason. Returns null if cancelled.</summary>
    private static string? AskReason(string prompt)
    {
        using var f = new Form
        {
            Text = "Reason", ClientSize = new Size(460, 190), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = AppTheme.Cream, Font = AppTheme.Body
        };
        var lbl = new Label { Text = prompt, Left = 20, Top = 16, Width = 420, Height = 40 };
        var box = new TextBox { Left = 20, Top = 62, Width = 420, Height = 60, Multiline = true, MaxLength = 200 };
        var ok = new Button { Text = "OK", Left = 250, Top = 138, Width = 90, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Cancel", Left = 350, Top = 138, Width = 90, DialogResult = DialogResult.Cancel };
        f.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
        f.AcceptButton = ok; f.CancelButton = cancel;
        return f.ShowDialog() == DialogResult.OK ? box.Text.Trim() : null;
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
