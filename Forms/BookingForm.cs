using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.Services;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>Module 5 (FR-09): choose ticket type and quantity, see the automatic price, confirm the booking.</summary>
public class BookingForm : Form
{
    private readonly int _customerId;
    private readonly EventSummary _event;
    private readonly BookingRepository _repo = new();

    private readonly ComboBox _cboTier = new();
    private readonly NumericUpDown _nudQty = new();
    private readonly ListBox _lstCodes = new();
    private Label _lblRule = null!;
    private Label _lblUnit = null!;
    private Label _lblTotal = null!;
    private Label _lblDone = null!;
    private RoundedButton _btnConfirm = null!;
    private RoundedPanel _orderCard = null!;
    private RoundedPanel _doneCard = null!;
    private bool _updating;

    public BookingForm(int customerId, EventSummary ev)
    {
        _customerId = customerId;
        _event = ev;

        SuspendLayout();
        Theme.ApplyForm(this, "Book tickets", new Size(1060, 580));
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadTiers();
    }

    private void BuildUi()
    {
        Theme.AddHeader(this, "Home  /  Events  /  Book", _event.Title);

        // left: what the customer is booking
        var info = Theme.Card(28, 124, 380, 420, Theme.Navy, 22);
        int y = 28;
        AddInfo(info, ref y, "Company", _event.CompanyName);
        AddInfo(info, ref y, "When", $"{_event.StartTime:dddd, dd MMM yyyy}\n{_event.StartTime:h:mm tt} to {_event.EndTime:h:mm tt}");
        AddInfo(info, ref y, "Where", $"{_event.VenueName}, {_event.City}");
        AddInfo(info, ref y, "Category", _event.CategoryName);
        if (!string.IsNullOrWhiteSpace(_event.Description))
        {
            info.Controls.Add(new Label
            {
                Text = _event.Description,
                Font = Theme.Body,
                ForeColor = Theme.OnNavy,
                AutoSize = true,
                MaximumSize = new Size(332, 0),
                Location = new Point(24, y)
            });
        }
        Controls.Add(info);

        // right: order card
        _orderCard = Theme.Card(428, 124, 604, 420);
        _orderCard.Controls.Add(Theme.MakeLabel("Ticket type", Theme.BodyBold, Theme.Navy, 24, 24));
        _cboTier.SetBounds(24, 52, 556, 28);
        _cboTier.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboTier.SelectedIndexChanged += (_, _) => UpdateSummary();
        _orderCard.Controls.Add(_cboTier);

        _orderCard.Controls.Add(Theme.MakeLabel("Quantity (up to 6 per event)", Theme.BodyBold, Theme.Navy, 24, 104));
        _nudQty.SetBounds(24, 132, 110, 28);
        _nudQty.Minimum = 1;
        _nudQty.Maximum = Booking.MaxTicketsPerBooking;
        _nudQty.Value = 1;
        _nudQty.ValueChanged += (_, _) => UpdateSummary();
        _orderCard.Controls.Add(_nudQty);

        _lblRule = Theme.MakeLabel("", Theme.Small, Theme.Muted, 24, 176);
        _orderCard.Controls.Add(_lblRule);

        var totalCard = Theme.Card(24, 212, 556, 112, Theme.Navy, 18);
        totalCard.Controls.Add(Theme.MakeLabel("Total", Theme.Small, Theme.Amber, 22, 12));
        _lblTotal = Theme.MakeLabel("PKR 0", Theme.Display, Color.White, 20, 32);
        totalCard.Controls.Add(_lblTotal);
        _lblUnit = Theme.MakeLabel("", Theme.Small, Theme.OnNavy, 22, 82);
        totalCard.Controls.Add(_lblUnit);
        _orderCard.Controls.Add(totalCard);

        _btnConfirm = Theme.MakeButton("Confirm booking", ButtonKind.Primary, 24, 346, 556, 50);
        _btnConfirm.Click += (_, _) => Confirm();
        _orderCard.Controls.Add(_btnConfirm);
        Controls.Add(_orderCard);

        // right: confirmation card (hidden until the booking succeeds)
        _doneCard = Theme.Card(428, 124, 604, 420);
        _doneCard.Visible = false;
        _doneCard.Controls.Add(Theme.MakeLabel("Booking confirmed", Theme.Heading, Theme.Navy, 24, 22));
        _lblDone = new Label
        {
            Font = Theme.Body,
            ForeColor = Theme.Navy,
            AutoSize = true,
            MaximumSize = new Size(556, 0),
            Location = new Point(24, 72)
        };
        _doneCard.Controls.Add(_lblDone);
        _doneCard.Controls.Add(Theme.MakeLabel("Your ticket codes", Theme.BodyBold, Theme.Navy, 24, 130));
        _lstCodes.SetBounds(24, 158, 556, 176);
        _lstCodes.BorderStyle = BorderStyle.None;
        _lstCodes.BackColor = Theme.Cream;
        _lstCodes.ForeColor = Theme.Navy;
        _lstCodes.Font = Theme.Mono;
        _lstCodes.IntegralHeight = false;
        _doneCard.Controls.Add(_lstCodes);
        var btnDone = Theme.MakeButton("Done", ButtonKind.Dark, 24, 350, 556, 50);
        btnDone.Click += (_, _) => Close();
        _doneCard.Controls.Add(btnDone);
        Controls.Add(_doneCard);
    }

