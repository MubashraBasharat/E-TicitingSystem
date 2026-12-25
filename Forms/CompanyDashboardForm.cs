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
    private readonly AppButton _btnEvents;
    private readonly AppButton _btnTickets;
    private readonly Label _note;

    public CompanyDashboardForm()
    {
        User user = AppSession.CurrentUser!;
        _companyId = user.CompanyID ?? 0;
        AppTheme.StyleForm(this, "Event Planner dashboard");
        ClientSize = new Size(1180, 720);
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1000, 620);

        TableLayoutPanel header = AppTheme.MakeHeader($"{AppTheme.Greeting()}, {user.FirstName}.", user.CompanyName, out _subtitle, out FlowLayoutPanel bar);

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

        _note = AppTheme.MakeLabel("Net payout = ticket revenue + cancellation penalties - platform commission.",
                                   AppTheme.Hint, AppTheme.Muted, 0, 0);
        _note.Dock = DockStyle.Fill;
        _note.AutoSize = false;
        _note.TextAlign = ContentAlignment.MiddleLeft;

        // ---- planner actions: venues, events, ticket types, refunds
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(0, 4, 0, 0) };
        var btnVenues = AppTheme.MakeButton("Venues", AppTheme.Navy, Color.White, AppTheme.Cream, 0, 0, 130, 40);
        _btnEvents = AppTheme.MakeButton("Events", AppTheme.Navy, Color.White, AppTheme.Cream, 0, 0, 130, 40);
        _btnTickets = AppTheme.MakeButton("Ticket types", AppTheme.Navy, Color.White, AppTheme.Cream, 0, 0, 150, 40);
        var btnRefunds = AppTheme.MakeButton("Refunds", AppTheme.Amber, AppTheme.Navy, AppTheme.Cream, 0, 0, 130, 40);
        var btnProfileCo = AppTheme.MakeButton("Company profile", Color.White, AppTheme.Navy, AppTheme.Cream, 0, 0, 170, 40);
        btnProfileCo.BorderColor = AppTheme.Border;
        foreach (var b in new[] { btnVenues, _btnEvents, _btnTickets, btnRefunds, btnProfileCo }) b.Margin = new Padding(0, 0, 10, 0);
        btnVenues.Click += (s, e) => OpenDialog(() => new SmartETicketing.Forms.VenueForm(_companyId));
        _btnEvents.Click += (s, e) => OpenDialog(() => new SmartETicketing.Forms.EventForm(_companyId));
        _btnTickets.Click += (s, e) => OpenDialog(() => new SmartETicketing.Forms.TicketTypeForm(_companyId));
        btnRefunds.Click += (s, e) => OpenDialog(() => new SmartETicketing.Forms.RefundsForm(user.UserID));
        btnProfileCo.Click += (s, e) => OpenDialog(() => new SmartETicketing.Forms.CompanyRegisterForm(_companyId));
        actions.Controls.AddRange(new Control[] { btnVenues, _btnEvents, _btnTickets, btnRefunds, btnProfileCo });

        AppTheme.ColorStatusColumns(_grid, "EventStatus");

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(28, 20, 28, 24), BackColor = AppTheme.Cream };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(AppTheme.MakeKpiRow(_kNet, _kRevenue, _kCommission, _kTickets, _kEvents), 0, 1);
        root.Controls.Add(actions, 0, 2);
        root.Controls.Add(_note, 0, 3);
        root.Controls.Add(AppTheme.MakeGridCard(_grid), 0, 4);
        Controls.Add(root);

        Shown += (s, e) => LoadData();
    }

    private string ReviewReason()
    {
        try { return SmartETicketing.Data.CompanyPortal.Repository(_companyId).GetCompany(_companyId)?.ReviewNote ?? ""; }
        catch { return ""; }
    }

    private void OpenDialog(Func<Form> create)
    {
        try
        {
            using Form f = create();
            f.ShowDialog(this);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not open this screen:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        LoadData();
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

                bool approved = status == "Approved";
                _btnEvents.Enabled = approved;
                _btnTickets.Enabled = approved;
                _note.Text = approved
                    ? "Net payout = ticket revenue + cancellation penalties - platform commission."
                    : status == "Pending"
                        ? "Your company is waiting for Admin approval. You can add venues now; events and ticket types unlock after approval."
                        : $"Your company is {status}." + (ReviewReason() is { Length: > 0 } why ? "  Admin's reason: " + why : "");
                _note.ForeColor = approved ? AppTheme.Muted : AppTheme.Orange;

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
