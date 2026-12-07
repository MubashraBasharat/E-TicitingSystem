using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>Module 3: the company's venues. Pick a venue on the left to edit it, or add a new one on the right.</summary>
public class VenueForm : Form
{
    private static readonly string[] VenueTypes = { "Stadium", "Concert Hall", "Museum", "Park", "Cinema" };

    private readonly int _companyId;
    private readonly CompanyPortalRepository _repo = new();

    private readonly DataGridView _grid = new();
    private readonly TextBox _txtSearch = new();
    private readonly TextBox _txtName = new();
    private readonly TextBox _txtCity = new();
    private readonly ComboBox _cboType = new();
    private readonly NumericUpDown _nudCapacity = new();
    private Label _lblMode = null!;
    private Label _lblCount = null!;
    private RoundedButton _btnDelete = null!;

    private List<VenueItem> _all = new();
    private int _editingId;          // 0 = adding a new venue
    private bool _loading;

    public VenueForm(int companyId)
    {
        _companyId = companyId;

        SuspendLayout();
        Theme.ApplyForm(this, "Venues", new Size(1100, 640));
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadVenues();
    }

    private void BuildUi()
    {
        Theme.AddHeader(this, "Home  /  Company  /  Venues", "Your venues");

        // ---- left: list ----
        var list = Theme.Card(28, 124, 620, 470);
        _txtSearch.SetBounds(16, 16, 400, 28);
        _txtSearch.Font = Theme.Body;
        _txtSearch.PlaceholderText = "Search by venue name or city";
        _txtSearch.TextChanged += (_, _) => ApplyFilter();
        list.Controls.Add(_txtSearch);

        _lblCount = Theme.MakeLabel("", Theme.Small, Theme.Muted, 436, 21);
        list.Controls.Add(_lblCount);

        Theme.StyleGrid(_grid);
        Theme.AddColumn(_grid, "Venue", "VenueName", 38);
        Theme.AddColumn(_grid, "Type", "VenueType", 22);
        Theme.AddColumn(_grid, "City", "City", 18);
        Theme.AddColumn(_grid, "Capacity", "Capacity", 16, "N0");
        Theme.AddColumn(_grid, "Events", "EventCount", 12);
        _grid.SetBounds(16, 56, 588, 398);
        _grid.SelectionChanged += (_, _) => OnRowSelected();
        list.Controls.Add(_grid);
        Controls.Add(list);

        // ---- right: details form ----
        var form = Theme.Card(668, 124, 404, 470);
        _lblMode = Theme.MakeLabel("Add a new venue", Theme.Title, Theme.Navy, 24, 20);
        form.Controls.Add(_lblMode);

        _txtName.MaxLength = 100;
        _txtName.PlaceholderText = "e.g. Expo Centre Hall";
        CompanyFormKit.Field(form, "Venue name *", _txtName, 24, 64, 356);

        _cboType.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboType.Items.AddRange(VenueTypes);
        CompanyFormKit.Field(form, "Venue type *", _cboType, 24, 140, 356);

        _txtCity.MaxLength = 50;
        _txtCity.PlaceholderText = "e.g. Lahore";
        CompanyFormKit.Field(form, "City *", _txtCity, 24, 216, 356);

        _nudCapacity.Minimum = 1;
        _nudCapacity.Maximum = 1_000_000;
        _nudCapacity.ThousandsSeparator = true;
        _nudCapacity.Value = 100;
        CompanyFormKit.Field(form, "Capacity (people) *", _nudCapacity, 24, 292, 160);

        CompanyFormKit.Note(form,
            "Capacity is the most people the venue can hold. The ticket types of an event held here cannot add up to more than this.",
            24, 356, 356);

        var btnSave = Theme.MakeButton("Save venue", ButtonKind.Primary, 24, 412, 160, 42);
        btnSave.Click += (_, _) => SaveVenue();
        var btnNew = Theme.MakeButton("New", ButtonKind.Light, 192, 412, 84, 42);
        btnNew.Click += (_, _) => NewVenue();
        _btnDelete = Theme.MakeButton("Delete", ButtonKind.Danger, 284, 412, 96, 42);
        _btnDelete.Click += (_, _) => DeleteVenue();
        form.Controls.Add(btnSave);
        form.Controls.Add(btnNew);
        form.Controls.Add(_btnDelete);
        Controls.Add(form);

        NewVenue();
    }

    // ---------- list ----------
    private void LoadVenues()
    {
        try
        {
            _all = _repo.GetVenues(_companyId);
            ApplyFilter();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void ApplyFilter()
    {
        string q = _txtSearch.Text.Trim();
        var shown = _all.Where(v => q.Length == 0
                                    || v.VenueName.Contains(q, StringComparison.OrdinalIgnoreCase)
                                    || v.City.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        _loading = true;
        _grid.DataSource = shown;
        _grid.ClearSelection();
        foreach (DataGridViewRow row in _grid.Rows)
            if (row.DataBoundItem is VenueItem v && v.VenueID == _editingId) { row.Selected = true; break; }
        _loading = false;

        _lblCount.Text = _all.Count == 0
            ? "No venues yet. Add your first one on the right."
            : $"Showing {shown.Count} of {_all.Count}";
    }

    private void OnRowSelected()
    {
        if (_loading || _grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].DataBoundItem is not VenueItem v) return;

        _editingId = v.VenueID;
        _lblMode.Text = "Edit venue";
        _txtName.Text = v.VenueName;
        _cboType.SelectedItem = v.VenueType;
        _txtCity.Text = v.City;
        _nudCapacity.Value = Math.Clamp(v.Capacity, (int)_nudCapacity.Minimum, (int)_nudCapacity.Maximum);
        _btnDelete.Enabled = true;
    }

    // ---------- actions ----------
    private void NewVenue()
    {
        _editingId = 0;
        _lblMode.Text = "Add a new venue";
        _txtName.Clear();
        _txtCity.Clear();
        _cboType.SelectedIndex = -1;
        _nudCapacity.Value = 100;
        _btnDelete.Enabled = false;
        _grid.ClearSelection();
        _txtName.Focus();
    }

    private void SaveVenue()
    {
        string name = _txtName.Text.Trim();
        string city = _txtCity.Text.Trim();

        if (name.Length < 2)
        { CompanyFormKit.Fail(this, _txtName, "Please enter the venue name."); return; }
        if (_cboType.SelectedItem is not string type)
        { CompanyFormKit.Fail(this, _cboType, "Choose the type of venue."); return; }
        if (city.Length < 2)
        { CompanyFormKit.Fail(this, _txtCity, "Please enter the city."); return; }

        try
        {
            int id = _repo.SaveVenue(new VenueItem
            {
                VenueID = _editingId,
                CompanyID = _companyId,
                VenueName = name,
                VenueType = type,
                City = city,
                Capacity = (int)_nudCapacity.Value
            });
            bool wasNew = _editingId == 0;
            _editingId = id;
            _txtSearch.Clear();
            LoadVenues();
            _lblMode.Text = "Edit venue";
            _btnDelete.Enabled = true;
            Theme.ShowInfo(this, wasNew ? "Venue added." : "Venue updated.");
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void DeleteVenue()
    {
        if (_editingId == 0) return;
        if (!Theme.Confirm(this, $"Delete the venue '{_txtName.Text}'? This cannot be undone.", "Delete venue")) return;

        try
        {
            _repo.DeleteVenue(_editingId);
            NewVenue();
            LoadVenues();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }
}