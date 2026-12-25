using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Module 4: the event planner. Pick an event on the left, or create a new one.
/// Details = what/where/when. Plan &amp; money = seats, tickets, commission and a readiness checklist.
/// History = every reschedule with its reason. Reschedule opens an inline panel (no extra window).
/// </summary>
public class EventForm : CompanyScreenForm
{
    private const string AllStatuses = "All statuses";
    private const int TabDetails = 0, TabPlan = 1, TabHistory = 2;

    private readonly int _companyId;
    private readonly DataGridView _grid = new();
    private readonly DataGridView _tierGrid = new();
    private readonly DataGridView _historyGrid = new();
    private readonly TextBox _txtSearch = new();
    private readonly ComboBox _cboFilter = new();
    private readonly Label[] _checks = new Label[4];

    // list
    private Label _lblCount = null!;
    private Label _lblEmpty = null!;

    // main area
    private Panel _main = null!;
    private Panel _paneDetails = null!;
    private Panel _panePlan = null!;
    private Panel _paneHistory = null!;
    private SegmentedTabs _tabs = null!;
    private StatusPill _pill = null!;
    private FormField<TextBox> _fTitle = null!;
    private FormField<TextBox> _fDesc = null!;
    private FormField<ComboBox> _fCategory = null!;
    private FormField<ComboBox> _fVenue = null!;
    private FormField<DateTimePicker> _fDate = null!;
    private FormField<ComboBox> _fStart = null!;
    private FormField<ComboBox> _fEnd = null!;
    private Label _lblChars = null!;
    private Label _statSeats = null!;
    private Label _statSeatsSub = null!;
    private Label _statGross = null!;
    private Label _statNet = null!;
    private Label _planEmpty = null!;
    private Label _historyEmpty = null!;
    private RoundedButton _btnSave = null!;
    private RoundedButton _btnReschedule = null!;
    private RoundedButton _btnAdvance = null!;
    private RoundedButton _btnCancelEvent = null!;

    // reschedule panel
    private Panel _resched = null!;
    private FormField<DateTimePicker> _rDate = null!;
    private FormField<ComboBox> _rStart = null!;
    private FormField<ComboBox> _rEnd = null!;
    private FormField<ComboBox> _rVenue = null!;
    private FormField<TextBox> _rReason = null!;
    private Label _lblCurrent = null!;

    private CompanyRecord? _company;
    private EventItem? _current;
    private List<EventItem> _all = new();
    private int _editingId;          // 0 = creating a new event
    private int _venueCount;
    private bool _binding;
    private bool _syncing;
    private TimeSpan _duration = TimeSpan.FromHours(3);

    public EventForm(int companyId, ICompanyPortalRepository? repo = null)
        : base("Events", "Home  /  Company  /  Events", "Your events", new Size(1200, 600), repo ?? CompanyPortal.Repository(companyId))
    {
        _companyId = companyId;
        BuildUi();
        ResumeLayout(false);
        Shown += (_, _) => LoadAll();
    }

    private IEnumerable<IFormField> Inputs => new IFormField[] { _fTitle, _fDesc, _fCategory, _fVenue, _fDate, _fStart, _fEnd };

    // =====================================================================================
    //  layout
    // =====================================================================================
    private void BuildUi()
    {
        BuildList();

        var card = Theme.Card(604, 118, 568, 462);
        BuildMain(card);
        BuildReschedule(card);
        Controls.Add(card);
    }

