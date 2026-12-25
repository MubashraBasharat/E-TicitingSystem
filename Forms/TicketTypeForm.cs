using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.Services;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Module 4: the ticket types (VIP, Standard, General) of an event: price, seats, refund rule,
/// and what the company receives after the platform commission.
/// </summary>
public class TicketTypeForm : CompanyScreenForm
{
    private const string TierPrompt = "Select a type";

    private readonly int _companyId;
    private readonly int? _startEventId;
    private readonly DataGridView _grid = new();

    private FormField<ComboBox> _fEvent = null!;
    private FormField<ComboBox> _fTier = null!;
    private FormField<NumberBox> _fPrice = null!;
    private FormField<NumberBox> _fSeats = null!;
    private FormField<NumberBox> _fDays = null!;
    private FormField<NumberBox> _fLate = null!;
    private StatusPill _pill = null!;
    private Label _lblEventInfo = null!;
    private Label _lblAlloc = null!;
    private Label _lblAllocSub = null!;
    private Label _lblEmpty = null!;
    private Label _lblPricing = null!;
    private Label _lblRevenue = null!;
    private Label _lblMode = null!;
    private Label _lblPolicy = null!;
    private Label _lblCommission = null!;
    private RoundedPanel _allocTrack = null!;
    private RoundedPanel _allocFill = null!;
    private RoundedButton _btnSave = null!;
    private RoundedButton _btnDelete = null!;

    private List<EventItem> _events = new();
    private List<TierItem> _tiers = new();
    private Dictionary<string, decimal> _rates = new();
    private EventItem? _event;
    private int _editingId;          // 0 = adding a new ticket type
    private int _eventIndex = -1;
    private int _venueCapacity;
    private int _allocated;
    private bool _binding;

    public TicketTypeForm(int companyId, int? eventId = null, ICompanyPortalRepository? repo = null)
        : base("Ticket types", "Home  /  Company  /  Ticket types", "Ticket types", new Size(1060, 580), repo ?? CompanyPortal.Repository(companyId))
    {
        _companyId = companyId;
        _startEventId = eventId;

        BuildUi();
        ResumeLayout(false);
        Shown += (_, _) => LoadEvents();
    }

    private IEnumerable<IFormField> Inputs => new IFormField[] { _fTier, _fPrice, _fSeats, _fDays, _fLate };

    private void BuildUi()
    {
        BuildTopCard();
        BuildListCard();
        BuildFormCard();
    }

    private void BuildTopCard()
    {
        var top = Theme.Card(28, 118, 1004, 82);

        // created directly (not with AddField): picking another event is navigation, not an unsaved edit
        _fEvent = new FormField<ComboBox>("Event", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 400)
        {
            Location = new Point(20, 5)
        };
        top.Controls.Add(_fEvent);
        _fEvent.Input.DisplayMember = nameof(EventItem.DisplayText);
        _fEvent.Input.SelectedIndexChanged += (_, _) => OnEventPicked();

        _lblEventInfo = new Label
        {
            Font = Theme.Body,
            ForeColor = Theme.Muted,
            AutoSize = true,
            MaximumSize = new Size(300, 0),
            Location = new Point(440, 12)
        };
        top.Controls.Add(_lblEventInfo);
        _pill = new StatusPill { Location = new Point(440, 50), Visible = false };
        top.Controls.Add(_pill);

        // venue seats: how much of the venue is given to ticket types
        _lblAlloc = Theme.MakeLabel("", Theme.BodyBold, Theme.Navy, 760, 14);
        top.Controls.Add(_lblAlloc);
        _allocTrack = Theme.Card(760, 42, 224, 10, Theme.Cream, 5);
        _allocFill = Theme.Card(760, 42, 0, 10, Theme.Amber, 5);
        top.Controls.Add(_allocTrack);
        top.Controls.Add(_allocFill);
        _allocFill.BringToFront();
        _lblAllocSub = Theme.MakeLabel("", Theme.Small, Theme.Muted, 760, 56);
        top.Controls.Add(_lblAllocSub);
        Controls.Add(top);
    }

