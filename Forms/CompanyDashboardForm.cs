#nullable enable
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Event Planner (Company Manager) dashboard: sales, commission and net payout of his own company only.</summary>
public class CompanyDashboardForm : Form
{
    private readonly KpiCard _kNet = new("Net payout (PKR)", AppTheme.Navy, AppTheme.Amber, AppTheme.OnNavy);
    private readonly KpiCard _kRevenue = new("Revenue (PKR)", AppTheme.Amber, AppTheme.Navy, AppTheme.Navy);
    private readonly KpiCard _kCommission = new("Commission (PKR)", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly KpiCard _kTickets = new("Tickets sold", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly KpiCard _kEvents = new("Events", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly DataGridView _grid = AppTheme.MakeGrid();
    private readonly Label _subtitle;
    private readonly int _companyId;

    public CompanyDashboardForm()
    {
        User user = AppSession.CurrentUser!;
        _companyId = user.CompanyID ?? 0;
        AppTheme.StyleForm(this, "Event Planner dashboard");
        ClientSize = new Size(1180, 720);
        MinimumSize = new Size(1000, 620);

        TableLayoutPanel header = AppTheme.MakeHeader($"{AppTheme.Greeting()}, {user.FirstName}.", user.CompanyName, out _subtitle, out FlowLayoutPanel bar);

        // TEAM HOOK: buttons of the Event / Venue modules ("Create event", "My events") can be added to this bar.
        var btnRefresh = AppTheme.MakeButton("Refresh", Color.White, AppTheme.Navy, AppTheme.Cream, 0, 0, 100, 40);
        var btnProfile = AppTheme.MakeButton("Profile", Color.White, AppTheme.Navy, AppTheme.Cream, 0, 0, 100, 40);
        var btnLogout = AppTheme.MakeButton("Logout", AppTheme.Navy, Color.White, AppTheme.Cream, 0, 0, 100, 40);
        foreach (var b in new[] { btnRefresh, btnProfile, btnLogout }) b.Margin = new Padding(8, 0, 0, 0);
        btnRefresh.BorderColor = AppTheme.Border;
        btnProfile.BorderColor = AppTheme.Border;
        btnRefresh.Click += (s, e) => LoadData();
        btnProfile.Click += (s, e) => { using var f = new ProfileForm(); f.ShowDialog(this); };
        btnLogout.Click += (s, e) => Close();
        bar.Controls.AddRange(new Control[] { btnRefresh, btnProfile, btnLogout });

        var note = AppTheme.MakeLabel("Net payout = ticket revenue + cancellation penalties - platform commission.",
                                      AppTheme.Hint, AppTheme.Muted, 0, 0);
        note.Dock = DockStyle.Fill;
        note.AutoSize = false;
        note.TextAlign = ContentAlignment.MiddleLeft;

        AppTheme.ColorStatusColumns(_grid, "EventStatus");

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(28, 20, 28, 24), BackColor = AppTheme.Cream };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(AppTheme.MakeKpiRow(_kNet, _kRevenue, _kCommission, _kTickets, _kEvents), 0, 1);
        root.Controls.Add(note, 0, 2);
        root.Controls.Add(AppTheme.MakeGridCard(_grid), 0, 3);
        Controls.Add(root);

        Shown += (s, e) => LoadData();
    }

    private void LoadData()
    {
        try
        {
            DataRow? t = DashboardRepository.CompanyTotals(_companyId);
            if (t != null)
            {
                string status = t["CompanyStatus"].ToString() ?? "";
                _subtitle.Text = $"{t["CompanyName"]}  ·  {status}" +
                                 (status == "Approved" ? "" : "  (you can sell tickets only after the Admin approves the company)");
                _subtitle.ForeColor = AppTheme.StatusColor(status);

                _kNet.SetValue(AppTheme.Money(t["NetPayout"]), "after commission");
                _kRevenue.SetValue(AppTheme.Money(t["Revenue"]), "ticket sales");
                _kCommission.SetValue(AppTheme.Money(t["Commission"]), "platform fee");
                _kTickets.SetValue(AppTheme.Money(t["TicketsSold"]), $"{t["TicketsCancelled"]} cancelled");
                _kEvents.SetValue(AppTheme.Money(t["TotalEvents"]), "all events");
            }
            _grid.DataSource = DashboardRepository.EventSales(_companyId);
            AppTheme.FinishGrid(_grid);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load the dashboard:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
