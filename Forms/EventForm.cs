using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Module 4: create, edit and cancel the company's events.
/// Pick an event on the left to edit it, or fill the form on the right to create a new one.
/// </summary>
public class EventForm : Form
{
    private static readonly string[] Statuses = { "Upcoming", "Active", "Completed", "Cancelled" };

    private readonly int _companyId;
    private readonly CompanyPortalRepository _repo = new();

    private readonly DataGridView _grid = new();
    private readonly TextBox _txtSearch = new();
    private readonly ComboBox _cboFilter = new();
    private readonly TextBox _txtTitle = new();
    private readonly TextBox _txtDesc = new();
    private readonly ComboBox _cboCategory = new();
    private readonly ComboBox _cboVenue = new();
    private readonly ComboBox _cboStatus = new();
    private readonly DateTimePicker _dtpStartDate = CompanyFormKit.DatePicker();
    private readonly DateTimePicker _dtpStartTime = CompanyFormKit.TimePicker();
    private readonly DateTimePicker _dtpEndDate = CompanyFormKit.DatePicker();
    private readonly DateTimePicker _dtpEndTime = CompanyFormKit.TimePicker();
    private Label _lblMode = null!;
    private Label _lblCount = null!;
    private Label _lblDescCount = null!;
    private Label _lblSold = null!;
    private RoundedButton _btnSave = null!;
    private RoundedButton _btnTickets = null!;
    private RoundedButton _btnCancelEvent = null!;
    private Control[] _editable = Array.Empty<Control>();

    private CompanyRecord? _company;
    private List<EventItem> _all = new();
    private int _editingId;          // 0 = creating a new event
    private bool _loading;

    public EventForm(int companyId)
    {
        _companyId = companyId;

        SuspendLayout();
        Theme.ApplyForm(this, "Events", new Size(1180, 700));
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadAll();
    }

    private void BuildUi()
    {
        Theme.AddHeader(this, "Home  /  Company  /  Events", "Your events");

        // ---- left: list ----
        var list = Theme.Card(28, 124, 640, 540);
        _txtSearch.SetBounds(16, 16, 270, 28);
        _txtSearch.Font = Theme.Body;
        _txtSearch.PlaceholderText = "Search events";
        _txtSearch.TextChanged += (_, _) => ApplyFilter();
        list.Controls.Add(_txtSearch);

        _cboFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboFilter.Font = Theme.Body;
        _cboFilter.Items.Add("All statuses");
        _cboFilter.Items.AddRange(Statuses);
        _cboFilter.SelectedIndex = 0;
        _cboFilter.SetBounds(298, 16, 150, 28);
        _cboFilter.SelectedIndexChanged += (_, _) => ApplyFilter();
        list.Controls.Add(_cboFilter);

        _lblCount = Theme.MakeLabel("", Theme.Small, Theme.Muted, 462, 21);
        list.Controls.Add(_lblCount);

        Theme.StyleGrid(_grid);
        Theme.AddColumn(_grid, "Event", "Title", 34);
        Theme.AddColumn(_grid, "Venue", "VenueName", 24);
        Theme.AddColumn(_grid, "Starts", "StartTime", 26, "dd MMM yyyy, h:mm tt");
        Theme.AddColumn(_grid, "Status", "Status", 16, null, true);
        _grid.SetBounds(16, 60, 608, 464);
        _grid.SelectionChanged += (_, _) => OnRowSelected();
        list.Controls.Add(_grid);
        Controls.Add(list);

        // ---- right: details form ----
        var form = Theme.Card(688, 124, 464, 540);
        _lblMode = Theme.MakeLabel("Create a new event", Theme.Title, Theme.Navy, 24, 14);
        form.Controls.Add(_lblMode);

        _txtTitle.MaxLength = 150;
        _txtTitle.PlaceholderText = "e.g. Spring Music Night";
        CompanyFormKit.Field(form, "Event title *", _txtTitle, 24, 52, 416);

        _txtDesc.Multiline = true;
        _txtDesc.ScrollBars = ScrollBars.Vertical;
        _txtDesc.MaxLength = 500;
        _txtDesc.PlaceholderText = "What should customers know about this event?";
        _txtDesc.TextChanged += (_, _) => _lblDescCount.Text = $"{_txtDesc.TextLength} / 500";
        CompanyFormKit.Field(form, "Description", _txtDesc, 24, 116, 416);
        _txtDesc.Height = 64;
        _lblDescCount = Theme.MakeLabel("0 / 500", Theme.Small, Theme.Muted, 380, 120);
        form.Controls.Add(_lblDescCount);

        _cboCategory.DropDownStyle = ComboBoxStyle.DropDownList;
        CompanyFormKit.Field(form, "Category *", _cboCategory, 24, 216, 200);
        _cboVenue.DropDownStyle = ComboBoxStyle.DropDownList;
        CompanyFormKit.Field(form, "Venue *", _cboVenue, 240, 216, 200);

        CompanyFormKit.Field(form, "Start date *", _dtpStartDate, 24, 280, 200);
        CompanyFormKit.Field(form, "Start time *", _dtpStartTime, 240, 280, 200);
        CompanyFormKit.Field(form, "End date *", _dtpEndDate, 24, 344, 200);
        CompanyFormKit.Field(form, "End time *", _dtpEndTime, 240, 344, 200);

        _cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboStatus.Items.AddRange(Statuses);
        CompanyFormKit.Field(form, "Status", _cboStatus, 24, 408, 200);
        _lblSold = Theme.MakeLabel("", Theme.Small, Theme.Muted, 240, 436);
        form.Controls.Add(_lblSold);

        _btnSave = Theme.MakeButton("Save event", ButtonKind.Primary, 24, 470, 132, 42);
        _btnSave.Click += (_, _) => SaveEvent();
        var btnNew = Theme.MakeButton("New", ButtonKind.Light, 164, 470, 72, 42);
        btnNew.Click += (_, _) => NewEvent();
        _btnTickets = Theme.MakeButton("Ticket types", ButtonKind.Dark, 244, 470, 112, 42);
        _btnTickets.Click += (_, _) => OpenTickets(_editingId);
        _btnCancelEvent = Theme.MakeButton("Cancel event", ButtonKind.Danger, 364, 470, 76, 42);
        _btnCancelEvent.Text = "Cancel";
        _btnCancelEvent.Click += (_, _) => CancelEvent();
        form.Controls.Add(_btnSave);
        form.Controls.Add(btnNew);
        form.Controls.Add(_btnTickets);
        form.Controls.Add(_btnCancelEvent);
        Controls.Add(form);

        _editable = new Control[] { _txtTitle, _txtDesc, _cboCategory, _cboVenue, _cboStatus,
                                    _dtpStartDate, _dtpStartTime, _dtpEndDate, _dtpEndTime };
    }

