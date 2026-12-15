#nullable enable
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Customer home: booking history + small summary cards.</summary>
public class BookingHistoryForm : Form
{
    private readonly KpiCard _kBookings = new("Total bookings", AppTheme.Navy, AppTheme.Amber, AppTheme.OnNavy);
    private readonly KpiCard _kTickets = new("Tickets bought", AppTheme.Amber, AppTheme.Navy, AppTheme.Navy);
    private readonly KpiCard _kPaid = new("Total paid (PKR)", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly KpiCard _kRefunds = new("Refund bookings", Color.White, AppTheme.Navy, AppTheme.Muted);
    private readonly DataGridView _grid = AppTheme.MakeGrid();

    public BookingHistoryForm()
    {
        User user = AppSession.CurrentUser!;
        AppTheme.StyleForm(this, "My bookings");
        ClientSize = new Size(1100, 700);
        MinimumSize = new Size(900, 600);

        TableLayoutPanel header = AppTheme.MakeHeader($"{AppTheme.Greeting()}, {user.FirstName}.", "Your bookings and tickets", out _, out FlowLayoutPanel bar);

        // TEAM HOOK: the "Browse events / Book tickets" button of the Booking module can be added to this bar.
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

        AppTheme.ColorStatusColumns(_grid, "PaymentStatus");

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(28, 20, 28, 24), BackColor = AppTheme.Cream };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(AppTheme.MakeKpiRow(_kBookings, _kTickets, _kPaid, _kRefunds), 0, 1);
        root.Controls.Add(AppTheme.MakeGridCard(_grid), 0, 2);
        Controls.Add(root);

        Shown += (s, e) => LoadData();
    }

    private void LoadData()
    {
        try
        {
            DataTable dt = DashboardRepository.BookingHistory(AppSession.CurrentUser!.UserID);
            _grid.DataSource = dt;
            AppTheme.FinishGrid(_grid);

            _kBookings.SetValue(dt.Rows.Count.ToString(), "all time");
            _kTickets.SetValue(AppTheme.SumOf(dt, "Quantity").ToString("N0"), "in all bookings");
            _kPaid.SetValue(AppTheme.Money(AppTheme.SumOf(dt, "TotalAmount", "PaymentStatus = 'Paid'")), "paid bookings");
            _kRefunds.SetValue(dt.Select("PaymentStatus <> 'Paid'").Length.ToString(), "pending or refunded");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load your bookings:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
