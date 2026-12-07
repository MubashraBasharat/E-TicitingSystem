using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Module 4: ticket types (VIP, Standard, General) of an event, each with a price and a number of seats.
/// Choose the event at the top, then add or edit its ticket types.
/// </summary>
public class TicketTypeForm : Form
{
    private static readonly string[] TierNames = { "VIP", "Standard", "General" };

    private readonly int _companyId;
    private readonly int? _startEventId;
    private readonly CompanyPortalRepository _repo = new();

    private readonly ComboBox _cboEvent = new();
    private readonly ComboBox _cboTier = new();
    private readonly NumericUpDown _nudPrice = new();
    private readonly NumericUpDown _nudCapacity = new();
    private readonly DataGridView _grid = new();
    private Label _lblEventInfo = null!;
    private Label _lblMode = null!;
    private Label _lblAlloc = null!;
    private Label _lblPreview = null!;
    private RoundedButton _btnSave = null!;
    private RoundedButton _btnDelete = null!;

    private List<EventItem> _events = new();
    private List<TierItem> _tiers = new();
    private EventItem? _event;
    private int _editingId;          // 0 = adding a new ticket type
    private bool _loading;

    public TicketTypeForm(int companyId, int? eventId = null)
    {
        _companyId = companyId;
        _startEventId = eventId;

        SuspendLayout();
        Theme.ApplyForm(this, "Ticket types", new Size(1100, 650));
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadEvents();
    }

    private void BuildUi()
    {
        Theme.AddHeader(this, "Home  /  Company  /  Ticket types", "Ticket types");

        // ---- top: choose the event ----
        var top = Theme.Card(28, 124, 1044, 76);
        top.Controls.Add(Theme.MakeLabel("Event", Theme.BodyBold, Theme.Navy, 24, 10));
        _cboEvent.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboEvent.Font = Theme.Body;
        _cboEvent.DisplayMember = nameof(EventItem.DisplayText);
        _cboEvent.SetBounds(24, 36, 520, 28);
        _cboEvent.SelectedIndexChanged += (_, _) => OnEventChanged();
        top.Controls.Add(_cboEvent);
        _lblEventInfo = new Label
        {
            Font = Theme.Small,
            ForeColor = Theme.Muted,
            AutoSize = true,
            MaximumSize = new Size(460, 0),
            Location = new Point(564, 20)
        };
        top.Controls.Add(_lblEventInfo);
        Controls.Add(top);

        // ---- left: ticket types of the event ----
        var list = Theme.Card(28, 216, 620, 396);
        Theme.StyleGrid(_grid);
        Theme.AddColumn(_grid, "Ticket type", "TierName", 24);
        Theme.AddColumn(_grid, "Price (PKR)", "Price", 22, "N0");
        Theme.AddColumn(_grid, "Seats", "Capacity", 16, "N0");
        Theme.AddColumn(_grid, "Sold", "Sold", 16, "N0");
        Theme.AddColumn(_grid, "Left", "Available", 16, "N0");
        _grid.SetBounds(16, 16, 588, 320);
        _grid.SelectionChanged += (_, _) => OnRowSelected();
        list.Controls.Add(_grid);
        CompanyFormKit.Note(list,
            "At checkout customers get automatic pricing: VIP costs 10% more, and General is 5% cheaper when they buy 5 or more tickets.",
            20, 348, 580);
        Controls.Add(list);

        // ---- right: details form ----
        var form = Theme.Card(668, 216, 404, 396);
        _lblMode = Theme.MakeLabel("Add a ticket type", Theme.Title, Theme.Navy, 24, 16);
        form.Controls.Add(_lblMode);

        _cboTier.DropDownStyle = ComboBoxStyle.DropDownList;
        CompanyFormKit.Field(form, "Ticket type *", _cboTier, 24, 56, 356);

        _nudPrice.DecimalPlaces = 2;
        _nudPrice.Increment = 100;
        _nudPrice.Minimum = 0;
        _nudPrice.Maximum = 10_000_000;
        _nudPrice.ThousandsSeparator = true;
        _nudPrice.ValueChanged += (_, _) => UpdatePreview();
        CompanyFormKit.Field(form, "Price per ticket (PKR) *", _nudPrice, 24, 128, 200);

        _nudCapacity.Minimum = 1;
        _nudCapacity.Maximum = 1_000_000;
        _nudCapacity.ThousandsSeparator = true;
        _nudCapacity.Value = 100;
        _nudCapacity.ValueChanged += (_, _) => UpdatePreview();
        CompanyFormKit.Field(form, "Seats for this type *", _nudCapacity, 24, 200, 200);

        _lblAlloc = CompanyFormKit.Note(form, "", 24, 268, 356);
        _lblPreview = Theme.MakeLabel("", Theme.BodyBold, Theme.Green, 24, 304);
        form.Controls.Add(_lblPreview);

        _btnSave = Theme.MakeButton("Save", ButtonKind.Primary, 24, 340, 160, 42);
        _btnSave.Click += (_, _) => SaveTier();
        var btnNew = Theme.MakeButton("New", ButtonKind.Light, 192, 340, 84, 42);
        btnNew.Click += (_, _) => NewTier();
        _btnDelete = Theme.MakeButton("Delete", ButtonKind.Danger, 284, 340, 96, 42);
        _btnDelete.Click += (_, _) => DeleteTier();
        form.Controls.Add(_btnSave);
        form.Controls.Add(btnNew);
        form.Controls.Add(_btnDelete);
        Controls.Add(form);
    }