    private static void AddInfo(Control card, ref int y, string caption, string value)
    {
        card.Controls.Add(Theme.MakeLabel(caption, Theme.Small, Theme.Amber, 24, y));
        var v = Theme.MakeLabel(value, Theme.Title, Color.White, 24, y + 22);
        card.Controls.Add(v);
        y += 22 + v.PreferredHeight + 18;
    }

    private void LoadTiers()
    {
        try
        {
            int keep = _cboTier.SelectedItem is TicketTypeOption current ? current.TicketTypeID : 0;
            var tiers = _repo.GetTicketTypes(_event.EventID);
            _cboTier.DataSource = tiers;
            int index = tiers.FindIndex(t => t.TicketTypeID == keep);
            if (index >= 0) _cboTier.SelectedIndex = index;
            UpdateSummary();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    /// <summary>Recalculates the limits, the rule text and the total whenever the tier or quantity changes.</summary>
    private void UpdateSummary()
    {
        if (_updating) return;
        _updating = true;
        try
        {
            if (_cboTier.SelectedItem is not TicketTypeOption tier)
            {
                _btnConfirm.Enabled = false;
                _nudQty.Enabled = false;
                _lblRule.Text = "No tickets are on sale for this event.";
                _lblUnit.Text = string.Empty;
                _lblTotal.Text = Theme.Pkr(0);
                return;
            }

            bool soldOut = tier.Available <= 0;
            _nudQty.Maximum = Math.Max(1, Math.Min(Booking.MaxTicketsPerBooking, tier.Available));
            if (_nudQty.Value > _nudQty.Maximum) _nudQty.Value = _nudQty.Maximum;
            _nudQty.Enabled = !soldOut;
            _btnConfirm.Enabled = !soldOut;

            int qty = (int)_nudQty.Value;
            decimal unit = PriceCalculator.UnitPrice(tier.TierName, tier.Price, qty);
            _lblUnit.Text = $"Price per ticket: {Theme.Pkr(unit)}";
            _lblRule.Text = soldOut ? "This ticket type is sold out." : PriceCalculator.Describe(tier.TierName, qty);
            _lblTotal.Text = Theme.Pkr(unit * qty);
        }
        finally
        {
            _updating = false;
        }
    }

    private void Confirm()
    {
        if (_cboTier.SelectedItem is not TicketTypeOption tier) return;

        int qty = (int)_nudQty.Value;
        decimal unit = PriceCalculator.UnitPrice(tier.TierName, tier.Price, qty);
        _btnConfirm.Enabled = false;
        try
        {
            var result = _repo.BookTickets(_customerId, tier.TicketTypeID, qty, unit);
            ShowConfirmation(result, tier);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Booking not completed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            LoadTiers();   // refresh the seats left and the button state
        }
    }

    private void ShowConfirmation(BookingResult result, TicketTypeOption tier)
    {
        _lblDone.Text = $"Booking #{result.BookingID}: {result.Quantity} x {tier.TierName} for {_event.Title}. Total {Theme.Pkr(result.Total)}.";
        _lstCodes.Items.Clear();
        foreach (var ticket in result.Tickets) _lstCodes.Items.Add(ticket.TicketCode);
        _orderCard.Visible = false;
        _doneCard.Visible = true;
    }
}
