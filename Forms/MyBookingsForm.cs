using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Module 5 (FR-13 booking history) and Module 8 (FR-12 cancellation): the customer sees bookings,
/// the tickets of the selected booking and the refunds, and can cancel an Active ticket.
/// The refund depends on the time left (CancellationPolicy), and the customer sees it before confirming.
/// A second button opens the events that were moved to a new time.
/// </summary>
public class MyBookingsForm : Form
{
    private readonly int _customerId;
    private readonly BookingRepository _bookings = new();
    private readonly RefundRepository _refunds = new();
    private readonly RescheduleRepository _reschedule = new();

    private readonly DataGridView _gridBookings = new();
    private readonly DataGridView _gridTickets = new();
    private readonly DataGridView _gridRefunds = new();
    private RoundedButton _btnCancel = null!;
    private RoundedButton _btnQr = null!;

    public MyBookingsForm(int customerId)
    {
        _customerId = customerId;

        SuspendLayout();
        Theme.ApplyForm(this, "My bookings", new Size(1060, 690));
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadAll();
    }

    private void BuildUi()
    {
        Theme.AddHeader(this, "Home  /  My bookings", "My bookings");

        // bookings
        var bookingsCard = Theme.Card(28, 110, 1004, 232);
        bookingsCard.Padding = new Padding(12);
        Theme.StyleGrid(_gridBookings);
        _gridBookings.Dock = DockStyle.Fill;
        Theme.AddColumn(_gridBookings, "#", "BookingID", 30);
        Theme.AddColumn(_gridBookings, "Event", "EventTitle", 150);
        Theme.AddColumn(_gridBookings, "Company", "CompanyName", 110);
        Theme.AddColumn(_gridBookings, "Event date", "EventStart", 110, "dd MMM, h:mm tt");
        Theme.AddColumn(_gridBookings, "Ticket", "TierName", 65);
        Theme.AddColumn(_gridBookings, "Qty", "Quantity", 35);
        Theme.AddColumn(_gridBookings, "Each (PKR)", "UnitPrice", 65, "N0");
        Theme.AddColumn(_gridBookings, "Total (PKR)", "TotalAmount", 70, "N0");
        Theme.AddColumn(_gridBookings, "Payment", "PaymentStatus", 90, status: true);
        _gridBookings.SelectionChanged += (_, _) => LoadTickets();
        bookingsCard.Controls.Add(_gridBookings);
        Controls.Add(bookingsCard);

        // tickets of the selected booking
        var ticketsCard = Theme.Card(28, 358, 490, 240);
        ticketsCard.Padding = new Padding(12, 44, 12, 12);
        ticketsCard.Controls.Add(Theme.MakeLabel("Tickets in the selected booking", Theme.BodyBold, Theme.Navy, 16, 12));
        Theme.StyleGrid(_gridTickets);
        _gridTickets.Dock = DockStyle.Fill;
        Theme.AddColumn(_gridTickets, "Ticket #", "TicketID", 40);
        Theme.AddColumn(_gridTickets, "Code", "TicketCode", 190);
        Theme.AddColumn(_gridTickets, "Status", "Status", 70, status: true);
        _gridTickets.SelectionChanged += (_, _) => UpdateCancelButton();
        ticketsCard.Controls.Add(_gridTickets);
        Controls.Add(ticketsCard);

        // refunds
        var refundsCard = Theme.Card(534, 358, 498, 240);
        refundsCard.Padding = new Padding(12, 44, 12, 12);
        refundsCard.Controls.Add(Theme.MakeLabel("My refunds", Theme.BodyBold, Theme.Navy, 16, 12));
        Theme.StyleGrid(_gridRefunds);
        _gridRefunds.Dock = DockStyle.Fill;
        Theme.AddColumn(_gridRefunds, "#", "RefundID", 25);
        Theme.AddColumn(_gridRefunds, "Event", "EventTitle", 110);
        Theme.AddColumn(_gridRefunds, "Amount (PKR)", "Amount", 70, "N0");
        Theme.AddColumn(_gridRefunds, "Status", "Status", 70, status: true);
        refundsCard.Controls.Add(_gridRefunds);
        Controls.Add(refundsCard);

        // cancel
        _btnCancel = Theme.MakeButton("Cancel selected ticket", ButtonKind.Danger, 28, 618, 220, 44);
        _btnCancel.Enabled = false;
        _btnCancel.Click += (_, _) => CancelSelectedTicket();
        Controls.Add(_btnCancel);
        _btnQr = Theme.MakeButton("Show QR code", ButtonKind.Dark, 264, 618, 200, 44);
        _btnQr.Enabled = false;
        _btnQr.Click += (_, _) => ShowQr();
        Controls.Add(_btnQr);
        Controls.Add(Theme.MakeLabel("Refund: 100% (72h or more), 50% (24 to 72h).",
            Theme.Small, Theme.Muted, 484, 631));

        // events that were moved to a new time
        var btnMoved = Theme.MakeButton("Rescheduled events", ButtonKind.Dark, 812, 618, 220, 44);
        btnMoved.Click += (_, _) =>
        {
            using var form = new RescheduleNoticesForm(_customerId);
            form.ShowDialog(this);
            LoadAll((_gridBookings.CurrentRow?.DataBoundItem as Booking)?.BookingID);   // refresh after a refund
        };
        Controls.Add(btnMoved);
    }