    private void BuildList()
    {
        var list = Theme.Card(28, 118, 560, 462);

        _txtSearch.PlaceholderText = "Search title or venue";
        _txtSearch.TextChanged += (_, _) => ApplyFilter();
        list.Controls.Add(CompanyFormKit.Inset(_txtSearch, 16, 14, 250));

        _cboFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboFilter.Items.Add(AllStatuses);
        _cboFilter.Items.AddRange(PortalRules.EventStatuses);
        _cboFilter.SelectedIndex = 0;
        _cboFilter.SelectedIndexChanged += (_, _) => ApplyFilter();
        list.Controls.Add(CompanyFormKit.Inset(_cboFilter, 274, 14, 150));

        _lblCount = Theme.MakeLabel("", Theme.Small, Theme.Muted, 436, 23);
        list.Controls.Add(_lblCount);

        Theme.StyleGrid(_grid);
        Theme.AddColumn(_grid, "Event", nameof(EventItem.Title), 30);
        Theme.AddColumn(_grid, "Venue", nameof(EventItem.VenueName), 20);
        Theme.AddColumn(_grid, "Starts", nameof(EventItem.StartTime), 22, "dd MMM, h:mm tt");
        CompanyFormKit.AddNumberColumn(_grid, "Sold", nameof(EventItem.TicketsSold), 10);
        Theme.AddColumn(_grid, "Status", nameof(EventItem.Status), 18, null, true);
        CompanyFormKit.HighlightRescheduled(_grid);
        _grid.SetBounds(16, 60, 528, 386);
        _grid.SelectionChanged += (_, _) => OnRowSelected();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) _fTitle.FocusInput(); };
        list.Controls.Add(_grid);
        _lblEmpty = CompanyFormKit.AttachEmptyState(_grid);
        Controls.Add(list);
    }

    private static Panel NewPane() => new() { Bounds = new Rectangle(10, 50, 528, 336), BackColor = Color.White };

    private void BuildMain(RoundedPanel card)
    {
        _main = new Panel { Bounds = new Rectangle(10, 10, 548, 442), BackColor = Color.White };
        card.Controls.Add(_main);

        _tabs = new SegmentedTabs { Bounds = new Rectangle(10, 4, 372, 38) };
        _tabs.SetItems("Details", "Plan and money", "History");
        _tabs.SelectedIndexChanged += (_, _) => ShowTab();
        _main.Controls.Add(_tabs);

        _pill = new StatusPill { Location = new Point(430, 10), Visible = false };
        _main.Controls.Add(_pill);

        _paneDetails = NewPane();
        _panePlan = NewPane();
        _paneHistory = NewPane();
        _main.Controls.Add(_paneDetails);
        _main.Controls.Add(_panePlan);
        _main.Controls.Add(_paneHistory);
        BuildDetailsPane();
        BuildPlanPane();
        BuildHistoryPane();

        // action bar
        _btnSave = Theme.MakeButton("Create event", ButtonKind.Primary, 10, 392, 122);
        _btnSave.Click += (_, _) => SaveEvent();
        var btnNew = Theme.MakeButton("New", ButtonKind.Light, 140, 392, 56);
        btnNew.Click += (_, _) => NewEvent();
        _btnReschedule = Theme.MakeButton("Reschedule", ButtonKind.Light, 204, 392, 108);
        _btnReschedule.Click += (_, _) => OpenReschedule();
        _btnAdvance = Theme.MakeButton("Start event", ButtonKind.Dark, 320, 392, 104);
        _btnAdvance.Click += (_, _) => AdvanceStatus();
        _btnCancelEvent = Theme.MakeButton("Cancel event", ButtonKind.Danger, 432, 392, 106);
        _btnCancelEvent.Click += (_, _) => CancelEvent();
        _main.Controls.Add(_btnSave);
        _main.Controls.Add(btnNew);
        _main.Controls.Add(_btnReschedule);
        _main.Controls.Add(_btnAdvance);
        _main.Controls.Add(_btnCancelEvent);

        _paneDetails.BringToFront();
        ShowTab();
    }

    private void BuildDetailsPane()
    {
        _fTitle = AddField(_paneDetails, nameof(EventItem.Title), "Title",
            new TextBox { MaxLength = 150, PlaceholderText = "e.g. Spring Music Night" }, 0, 0, 528);
        _fCategory = AddField(_paneDetails, nameof(EventItem.CategoryID), "Category",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 0, 72, 254);
        _fVenue = AddField(_paneDetails, nameof(EventItem.VenueID), "Venue",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 274, 72, 254);
        _fDate = AddField(_paneDetails, nameof(EventItem.StartTime), "Date", CompanyFormKit.DatePicker(), 0, 144, 162);
        _fStart = AddField(_paneDetails, "StartClock", "Starts",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 183, 144, 162);
        _fEnd = AddField(_paneDetails, nameof(EventItem.EndTime), "Ends",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 366, 144, 162);
        CompanyFormKit.FillTimes(_fStart.Input);
        CompanyFormKit.FillTimes(_fEnd.Input);
        _fDesc = AddField(_paneDetails, nameof(EventItem.Description), "Description",
            new TextBox { Multiline = true, MaxLength = PortalRules.MaxDescription, ScrollBars = ScrollBars.Vertical },
            0, 216, 528, optional: true, inputHeight: 56);

        _lblChars = Theme.MakeLabel($"0 / {PortalRules.MaxDescription}", Theme.Small, Theme.Muted, 466, 219);
        _paneDetails.Controls.Add(_lblChars);
        _lblChars.BringToFront();
        _fDesc.Input.TextChanged += (_, _) => _lblChars.Text = $"{_fDesc.Input.TextLength} / {PortalRules.MaxDescription}";

        // the end time follows the start time (same duration) until the user changes the end itself
        _fStart.Input.SelectedIndexChanged += (_, _) => OnStartChanged();
        _fEnd.Input.SelectedIndexChanged += (_, _) => OnEndChanged();
    }

    private void BuildPlanPane()
    {
        var summary = Theme.Card(0, 0, 528, 88, Theme.Navy, 18);
        (_statSeats, _statSeatsSub) = AddStat(summary, 20, "Seats planned");
        (_statGross, var grossSub) = AddStat(summary, 196, "If sold out");
        (_statNet, var netSub) = AddStat(summary, 372, "You receive");
        grossSub.Text = "gross sales";
        netSub.Text = "after commission";
        _panePlan.Controls.Add(summary);

        Theme.StyleGrid(_tierGrid);
        Theme.AddColumn(_tierGrid, "Type", nameof(TierItem.TierName), 18);
        CompanyFormKit.AddNumberColumn(_tierGrid, "Price", nameof(TierItem.Price), 20);
        CompanyFormKit.AddNumberColumn(_tierGrid, "Seats", nameof(TierItem.Capacity), 16);
        CompanyFormKit.AddNumberColumn(_tierGrid, "You get", nameof(TierItem.NetPerTicket), 20);
        Theme.AddColumn(_tierGrid, "Refund", nameof(TierItem.RefundShort), 26);
        _tierGrid.SetBounds(0, 100, 528, 156);
        _panePlan.Controls.Add(_tierGrid);

        for (int i = 0; i < _checks.Length; i++)
        {
            _checks[i] = Theme.MakeLabel("", Theme.Small, Theme.Muted, (i % 2) * 176, 268 + (i / 2) * 26);
            _panePlan.Controls.Add(_checks[i]);
        }

        var btnTickets = Theme.MakeButton("Edit ticket types", ButtonKind.Dark, 372, 266, 156, 40);
        btnTickets.Click += (_, _) => OpenTickets(_editingId);
        _panePlan.Controls.Add(btnTickets);

        _planEmpty = new Label
        {
            Bounds = new Rectangle(0, 0, 528, 336),
            BackColor = Color.White,
            ForeColor = Theme.Muted,
            Font = Theme.Body,
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "Create the event first.\nThen plan its seats, prices and refunds here."
        };
        _panePlan.Controls.Add(_planEmpty);
        _planEmpty.BringToFront();
    }

    /// <summary>One big number with a caption above and a small line below, on the navy summary card.</summary>
    private static (Label Value, Label Sub) AddStat(Control card, int x, string caption)
    {
        card.Controls.Add(Theme.MakeLabel(caption, Theme.Small, Theme.Amber, x, 10));
        var value = Theme.MakeLabel("-", Theme.Title, Color.White, x - 2, 30);
        card.Controls.Add(value);
        var sub = Theme.MakeLabel("", Theme.Small, Theme.OnNavy, x, 62);
        card.Controls.Add(sub);
        return (value, sub);
    }

    private void BuildHistoryPane()
    {
        Theme.StyleGrid(_historyGrid);
        Theme.AddColumn(_historyGrid, "Changed", nameof(EventChange.ChangedAt), 22, "dd MMM, h:mm tt");
        Theme.AddColumn(_historyGrid, "What changed", nameof(EventChange.Summary), 46);
        Theme.AddColumn(_historyGrid, "Reason", nameof(EventChange.Reason), 32);
        _historyGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _historyGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _historyGrid.SetBounds(0, 0, 528, 336);
        _paneHistory.Controls.Add(_historyGrid);
        _historyEmpty = CompanyFormKit.AttachEmptyState(_historyGrid);
    }

    private void BuildReschedule(RoundedPanel card)
    {
        _resched = new Panel { Bounds = new Rectangle(10, 10, 548, 442), BackColor = Color.White, Visible = false };
        card.Controls.Add(_resched);

        _resched.Controls.Add(Theme.MakeLabel("Reschedule event", Theme.Title, Theme.Navy, 10, 0));
        CompanyFormKit.Banner(_resched,
            $"Customers keep their tickets. For 48 hours after you reschedule, they can ask for a full refund.",
            Theme.AmberSoft, Theme.AmberText, 10, 38, 528, 56);

        _rDate = AddField(_resched, RescheduleFields.Date, "New date", CompanyFormKit.DatePicker(), 10, 102, 162);
        _rStart = AddField(_resched, RescheduleFields.Start, "Starts",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 193, 102, 162);
        _rEnd = AddField(_resched, RescheduleFields.End, "Ends",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 376, 102, 162);
        CompanyFormKit.FillTimes(_rStart.Input);
        CompanyFormKit.FillTimes(_rEnd.Input);
        _rVenue = AddField(_resched, RescheduleFields.Venue, "Venue",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 10, 174, 528);
        _rReason = AddField(_resched, RescheduleFields.Reason, "Reason (customers will see this)",
            new TextBox { Multiline = true, MaxLength = 200, ScrollBars = ScrollBars.Vertical }, 10, 246, 528, inputHeight: 44);

        _lblCurrent = Theme.MakeLabel("", Theme.Small, Theme.Muted, 12, 350);
        _resched.Controls.Add(_lblCurrent);

        var confirm = Theme.MakeButton("Confirm reschedule", ButtonKind.Primary, 10, 380, 210, 44);
        confirm.Click += (_, _) => ConfirmReschedule();
        var back = Theme.MakeButton("Back", ButtonKind.Light, 228, 380, 110, 44);
        back.Click += (_, _) => { CloseReschedule(); if (_current != null) Fill(_current); };
        _resched.Controls.Add(confirm);
        _resched.Controls.Add(back);
    }

    // =====================================================================================
    //  keyboard hooks
    // =====================================================================================
    protected override void OnSaveRequested()
    {
        if (_resched.Visible) ConfirmReschedule();
        else SaveEvent();
    }

    protected override void OnNewRequested()
    {
        if (!_resched.Visible) NewEvent();
    }

    protected override bool OnEscapePressed()
    {
        if (!_resched.Visible) return false;
        CloseReschedule();
        if (_current != null) Fill(_current);
        return true;
    }

    // =====================================================================================
    //  loading
    // =====================================================================================
    private void LoadAll()
    {
        if (!TryRun(() =>
        {
            _company = Repo.GetCompany(_companyId);
            BindCombos();
            _all = Repo.GetEvents(_companyId);
        })) return;

        if (_company is { CanCreateEvents: false })
        {
            var (back, fore) = CompanyFormKit.CompanyStatusColors(_company.Status);
            CompanyFormKit.Banner(this,
                $"Your company is {_company.Status}. You can browse, but new events unlock once an admin approves it.",
                back, fore, 330, 30, 440, 56);
        }

        ApplyFilter();
        NewEvent(force: true);
    }

    private void BindCombos()
    {
        var categories = new List<CategoryItem> { new() { CategoryID = 0, CategoryName = "Select a category" } };
        categories.AddRange(Repo.GetCategories());
        if (categories.Count == 1)
            MessageBox.Show("No event categories were found in the database.\nRun SSMS_only/15_Fix_Categories.sql once, then reopen this screen.",
                            "Categories", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Bind(_fCategory.Input, categories, nameof(CategoryItem.CategoryName), nameof(CategoryItem.CategoryID));

        var venues = Repo.GetVenues(_companyId);
        _venueCount = venues.Count;
        var choices = new List<VenueItem> { new() { VenueID = 0, VenueName = "Select a venue" } };
        choices.AddRange(venues);
        Bind(_fVenue.Input, choices, nameof(VenueItem.VenueName), nameof(VenueItem.VenueID));
        // a separate list: two combo boxes on the same list would change selection together
        Bind(_rVenue.Input, new List<VenueItem>(venues), nameof(VenueItem.VenueName), nameof(VenueItem.VenueID));
    }

    private static void Bind(ComboBox box, object source, string display, string value)
    {
        // make sure the drop-down list always opens, with enough rows, on every screen size / DPI
        box.DropDownStyle = ComboBoxStyle.DropDownList;
        box.FlatStyle = FlatStyle.Standard;
        box.IntegralHeight = false;
        box.MaxDropDownItems = 8;
        box.DropDownHeight = 240;
        box.DisplayMember = display;
        box.ValueMember = value;
        box.DataSource = source;
    }

    private void LoadEvents()
    {
        if (!TryRun(() => _all = Repo.GetEvents(_companyId))) return;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string query = _txtSearch.Text.Trim();
        string? status = _cboFilter.SelectedIndex > 0 ? _cboFilter.SelectedItem as string : null;
        var shown = _all.Where(e => (status == null || e.Status == status)
                                    && (query.Length == 0
                                        || e.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                                        || e.VenueName.Contains(query, StringComparison.OrdinalIgnoreCase))).ToList();

        _binding = true;
        try
        {
            _grid.DataSource = shown;
            _grid.ClearSelection();
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.DataBoundItem is EventItem ev && ev.EventID == _editingId)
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

        _lblCount.Text = _all.Count == 0 ? "" : $"Showing {shown.Count} of {_all.Count}";
        _lblEmpty.Visible = shown.Count == 0;
        _lblEmpty.Text = _all.Count == 0
            ? "No events yet.\nCreate your first one on the right."
            : "No event matches your search.";
    }

    private void OnRowSelected()
    {
        if (_binding || _grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].DataBoundItem is not EventItem ev) return;
        if (ev.EventID == _editingId) return;

        if (!ConfirmDiscard())
        {
            BeginInvoke(new Action(ApplyFilter));   // put the selection back (after this click finishes)
            return;
        }
        if (_resched.Visible) CloseReschedule();
        Fill(ev);
    }

    private void Fill(EventItem ev)
    {
        Populate(() =>
        {
            _current = ev;
            _editingId = ev.EventID;
            _fTitle.Input.Text = ev.Title;
            _fDesc.Input.Text = ev.Description ?? "";
            _fCategory.Input.SelectedValue = ev.CategoryID;
            _fVenue.Input.SelectedValue = ev.VenueID;

            _syncing = true;
            _fDate.Input.Value = ev.StartTime.Date;
            CompanyFormKit.SetTime(_fStart.Input, ev.StartTime.TimeOfDay);
            CompanyFormKit.SetTime(_fEnd.Input, ev.EndTime.TimeOfDay);
            _syncing = false;
            _duration = ev.Duration;
        });
        ClearErrors();
        UpdateEndHint();
        ApplyMode();
    }

    /// <summary>Buttons, locking and tabs depend on whether the event is new, editable, finished or cancelled.</summary>
    private void ApplyMode()
    {
        bool isNew = _editingId == 0;
        bool locked = _current is { IsEditable: false };
        bool hasSales = _current is { TicketsSold: > 0 };
        bool canCreate = _company?.CanCreateEvents == true;

        foreach (var field in Inputs) field.Enabled = !locked;
        _fDate.Enabled = _fStart.Enabled = _fEnd.Enabled = _fVenue.Enabled = !locked && !hasSales;
        _fVenue.ShowHint(_venueCount == 0 ? "No venues yet. Add one in Venues first."
                       : hasSales && !locked ? "Tickets sold: use Reschedule to move it."
                       : null);

        _btnSave.Text = isNew ? "Create event" : "Save changes";
        _btnSave.Enabled = !locked && (!isNew || canCreate);
        _btnReschedule.Visible = !isNew && _current!.CanReschedule;
        string? next = _current == null ? null : PortalRules.NextStatus(_current.Status);
        _btnAdvance.Visible = !isNew && next != null;
        if (next != null) _btnAdvance.Text = next == "Active" ? "Start event" : "Complete";
        _btnCancelEvent.Visible = !isNew && !locked;

        _pill.Visible = !isNew && _current != null;
        if (_current != null && !isNew) _pill.SetStatus(_current.Status, CompanyFormKit.EventStatusColors(_current.Status));

        _tabs.SetEnabled(TabPlan, !isNew);
        _tabs.SetEnabled(TabHistory, !isNew);
        if (isNew && _tabs.SelectedIndex != TabDetails) _tabs.SelectedIndex = TabDetails;
        ShowTab();
    }

    // =====================================================================================
    //  tabs
    // =====================================================================================
    private void ShowTab()
    {
        _paneDetails.Visible = _tabs.SelectedIndex == TabDetails;
        _panePlan.Visible = _tabs.SelectedIndex == TabPlan;
        _paneHistory.Visible = _tabs.SelectedIndex == TabHistory;
        if (_panePlan.Visible) RefreshPlan();
        if (_paneHistory.Visible) RefreshHistory();
    }

    private void RefreshPlan()
    {
        var ev = _current;
        _planEmpty.Visible = ev == null;
        if (ev == null) return;

        List<TierItem> tiers = new();
        int venueCapacity = 0, allocated = 0;
        EventItem? clash = null;
        if (!TryRun(() =>
        {
            tiers = Repo.GetTiers(ev.EventID);
            (venueCapacity, allocated) = Repo.GetCapacityInfo(ev.EventID);
            clash = Repo.FindClash(ev);
        })) return;

        decimal gross = tiers.Sum(t => t.Price * t.Capacity);
        decimal commission = tiers.Sum(t => t.Commission * t.Capacity);
        _statSeats.Text = $"{allocated:N0} / {venueCapacity:N0}";
        _statSeatsSub.Text = "of " + ev.VenueName;
        _statGross.Text = Theme.Pkr(gross);
        _statNet.Text = Theme.Pkr(gross - commission);
        _tierGrid.DataSource = tiers;

        SetCheck(0, ev.StartTime > DateTime.Now, "Date is in the future");
        SetCheck(1, tiers.Count > 0, "Ticket types added");
        SetCheck(2, allocated > 0 && allocated <= venueCapacity, "Seats fit the venue");
        SetCheck(3, clash == null, "No venue clash");
    }

    private void SetCheck(int index, bool ok, string text)
    {
        _checks[index].Text = "\u25CF " + text;
        _checks[index].ForeColor = ok ? Theme.Green : Theme.Red;
    }

    private void RefreshHistory()
    {
        var ev = _current;
        var changes = new List<EventChange>();
        if (ev != null && !TryRun(() => changes = Repo.GetEventChanges(ev.EventID))) return;
        _historyGrid.DataSource = changes;
        _historyEmpty.Visible = changes.Count == 0;
        _historyEmpty.Text = ev == null
            ? "Create the event first."
            : "No changes yet.\nWhen you reschedule this event, the change and your reason are recorded here.";
    }

    // =====================================================================================
    //  time handling
    // =====================================================================================
    private void OnStartChanged()
    {
        if (_syncing) return;
        _syncing = true;
        try
        {
            var end = CompanyFormKit.GetTime(_fStart.Input) + _duration;
            CompanyFormKit.SetTime(_fEnd.Input, new TimeSpan(end.Ticks % TimeSpan.TicksPerDay));
        }
        finally { _syncing = false; }
        UpdateEndHint();
    }

    private void OnEndChanged()
    {
        if (_syncing) return;
        var span = CompanyFormKit.GetTime(_fEnd.Input) - CompanyFormKit.GetTime(_fStart.Input);
        if (span <= TimeSpan.Zero) span += TimeSpan.FromHours(24);
        _duration = span;
        UpdateEndHint();
    }

    private void UpdateEndHint()
        => _fEnd.ShowHint(CompanyFormKit.GetTime(_fEnd.Input) <= CompanyFormKit.GetTime(_fStart.Input) ? "Ends the next day" : null);

    // =====================================================================================
    //  actions
    // =====================================================================================
    private void NewEvent(bool force = false)
    {
        if (!force && !ConfirmDiscard()) return;
        if (_resched.Visible) CloseReschedule();

        Populate(() =>
        {
            _current = null;
            _editingId = 0;
            _fTitle.Input.Clear();
            _fDesc.Input.Clear();
            _fCategory.Input.SelectedIndex = 0;
            _fVenue.Input.SelectedIndex = 0;

            _syncing = true;
            _fDate.Input.Value = DateTime.Today.AddDays(1);
            CompanyFormKit.SetTime(_fStart.Input, TimeSpan.FromHours(18));
            CompanyFormKit.SetTime(_fEnd.Input, TimeSpan.FromHours(21));
            _syncing = false;
            _duration = TimeSpan.FromHours(3);
        });
        ClearErrors();
        UpdateEndHint();
        _tabs.SelectedIndex = TabDetails;
        ApplyMode();
        _binding = true;
        _grid.ClearSelection();
        _binding = false;
        _fTitle.FocusInput();
    }

    private EventItem ReadForm()
    {
        var date = _fDate.Input.Value.Date;
        var start = date + CompanyFormKit.GetTime(_fStart.Input);
        var end = date + CompanyFormKit.GetTime(_fEnd.Input);
        if (end <= start) end = end.AddDays(1);        // an event that ends after midnight

        string description = _fDesc.Input.Text.Trim();
        return new EventItem
        {
            EventID = _editingId,
            VenueID = (_fVenue.Input.SelectedItem as VenueItem)?.VenueID ?? 0,
            CategoryID = (_fCategory.Input.SelectedItem as CategoryItem)?.CategoryID ?? 0,
            Title = _fTitle.Input.Text.Trim(),
            Description = description.Length == 0 ? null : description,
            StartTime = start,
            EndTime = end,
            Status = _current?.Status ?? "Upcoming"
        };
    }

    private void SaveEvent()
    {
        if (_current is { IsEditable: false }) return;

        var ev = ReadForm();
        if (!ShowErrors(ev.Validate())) return;
        if (ev.IsNew && _company?.CanCreateEvents != true)
        {
            Toast("Your company must be approved first.", true);
            return;
        }

        EventItem? clash = null;
        if (!TryRun(() => clash = Repo.FindClash(ev))) return;
        if (clash != null && !Theme.Confirm(this,
                $"'{clash.Title}' is already scheduled at {clash.VenueName} on {clash.StartTime:dd MMM}, " +
                $"{clash.StartTime:h:mm tt} to {clash.EndTime:h:mm tt}.\n\nSave this event anyway?",
                "Venue already booked"))
            return;

        bool wasNew = ev.IsNew;
        int id = 0;
        if (!TryRun(() => id = Repo.SaveEvent(ev, _companyId))) return;

        ResetDirty();
        ReloadAndRefill(id);
        Toast(wasNew ? "Event created." : "Event updated.");

        if (wasNew && Theme.Confirm(this, "Set up the ticket types (prices, seats and refunds) now?", "Next step"))
            OpenTickets(id);
    }

    private void AdvanceStatus()
    {
        var ev = _current;
        string? next = ev == null ? null : PortalRules.NextStatus(ev.Status);
        if (ev == null || next == null) return;
        if (!Theme.Confirm(this, $"Mark '{ev.Title}' as {next}? This cannot be undone.", "Change status")) return;

        if (!TryRun(() => Repo.ChangeStatus(ev.EventID, next))) return;
        ReloadAndRefill(ev.EventID);
        Toast($"Event is now {next}.");
    }

    private void CancelEvent()
    {
        var ev = _current;
        if (ev == null) return;
        string sold = ev.TicketsSold == 0
            ? "No tickets are sold yet."
            : $"{ev.TicketsSold:N0} sold tickets will be cancelled and a full refund request created for each customer.";
        if (!Theme.Confirm(this, $"Cancel '{ev.Title}'?\n\n{sold}\nA cancelled event cannot be changed again.", "Cancel event")) return;

        if (!TryRun(() => Repo.CancelEvent(ev.EventID))) return;
        ReloadAndRefill(ev.EventID);
        Toast("Event cancelled. Refunds created.");
    }

    private void OpenTickets(int eventId)
    {
        if (eventId == 0) return;
        using (var form = new TicketTypeForm(_companyId, eventId, Repo))
        {
            form.ShowDialog(this);
        }
        ReloadAndRefill(eventId);
    }

    /// <summary>Reloads the list from storage and shows the given event in the form again.</summary>
    private void ReloadAndRefill(int eventId)
    {
        _editingId = eventId;
        _txtSearch.Clear();
        _cboFilter.SelectedIndex = 0;
        LoadEvents();
        var ev = _all.FirstOrDefault(e => e.EventID == eventId);
        if (ev != null) Fill(ev);
    }

    // =====================================================================================
    //  reschedule
    // =====================================================================================
    private void OpenReschedule()
    {
        var ev = _current;
        if (ev == null || !ev.CanReschedule) return;
        if (!ConfirmDiscard()) return;

        Populate(() =>
        {
            _rDate.Input.Value = ev.StartTime.Date > DateTime.Today ? ev.StartTime.Date : DateTime.Today.AddDays(1);
            CompanyFormKit.SetTime(_rStart.Input, ev.StartTime.TimeOfDay);
            CompanyFormKit.SetTime(_rEnd.Input, ev.EndTime.TimeOfDay);
            _rVenue.Input.SelectedValue = ev.VenueID;
            _rReason.Input.Clear();
        });
        ClearErrors();
        _lblCurrent.Text = $"Now: {ev.StartTime:ddd dd MMM, h:mm tt} to {ev.EndTime:h:mm tt} at {ev.VenueName}";
        _main.Visible = false;
        _resched.Visible = true;
        _rDate.FocusInput();
    }

    private void CloseReschedule()
    {
        _resched.Visible = false;
        _main.Visible = true;
        ClearErrors();
    }

    private void ConfirmReschedule()
    {
        var ev = _current;
        if (ev == null) return;

        var date = _rDate.Input.Value.Date;
        var start = date + CompanyFormKit.GetTime(_rStart.Input);
        var end = date + CompanyFormKit.GetTime(_rEnd.Input);
        if (end <= start) end = end.AddDays(1);
        int venueId = (_rVenue.Input.SelectedItem as VenueItem)?.VenueID ?? ev.VenueID;
        string reason = _rReason.Input.Text.Trim();

        var errors = new List<FieldError>();
        if (start <= DateTime.Now) errors.Add(new FieldError(RescheduleFields.Date, "The new start must be in the future."));
        else if (start == ev.StartTime && end == ev.EndTime && venueId == ev.VenueID)
            errors.Add(new FieldError(RescheduleFields.Date, "Nothing has changed yet."));
        if (reason.Length < 5) errors.Add(new FieldError(RescheduleFields.Reason, "Tell customers why (at least 5 characters)."));
        if (!ShowErrors(errors)) return;

        var probe = new EventItem { EventID = ev.EventID, VenueID = venueId, StartTime = start, EndTime = end };
        EventItem? clash = null;
        if (!TryRun(() => clash = Repo.FindClash(probe))) return;
        if (clash != null && !Theme.Confirm(this,
                $"'{clash.Title}' is already scheduled at {clash.VenueName} at that time.\n\nReschedule anyway?",
                "Venue already booked"))
            return;

        string holders = ev.TicketsSold == 0
            ? "No tickets are sold yet."
            : $"{ev.TicketsSold:N0} ticket holders keep their tickets and can claim a full refund for 48 hours.";
        if (!Theme.Confirm(this,
                $"Move '{ev.Title}' to {start:ddd dd MMM, h:mm tt}?\n\n{holders}", "Reschedule event")) return;

        if (!TryRun(() => Repo.RescheduleEvent(ev.EventID, _companyId, start, end, venueId, reason))) return;

        ResetDirty();
        CloseReschedule();
        ReloadAndRefill(ev.EventID);
        _tabs.SelectedIndex = TabHistory;
        Toast("Event rescheduled and recorded.");
    }
}