    private void BuildListCard()
    {
        var list = Theme.Card(28, 212, 604, 368);
        Theme.StyleGrid(_grid);
        Theme.AddColumn(_grid, "Type", nameof(TierItem.TierName), 18);
        CompanyFormKit.AddNumberColumn(_grid, "Price", nameof(TierItem.Price), 18);
        CompanyFormKit.AddNumberColumn(_grid, "Seats", nameof(TierItem.Capacity), 14);
        CompanyFormKit.AddNumberColumn(_grid, "Sold", nameof(TierItem.Sold), 12);
        CompanyFormKit.AddNumberColumn(_grid, "Left", nameof(TierItem.Available), 12);
        Theme.AddColumn(_grid, "Refund rule", nameof(TierItem.RefundShort), 26);
        _grid.SetBounds(16, 16, 572, 244);
        _grid.SelectionChanged += (_, _) => OnRowSelected();
        _grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Delete) return;
            DeleteTier();
            e.Handled = true;
        };
        list.Controls.Add(_grid);
        _lblEmpty = CompanyFormKit.AttachEmptyState(_grid);

        _lblPricing = CompanyFormKit.Note(list, "", 20, 270, 564);
        _lblRevenue = Theme.MakeLabel("", Theme.BodyBold, Theme.Green, 20, 310);
        list.Controls.Add(_lblRevenue);
        Controls.Add(list);
    }

    private void BuildFormCard()
    {
        var form = Theme.Card(648, 212, 384, 368);
        _lblMode = Theme.MakeLabel("Add a ticket type", Theme.Title, Theme.Navy, 20, 10);
        form.Controls.Add(_lblMode);

        _fTier = AddField(form, nameof(TierItem.TierName), "Type", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 20, 40, 170);
        _fPrice = AddField(form, nameof(TierItem.Price), "Price (PKR)",
            new NumberBox { Minimum = 0, Maximum = PortalRules.MaxPrice, PlaceholderText = "0" }, 202, 40, 162);
        _fSeats = AddField(form, nameof(TierItem.Capacity), "Seats",
            new NumberBox { Minimum = 0, Maximum = PortalRules.MaxVenueCapacity, PlaceholderText = "Seats" }, 20, 112, 100);
        _fDays = AddField(form, nameof(TierItem.RefundWindowDays), "Full refund",
            new NumberBox { Minimum = 0, Maximum = 365, PlaceholderText = "Days" }, 130, 112, 110);
        _fLate = AddField(form, nameof(TierItem.LateRefundPercent), "Late refund",
            new NumberBox { Minimum = 0, Maximum = 100, PlaceholderText = "%" }, 254, 112, 110);
        _fDays.ShowHint("days before event");
        _fLate.ShowHint("% of the price");
        // The refund rule is the same for every event (platform cancellation policy), so these two inputs are hidden.
        _fDays.Visible = false;
        _fLate.Visible = false;

        // the refund rule in plain words
        var policy = CompanyFormKit.Banner(form, "", Theme.AmberSoft, Theme.AmberText, 20, 192, 344, 62);
        _lblPolicy = (Label)policy.Controls[0];
        _lblCommission = CompanyFormKit.Note(form, "", 20, 262, 344, Theme.Navy);

        _fTier.Input.SelectedIndexChanged += (_, _) => UpdatePreview();
        _fPrice.Input.ValueChanged += (_, _) => UpdatePreview();
        _fSeats.Input.ValueChanged += (_, _) => { UpdatePreview(); UpdateAllocation(); };
        _fDays.Input.ValueChanged += (_, _) => UpdatePreview();
        _fLate.Input.ValueChanged += (_, _) => UpdatePreview();

        _btnSave = Theme.MakeButton("Save", ButtonKind.Primary, 20, 316, 150);
        _btnSave.Click += (_, _) => SaveTier();
        var btnNew = Theme.MakeButton("New", ButtonKind.Light, 178, 316, 72);
        btnNew.Click += (_, _) => NewTier();
        _btnDelete = Theme.MakeButton("Delete", ButtonKind.Danger, 258, 316, 106);
        _btnDelete.Click += (_, _) => DeleteTier();
        form.Controls.Add(_btnSave);
        form.Controls.Add(btnNew);
        form.Controls.Add(_btnDelete);
        Controls.Add(form);
    }

    protected override void OnSaveRequested() => SaveTier();
    protected override void OnNewRequested() => NewTier();

    // ---------- events ----------
    private void LoadEvents()
    {
        if (!TryRun(() =>
        {
            _events = Repo.GetEvents(_companyId).Where(e => e.IsEditable).OrderBy(e => e.StartTime).ToList();
            _rates = Repo.GetCommissionRates().ToDictionary(r => r.TierName, r => r.CommissionPercent);
        })) return;

        if (_events.Count == 0)
        {
            _lblEventInfo.Text = "No upcoming events yet.\nCreate an event first.";
            _lblEmpty.Text = "No events to set up.";
            _lblEmpty.Visible = true;
            _fEvent.Enabled = false;
            foreach (var field in Inputs) field.Enabled = false;
            _btnSave.Enabled = false;
            _btnDelete.Visible = false;
            return;
        }

        int index = _startEventId == null ? 0 : Math.Max(0, _events.FindIndex(e => e.EventID == _startEventId));
        _binding = true;
        _fEvent.Input.DataSource = _events;
        _fEvent.Input.DisplayMember = nameof(EventItem.DisplayText);
        _fEvent.Input.SelectedIndex = index;
        _binding = false;
        _eventIndex = index;
        ShowEvent(_events[index]);
    }

    private void OnEventPicked()
    {
        if (_binding || _fEvent.Input.SelectedItem is not EventItem ev) return;

        if (!ConfirmDiscard())
        {
            _binding = true;
            _fEvent.Input.SelectedIndex = _eventIndex;        // stay on the previous event
            _binding = false;
            return;
        }
        _eventIndex = _fEvent.Input.SelectedIndex;
        ShowEvent(ev);
    }

    private void ShowEvent(EventItem ev)
    {
        _event = ev;
        _lblEventInfo.Text = $"{ev.VenueName}  |  {ev.CategoryName}\n{ev.StartTime:ddd dd MMM yyyy, h:mm tt}";
        _pill.SetStatus(ev.Status, CompanyFormKit.EventStatusColors(ev.Status));
        _pill.Visible = true;
        _editingId = 0;
        LoadTiers();
    }

    // ---------- ticket types ----------
    private void LoadTiers()
    {
        var ev = _event;
        if (ev == null) return;
        if (!TryRun(() =>
        {
            _tiers = Repo.GetTiers(ev.EventID);
            (_venueCapacity, _allocated) = Repo.GetCapacityInfo(ev.EventID);
        })) return;

        BindGrid();
        if (_editingId == 0) NewTier(force: true);
        else UpdateAllocation();
    }

    private void BindGrid()
    {
        _binding = true;
        try
        {
            _grid.DataSource = _tiers;
            _grid.ClearSelection();
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.DataBoundItem is TierItem tier && tier.TicketTypeID == _editingId)
                {
                    row.Selected = true;
                    break;
                }
            }
        }
        finally
        {
            _binding = false;
        }
        _lblEmpty.Visible = _tiers.Count == 0;
        _lblEmpty.Text = "No ticket types yet.\nStart with General, then add Standard and VIP.";
    }

    private void OnRowSelected()
    {
        if (_binding || _grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].DataBoundItem is not TierItem tier) return;
        if (tier.TicketTypeID == _editingId) return;

        if (!ConfirmDiscard())
        {
            BeginInvoke(new Action(BindGrid));      // put the selection back (after this click finishes)
            return;
        }

        Populate(() =>
        {
            _editingId = tier.TicketTypeID;
            _fTier.Input.Items.Clear();
            _fTier.Input.Items.Add(tier.TierName);   // the type of an existing ticket type cannot change
            _fTier.Input.SelectedIndex = 0;
            _fPrice.Input.Value = tier.Price;
            _fSeats.Input.Value = tier.Capacity;
            _fDays.Input.Value = tier.RefundWindowDays;
            _fLate.Input.Value = tier.LateRefundPercent;
        });
        ClearErrors();
        foreach (var field in Inputs) field.Enabled = true;
        _fTier.Enabled = false;
        _btnSave.Enabled = true;
        _btnDelete.Visible = tier.Sold == 0;
        _lblMode.Text = $"Edit {tier.TierName} tickets";
        UpdateAllocation();
        UpdatePreview();
    }

    private void NewTier(bool force = false)
    {
        if (!force && !ConfirmDiscard()) return;

        var free = PortalRules.TierNames.Where(n => _tiers.All(t => t.TierName != n)).ToList();
        Populate(() =>
        {
            _editingId = 0;
            _fTier.Input.Items.Clear();
            _fTier.Input.Items.Add(TierPrompt);
            foreach (var name in free) _fTier.Input.Items.Add(name);
            _fTier.Input.SelectedIndex = free.Count == 1 ? 1 : 0;   // one type left: pick it for the user
            _fPrice.Input.Clear();
            _fSeats.Input.Clear();
            _fDays.Input.Value = 7;
            _fLate.Input.Value = 50;
        });
        ClearErrors();

        bool anyFree = free.Count > 0;
        foreach (var field in Inputs) field.Enabled = anyFree;
        _btnSave.Enabled = anyFree;
        _btnDelete.Visible = false;
        _lblMode.Text = anyFree ? "Add a ticket type" : "All three types are set up";
        _binding = true;
        _grid.ClearSelection();
        _binding = false;
        UpdateAllocation();
        UpdatePreview();
        if (anyFree) _fTier.FocusInput();
    }

    private string SelectedTier()
    {
        if (_fTier.Input.SelectedItem is not string name) return "";
        return PortalRules.TierNames.Contains(name) ? name : "";
    }

    private TierItem ReadForm() => new()
    {
        TicketTypeID = _editingId,
        EventID = _event?.EventID ?? 0,
        TierName = SelectedTier(),
        Price = _fPrice.Input.Value,
        Capacity = _fSeats.Input.IntValue,
        RefundWindowDays = _fDays.Input.IntValue,
        LateRefundPercent = _fLate.Input.IntValue,
        Sold = _tiers.FirstOrDefault(t => t.TicketTypeID == _editingId)?.Sold ?? 0
    };

    private void SaveTier()
    {
        if (_event == null || !_btnSave.Enabled) return;

        var tier = ReadForm();
        if (!ShowErrors(tier.Validate())) return;

        string? warning = PriceOrderWarning(tier);
        if (warning != null && !Theme.Confirm(this, warning + "\n\nSave anyway?", "Check the price")) return;
        if (tier.Price == 0 && !Theme.Confirm(this, "The price is 0, so these tickets will be free. Continue?", "Free tickets")) return;

        bool wasNew = tier.IsNew;
        int id = 0;
        if (!TryRun(() => id = Repo.SaveTier(tier))) return;

        ResetDirty();
        _editingId = wasNew ? 0 : id;      // after adding, go back to a blank form so the next type is quick to add
        LoadTiers();
        Toast(wasNew ? $"{tier.TierName} tickets added." : $"{tier.TierName} tickets updated.");
    }

    private void DeleteTier()
    {
        if (_editingId == 0 || !_btnDelete.Visible) return;
        if (!Theme.Confirm(this, "Delete this ticket type? This cannot be undone.", "Delete ticket type")) return;
        if (!TryRun(() => Repo.DeleteTier(_editingId))) return;

        ResetDirty();
        _editingId = 0;
        LoadTiers();
        Toast("Ticket type deleted.");
    }

    /// <summary>Warns when a more premium type is priced below a cheaper one (e.g. VIP cheaper than General).</summary>
    private string? PriceOrderWarning(TierItem tier)
    {
        foreach (var other in _tiers.Where(t => t.TicketTypeID != tier.TicketTypeID))
        {
            int mine = PortalRules.TierRank(tier.TierName);
            int theirs = PortalRules.TierRank(other.TierName);
            if (mine < theirs && tier.Price < other.Price)
                return $"{tier.TierName} ({Theme.Pkr(tier.Price)}) costs less than {other.TierName} ({Theme.Pkr(other.Price)}).";
            if (mine > theirs && tier.Price > other.Price)
                return $"{tier.TierName} ({Theme.Pkr(tier.Price)}) costs more than {other.TierName} ({Theme.Pkr(other.Price)}).";
        }
        return null;
    }

    // ---------- live feedback ----------
    /// <summary>Shows how many venue seats are given out, including the seats typed in the form but not saved yet.</summary>
    private void UpdateAllocation()
    {
        if (_event == null) return;

        int old = _tiers.FirstOrDefault(t => t.TicketTypeID == _editingId)?.Capacity ?? 0;
        int projected = _allocated - old + _fSeats.Input.IntValue;
        int free = _venueCapacity - projected;
        bool over = free < 0;

        _lblAlloc.Text = $"{projected:N0} of {_venueCapacity:N0} seats planned";
        _lblAllocSub.Text = over ? $"{-free:N0} seats over the venue capacity" : $"{free:N0} seats still free";
        _lblAllocSub.ForeColor = over ? Theme.Red : Theme.Muted;
        _allocFill.FillColor = over ? Theme.Red : Theme.Amber;
        double ratio = _venueCapacity <= 0 ? 0 : Math.Min(1.0, projected / (double)_venueCapacity);
        _allocFill.Width = (int)(_allocTrack.Width * ratio);
        _allocFill.Visible = _allocFill.Width >= 4;
    }

    /// <summary>Refund rule, commission and what the company receives, for the values typed so far.</summary>
    private void UpdatePreview()
    {
        decimal price = _fPrice.Input.Value;
        int seats = _fSeats.Input.IntValue;
        int days = _fDays.Input.IntValue;
        int late = _fLate.Input.IntValue;
        string tier = SelectedTier();

        // refund rule
        string policy = "Platform refund policy: full refund 72 hours or more before the event, 50% from 72 to 24 hours before, no cancellation in the last 24 hours.";
        if (price > 0)
            policy += $" Example: a {Theme.Pkr(price)} ticket returns {Theme.Pkr(price / 2m)} in the 50% window.";
        _lblPolicy.Text = policy;

        // commission
        decimal percent = _event != null ? Repo.CommissionForCategory(_event.CategoryID)
                        : tier.Length > 0 && _rates.TryGetValue(tier, out var rate) ? rate : 0m;
        if (tier.Length == 0 || price <= 0)
        {
            _lblCommission.Text = "Choose a type and a price to see what you receive.";
        }
        else
        {
            decimal fee = Math.Round(price * percent / 100m, 2);
            _lblCommission.Text = $"Platform commission {percent:0.##}% ({Theme.Pkr(fee)}). You receive {Theme.Pkr(price - fee)} per ticket.";
        }

        decimal gross = price * seats;
        decimal net = gross - Math.Round(gross * percent / 100m, 2);
        _lblRevenue.Text = seats > 0 && price > 0 ? $"If sold out: {Theme.Pkr(gross)}   |   you receive {Theme.Pkr(net)}" : "";

        // what customers really pay at checkout (the same rule BookingForm uses)
        if (tier.Length == 0 || price <= 0)
        {
            _lblPricing.Text = "";
            return;
        }
        try
        {
            decimal single = PriceCalculator.UnitPrice(tier, price, 1);
            decimal bulk = PriceCalculator.UnitPrice(tier, price, 5);
            _lblPricing.Text = $"At checkout customers pay {Theme.Pkr(single)} each for 1 ticket and {Theme.Pkr(bulk)} each for 5 or more.";
        }
        catch (Exception)
        {
            _lblPricing.Text = "";
        }
    }
}