    // ---------- loading ----------
    private void LoadEvents()
    {
        try
        {
            // only events that can still sell tickets
            _events = _repo.GetEvents(_companyId).Where(e => e.Status is "Upcoming" or "Active").OrderBy(e => e.StartTime).ToList();
            if (_events.Count == 0)
            {
                _lblEventInfo.Text = "You have no upcoming events yet. Create an event first, then come back here.";
                _btnSave.Enabled = false;
                _btnDelete.Enabled = false;
                _cboTier.Enabled = _nudPrice.Enabled = _nudCapacity.Enabled = false;
                return;
            }

            _loading = true;
            _cboEvent.DataSource = _events;
            _cboEvent.DisplayMember = nameof(EventItem.DisplayText);
            int index = _startEventId == null ? 0 : Math.Max(0, _events.FindIndex(e => e.EventID == _startEventId));
            _cboEvent.SelectedIndex = index;
            _loading = false;
            OnEventChanged();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void OnEventChanged()
    {
        if (_loading || _cboEvent.SelectedItem is not EventItem ev) return;
        _event = ev;
        _lblEventInfo.Text = $"{ev.VenueName}  |  {ev.CategoryName}  |  {ev.StartTime:ddd dd MMM yyyy, h:mm tt}";
        _editingId = 0;
        LoadTiers();
    }

    private void LoadTiers()
    {
        if (_event == null) return;
        try
        {
            _tiers = _repo.GetTiers(_event.EventID);
            _loading = true;
            _grid.DataSource = _tiers;
            _grid.ClearSelection();
            foreach (DataGridViewRow row in _grid.Rows)
                if (row.DataBoundItem is TierItem t && t.TicketTypeID == _editingId) { row.Selected = true; break; }
            _loading = false;

            if (_editingId == 0) NewTier(); else UpdateAllocation();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void OnRowSelected()
    {
        if (_loading || _grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].DataBoundItem is not TierItem t) return;

        _editingId = t.TicketTypeID;
        _lblMode.Text = $"Edit {t.TierName} tickets";
        _cboTier.Items.Clear();
        _cboTier.Items.Add(t.TierName);          // the type of an existing ticket type cannot change
        _cboTier.SelectedIndex = 0;
        _cboTier.Enabled = false;
        _nudPrice.Value = Math.Clamp(t.Price, _nudPrice.Minimum, _nudPrice.Maximum);
        _nudCapacity.Value = Math.Clamp(t.Capacity, (int)_nudCapacity.Minimum, (int)_nudCapacity.Maximum);
        _btnSave.Enabled = true;
        _btnDelete.Enabled = t.Sold == 0;
        UpdateAllocation();
    }

    // ---------- actions ----------
    private void NewTier()
    {
        _editingId = 0;
        _lblMode.Text = "Add a ticket type";
        _grid.ClearSelection();

        var free = TierNames.Where(n => _tiers.All(t => t.TierName != n)).ToArray();
        _cboTier.Items.Clear();
        _cboTier.Items.AddRange(free);
        _cboTier.Enabled = free.Length > 0;
        _cboTier.SelectedIndex = free.Length > 0 ? 0 : -1;
        _nudPrice.Value = 0;
        _nudCapacity.Value = 100;
        _btnSave.Enabled = free.Length > 0;
        _btnDelete.Enabled = false;
        UpdateAllocation();

        if (free.Length == 0)
            _lblMode.Text = "All 3 ticket types are set up";
    }

    private void UpdateAllocation()
    {
        if (_event == null) return;
        try
        {
            var (venueCap, allocated) = _repo.GetCapacityInfo(_event.EventID);
            _lblAlloc.Text = $"The venue holds {venueCap:N0} people. {allocated:N0} seats are given to ticket types, {venueCap - allocated:N0} are still free.";
        }
        catch (Exception ex)
        {
            _lblAlloc.Text = ex.Message;
        }
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (_lblPreview == null) return;          // the numeric boxes fire ValueChanged while the form is still being built
        _lblPreview.Text = $"If sold out: {Theme.Pkr(_nudPrice.Value * _nudCapacity.Value)}";
    }

    private void SaveTier()
    {
        if (_event == null) return;
        if (_cboTier.SelectedItem is not string tier)
        { CompanyFormKit.Fail(this, _cboTier, "Choose the ticket type."); return; }

        int capacity = (int)_nudCapacity.Value;
        var existing = _tiers.FirstOrDefault(t => t.TicketTypeID == _editingId);
        if (existing != null && capacity < existing.Sold)
        { CompanyFormKit.Fail(this, _nudCapacity, $"{existing.Sold:N0} tickets are already sold, so seats cannot go below that."); return; }

        if (_nudPrice.Value == 0 &&
            !Theme.Confirm(this, "The price is 0, so these tickets will be free. Continue?", "Free tickets"))
            return;

        try
        {
            int id = _repo.SaveTier(new TierItem
            {
                TicketTypeID = _editingId,
                EventID = _event.EventID,
                TierName = tier,
                Price = _nudPrice.Value,
                Capacity = capacity
            });
            bool wasNew = _editingId == 0;
            _editingId = wasNew ? 0 : id;     // after adding, return to a blank form so the next tier is quick to add
            LoadTiers();
            Theme.ShowInfo(this, wasNew ? $"{tier} tickets added." : $"{tier} tickets updated.");
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void DeleteTier()
    {
        if (_editingId == 0) return;
        if (!Theme.Confirm(this, "Delete this ticket type? This cannot be undone.", "Delete ticket type")) return;

        try
        {
            _repo.DeleteTier(_editingId);
            _editingId = 0;
            LoadTiers();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }
}