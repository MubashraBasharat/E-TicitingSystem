using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>Module 3: the company's venues. Pick one in the list to edit it, or use the form to add a new one.</summary>
public class VenueForm : CompanyScreenForm
{
    private const string AllTypes = "All types";
    private const string TypePrompt = "Select a type";

    private readonly int _companyId;
    private readonly DataGridView _grid = new();
    private readonly TextBox _txtSearch = new();
    private readonly ComboBox _cboFilter = new();

    private FormField<TextBox> _fName = null!;
    private FormField<ComboBox> _fType = null!;
    private FormField<TextBox> _fCity = null!;
    private FormField<NumberBox> _fCapacity = null!;
    private Label _lblMode = null!;
    private Label _lblCount = null!;
    private Label _lblTotal = null!;
    private Label _lblTotalSub = null!;
    private Label _lblEmpty = null!;
    private RoundedButton _btnDelete = null!;

    private List<VenueItem> _all = new();
    private int _editingId;          // 0 = adding a new venue
    private bool _binding;

    public VenueForm(int companyId, ICompanyPortalRepository? repo = null)
        : base("Venues", "Home  /  Company  /  Venues", "Your venues", new Size(1060, 580), repo ?? CompanyPortal.Repository(companyId))
    {
        _companyId = companyId;

        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadVenues();
    }