    private void LoadAll(int? keepBooking = null)
    {
        try
        {
            _gridBookings.DataSource = _bookings.GetBookingHistory(_customerId);
            _gridRefunds.DataSource = _refunds.GetForCustomer(_customerId);
            if (keepBooking is int id) SelectBooking(id);
            LoadTickets();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void SelectBooking(int bookingId)
    {
        foreach (DataGridViewRow row in _gridBookings.Rows)
        {
            if (row.DataBoundItem is Booking b && b.BookingID == bookingId)
            {
                _gridBookings.CurrentCell = row.Cells[0];
                break;
            }
        }
    }

    private void LoadTickets()
    {
        try
        {
            if (_gridBookings.CurrentRow?.DataBoundItem is Booking booking)
                _gridTickets.DataSource = _bookings.GetTicketsOfBooking(booking.BookingID, _customerId);
            else
                _gridTickets.DataSource = null;
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
        UpdateCancelButton();
    }

    private void UpdateCancelButton()
    {
        bool active = _gridTickets.CurrentRow?.DataBoundItem is IssuedTicket { Status: "Active" };
        _btnCancel.Enabled = active;
        _btnQr.Enabled = active;
    }

    /// <summary>Module 6: shows the QR image of the selected ticket.</summary>
    private void ShowQr()
    {
        if (_gridTickets.CurrentRow?.DataBoundItem is not IssuedTicket ticket) return;
        string title = (_gridBookings.CurrentRow?.DataBoundItem as Booking)?.EventTitle ?? "Your ticket";
        using var form = new TicketQrForm(ticket.TicketCode, title);
        form.ShowDialog(this);
    }

    private void CancelSelectedTicket()
    {
        if (_gridTickets.CurrentRow?.DataBoundItem is not IssuedTicket ticket) return;
        int? bookingId = (_gridBookings.CurrentRow?.DataBoundItem as Booking)?.BookingID;

        try
        {
            // 1) what would the customer get? (from the CancellationPolicy table)
            CancelPreview preview = _reschedule.GetCancelPreview(ticket.TicketID, _customerId);
            if (!preview.CanCancel)
            {
                Theme.ShowInfo(this, "This ticket can no longer be cancelled. Less than 24 hours are left before the event.");
                return;
            }

            // 2) ask with the real numbers
            if (!Theme.Confirm(this,
                    $"Cancel ticket {ticket.TicketCode}?\n\n" +
                    $"Refund: {Theme.Pkr(preview.RefundAmount)} ({preview.RefundPercent:0}%)\n" +
                    $"Cancellation charge: {Theme.Pkr(preview.PenaltyAmount)}",
                    "Cancel ticket"))
                return;

            // 3) cancel
            var refund = _refunds.CancelTicket(ticket.TicketID, _customerId);
            Theme.ShowInfo(this, $"The ticket is cancelled. A refund of {Theme.Pkr(refund.Amount)} is pending.");
            LoadAll(bookingId);
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }
}