    // ---------- loading ----------
    private void LoadAll()
    {
        try
        {
            _company = _repo.GetCompany(_companyId);
            if (_company != null && _company.Status != "Approved")
            {
                var (back, fore) = CompanyFormKit.CompanyStatusColors(_company.Status);
                CompanyFormKit.Banner(this,
                    $"Your company is {_company.Status}. You can look at events, but new events can only be created once an admin approves it.",
                    back, fore, 560, 30, 592, 58);
            }

            _cboCategory.DataSource = _repo.GetCategories();
            _cboCategory.DisplayMember = nameof(CategoryItem.CategoryName);
            _cboCategory.ValueMember = nameof(CategoryItem.CategoryID);

            _cboVenue.DataSource = _repo.GetVenues(_companyId);
            _cboVenue.DisplayMember = nameof(VenueItem.VenueName);
            _cboVenue.ValueMember = nameof(VenueItem.VenueID);

            LoadEvents();
            NewEvent();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void LoadEvents()
    {
        _all = _repo.GetEvents(_companyId);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string q = _txtSearch.Text.Trim();
        string? status = _cboFilter.SelectedIndex > 0 ? _cboFilter.SelectedItem as string : null;

        var shown = _all.Where(e => (q.Length == 0 || e.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                                                    || e.VenueName.Contains(q, StringComparison.OrdinalIgnoreCase))
                                    && (status == null || e.Status == status)).ToList();

        _loading = true;
        _grid.DataSource = shown;
        _grid.ClearSelection();
        foreach (DataGridViewRow row in _grid.Rows)
            if (row.DataBoundItem is EventItem ev && ev.EventID == _editingId) { row.Selected = true; break; }
        _loading = false;

        _lblCount.Text = _all.Count == 0 ? "No events yet." : $"{shown.Count} of {_all.Count}";
    }

    private void OnRowSelected()
    {
        if (_loading || _grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].DataBoundItem is not EventItem ev) return;
        Fill(ev);
    }

    private void Fill(EventItem ev)
    {
        _editingId = ev.EventID;
        bool cancelled = ev.Status == "Cancelled";
        _lblMode.Text = cancelled ? "Cancelled event (read only)" : "Edit event";

        _txtTitle.Text = ev.Title;
        _txtDesc.Text = ev.Description ?? "";
        _cboCategory.SelectedValue = ev.CategoryID;
        _cboVenue.SelectedValue = ev.VenueID;
        _dtpStartDate.Value = ev.StartTime.Date;
        _dtpStartTime.Value = ev.StartTime;
        _dtpEndDate.Value = ev.EndTime.Date;
        _dtpEndTime.Value = ev.EndTime;
        _cboStatus.SelectedItem = ev.Status;
        _lblSold.Text = $"{ev.TicketsSold:N0} tickets sold";

        SetMode(isNew: false, cancelled);
    }

    private void SetMode(bool isNew, bool cancelled)
    {
        foreach (var c in _editable) c.Enabled = !cancelled;
        _cboStatus.Enabled = !isNew && !cancelled;          // a new event always starts as Upcoming
        bool canCreate = _company?.Status == "Approved";
        _btnSave.Enabled = !cancelled && (!isNew || canCreate);
        _btnTickets.Enabled = !isNew;
        _btnCancelEvent.Enabled = !isNew && !cancelled && _cboStatus.SelectedItem as string != "Completed";
    }

    // ---------- actions ----------
    private void NewEvent()
    {
        _editingId = 0;
        _lblMode.Text = "Create a new event";
        _txtTitle.Clear();
        _txtDesc.Clear();
        _cboCategory.SelectedIndex = -1;
        _cboVenue.SelectedIndex = -1;
        var start = DateTime.Today.AddDays(1).AddHours(18);
        _dtpStartDate.Value = start.Date;
        _dtpStartTime.Value = start;
        _dtpEndDate.Value = start.Date;
        _dtpEndTime.Value = start.AddHours(3);
        _cboStatus.SelectedItem = "Upcoming";
        _lblSold.Text = "";
        _grid.ClearSelection();
        SetMode(isNew: true, cancelled: false);
        _txtTitle.Focus();
    }

    private void SaveEvent()
    {
        if (_editingId == 0 && _company?.Status != "Approved")
        { Theme.ShowError(this, "Only an approved company can create events. Please wait for admin approval."); return; }

        string title = _txtTitle.Text.Trim();
        if (title.Length < 3)
        { CompanyFormKit.Fail(this, _txtTitle, "Please enter an event title (at least 3 characters)."); return; }
        if (_cboCategory.SelectedItem is not CategoryItem category)
        { CompanyFormKit.Fail(this, _cboCategory, "Choose a category."); return; }
        if (_cboVenue.SelectedItem is not VenueItem venue)
        { CompanyFormKit.Fail(this, _cboVenue, "Choose a venue. If the list is empty, add a venue first from the Venues screen."); return; }

        var start = _dtpStartDate.Value.Date + _dtpStartTime.Value.TimeOfDay;
        var end = _dtpEndDate.Value.Date + _dtpEndTime.Value.TimeOfDay;
        if (end <= start)
        { CompanyFormKit.Fail(this, _dtpEndDate, "The event must end after it starts."); return; }
        if (_editingId == 0 && start < DateTime.Now)
        { CompanyFormKit.Fail(this, _dtpStartDate, "A new event must start in the future."); return; }

        string status = _cboStatus.SelectedItem as string ?? "Upcoming";
        if (status == "Cancelled")
        { Theme.ShowError(this, "To cancel an event, use the Cancel button. It also arranges refunds for customers."); return; }

        bool isNew = _editingId == 0;
        try
        {
            int id = _repo.SaveEvent(new EventItem
            {
                EventID = _editingId,
                VenueID = venue.VenueID,
                CategoryID = category.CategoryID,
                Title = title,
                Description = _txtDesc.Text.Trim().Length > 0 ? _txtDesc.Text.Trim() : null,
                StartTime = start,
                EndTime = end,
                Status = status
            }, _companyId);

            _editingId = id;
            _txtSearch.Clear();
            _cboFilter.SelectedIndex = 0;
            LoadEvents();

            if (isNew)
            {
                if (Theme.Confirm(this, "Event created. Do you want to set up its ticket types (prices and seats) now?", "Next step"))
                    OpenTickets(id);
            }
            else
            {
                Theme.ShowInfo(this, "Event updated.");
            }
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void CancelEvent()
    {
        if (_editingId == 0) return;
        string warning = $"Cancel '{_txtTitle.Text}'?\n\nEvery active ticket will be cancelled and a refund request will be created for each customer. " +
                         "A cancelled event cannot be changed again.";
        if (!Theme.Confirm(this, warning, "Cancel event")) return;

        try
        {
            _repo.CancelEvent(_editingId);
            LoadEvents();
            var ev = _all.FirstOrDefault(e => e.EventID == _editingId);
            if (ev != null) Fill(ev);
            Theme.ShowInfo(this, "The event is cancelled. Refund requests were created for booked tickets.");
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void OpenTickets(int eventId)
    {
        if (eventId == 0) return;
        using var form = new TicketTypeForm(_companyId, eventId);
        form.ShowDialog(this);
        LoadEvents();
    }
}