    private void BuildUi()
    {
        // ---- left: the list ----
        var list = Theme.Card(28, 118, 632, 442);

        _txtSearch.PlaceholderText = "Search name or city";
        _txtSearch.TextChanged += (_, _) => ApplyFilter();
        list.Controls.Add(CompanyFormKit.Inset(_txtSearch, 16, 14, 280));

        _cboFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboFilter.Items.Add(AllTypes);
        _cboFilter.Items.AddRange(PortalRules.VenueTypes);
        _cboFilter.SelectedIndex = 0;
        _cboFilter.SelectedIndexChanged += (_, _) => ApplyFilter();
        list.Controls.Add(CompanyFormKit.Inset(_cboFilter, 304, 14, 160));

        _lblCount = Theme.MakeLabel("", Theme.Small, Theme.Muted, 478, 22);
        list.Controls.Add(_lblCount);

        Theme.StyleGrid(_grid);
        Theme.AddColumn(_grid, "Venue", nameof(VenueItem.VenueName), 34);
        Theme.AddColumn(_grid, "Type", nameof(VenueItem.VenueType), 22);
        Theme.AddColumn(_grid, "City", nameof(VenueItem.City), 16);
        CompanyFormKit.AddNumberColumn(_grid, "Capacity", nameof(VenueItem.Capacity), 16);
        CompanyFormKit.AddNumberColumn(_grid, "Events", nameof(VenueItem.EventCount), 12);
        _grid.SetBounds(16, 60, 600, 366);
        _grid.SelectionChanged += (_, _) => OnRowSelected();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) _fName.FocusInput(); };
        _grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Delete) return;
            DeleteVenue();
            e.Handled = true;
        };
        list.Controls.Add(_grid);
        _lblEmpty = CompanyFormKit.AttachEmptyState(_grid);
        Controls.Add(list);

        // ---- right: summary + details form ----
        var summary = Theme.Card(680, 118, 352, 96, Theme.Navy, 20);
        summary.Controls.Add(Theme.MakeLabel("Total capacity", Theme.Small, Theme.Amber, 22, 12));
        _lblTotal = Theme.MakeLabel("0", Theme.Heading, Color.White, 20, 30);
        summary.Controls.Add(_lblTotal);
        _lblTotalSub = Theme.MakeLabel("", Theme.Small, Theme.OnNavy, 22, 72);
        summary.Controls.Add(_lblTotalSub);
        Controls.Add(summary);

        var form = Theme.Card(680, 226, 352, 334);
        _lblMode = Theme.MakeLabel("Add a venue", Theme.Title, Theme.Navy, 20, 14);
        form.Controls.Add(_lblMode);

        _fName = AddField(form, nameof(VenueItem.VenueName), "Venue name",
            new TextBox { MaxLength = 100, PlaceholderText = "e.g. Expo Centre Hall" }, 20, 48, 312);
        _fType = AddField(form, nameof(VenueItem.VenueType), "Type",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 20, 120, 150);
        _fType.Input.Items.Add(TypePrompt);
        _fType.Input.Items.AddRange(PortalRules.VenueTypes);
        _fCity = AddField(form, nameof(VenueItem.City), "City",
            new TextBox { MaxLength = 50, PlaceholderText = "e.g. Lahore" }, 182, 120, 150);
        _fCapacity = AddField(form, nameof(VenueItem.Capacity), "Capacity",
            new NumberBox { Minimum = 0, Maximum = PortalRules.MaxVenueCapacity, PlaceholderText = "People" }, 20, 192, 150);
        CompanyFormKit.Note(form, "Most people the venue can hold. An event's ticket types can't add up to more.", 182, 202, 150);

        var btnSave = Theme.MakeButton("Save venue", ButtonKind.Primary, 20, 276, 150);
        btnSave.Click += (_, _) => SaveVenue();
        var btnNew = Theme.MakeButton("New", ButtonKind.Light, 178, 276, 72);
        btnNew.Click += (_, _) => NewVenue();
        _btnDelete = Theme.MakeButton("Delete", ButtonKind.Danger, 258, 276, 74);
        _btnDelete.Click += (_, _) => DeleteVenue();
        form.Controls.Add(btnSave);
        form.Controls.Add(btnNew);
        form.Controls.Add(_btnDelete);
        Controls.Add(form);

        NewVenue(force: true);
    }

    protected override void OnSaveRequested() => SaveVenue();
    protected override void OnNewRequested() => NewVenue();

    // ---------- list ----------
    private void LoadVenues()
    {
        if (!TryRun(() => _all = Repo.GetVenues(_companyId))) return;
        ApplyFilter();

        int total = _all.Sum(v => v.Capacity);
        _lblTotal.Text = total.ToString("N0");
        _lblTotalSub.Text = _all.Count == 1 ? "seats in 1 venue" : $"seats across {_all.Count} venues";
    }

    private void ApplyFilter()
    {
        string query = _txtSearch.Text.Trim();
        string? type = _cboFilter.SelectedIndex > 0 ? _cboFilter.SelectedItem as string : null;
        var shown = _all.Where(v => (type == null || v.VenueType == type)
                                    && (query.Length == 0
                                        || v.VenueName.Contains(query, StringComparison.OrdinalIgnoreCase)
                                        || v.City.Contains(query, StringComparison.OrdinalIgnoreCase))).ToList();

        _binding = true;
        try
        {
            _grid.DataSource = shown;
            _grid.ClearSelection();
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.DataBoundItem is VenueItem venue && venue.VenueID == _editingId)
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
            ? "No venues yet.\nAdd your first one using the form."
            : "No venue matches your search.";
    }

    private void OnRowSelected()
    {
        if (_binding || _grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].DataBoundItem is not VenueItem venue) return;
        if (venue.VenueID == _editingId) return;

        if (!ConfirmDiscard())
        {
            BeginInvoke(new Action(ApplyFilter));   // put the selection back (after this click finishes)
            return;
        }

        Populate(() =>
        {
            _editingId = venue.VenueID;
            _fName.Input.Text = venue.VenueName;
            _fType.Input.SelectedItem = venue.VenueType;
            _fCity.Input.Text = venue.City;
            _fCapacity.Input.Value = venue.Capacity;
        });
        ClearErrors();
        ApplyMode();
    }

    private void ApplyMode()
    {
        bool isNew = _editingId == 0;
        _lblMode.Text = isNew ? "Add a venue" : "Edit venue";
        _btnDelete.Visible = !isNew;
    }

    // ---------- actions ----------
    private void NewVenue(bool force = false)
    {
        if (!force && !ConfirmDiscard()) return;

        Populate(() =>
        {
            _editingId = 0;
            _fName.Input.Clear();
            _fType.Input.SelectedIndex = 0;
            _fCity.Input.Clear();
            _fCapacity.Input.Clear();
        });
        ClearErrors();
        ApplyMode();
        _binding = true;
        _grid.ClearSelection();
        _binding = false;
        _fName.FocusInput();
    }

    private VenueItem ReadForm() => new()
    {
        VenueID = _editingId,
        CompanyID = _companyId,
        VenueName = _fName.Input.Text.Trim(),
        VenueType = _fType.Input.SelectedIndex > 0 ? (string)_fType.Input.SelectedItem! : "",
        City = _fCity.Input.Text.Trim(),
        Capacity = _fCapacity.Input.IntValue
    };

    private void SaveVenue()
    {
        var venue = ReadForm();
        if (!ShowErrors(venue.Validate())) return;

        bool wasNew = venue.IsNew;
        int id = 0;
        if (!TryRun(() => id = Repo.SaveVenue(venue))) return;

        _editingId = id;
        ResetDirty();
        _txtSearch.Clear();
        _cboFilter.SelectedIndex = 0;
        LoadVenues();
        ApplyMode();
        Toast(wasNew ? "Venue added." : "Venue updated.");
    }

    private void DeleteVenue()
    {
        if (_editingId == 0) return;
        if (!Theme.Confirm(this, $"Delete '{_fName.Input.Text}'? This cannot be undone.", "Delete venue")) return;
        if (!TryRun(() => Repo.DeleteVenue(_editingId))) return;

        NewVenue(force: true);
        LoadVenues();
        Toast("Venue deleted.");
    }
}