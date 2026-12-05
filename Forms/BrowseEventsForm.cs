using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>Module 5 (FR-08): browse and search the events of all approved companies.</summary>
public class BrowseEventsForm : Form
{
    private readonly int _customerId;
    private readonly BookingRepository _repo = new();

    private readonly TextBox _txtSearch = new();
    private readonly ComboBox _cboCategory = new();
    private readonly CheckBox _chkFrom = new();
    private readonly DateTimePicker _dtpFrom = new();
    private readonly DataGridView _grid = new();
    private readonly Label _lblCount = new();

    public BrowseEventsForm(int customerId)
    {
        _customerId = customerId;

        SuspendLayout();
        Theme.ApplyForm(this, "Browse events", new Size(1060, 620));
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => { LoadCategories(); Search(); };
    }

    private void BuildUi()
    {
        Theme.AddHeader(this, "Home  /  Events", "Browse events");

        // filter card
        var filters = Theme.Card(28, 118, 1004, 74);
        _txtSearch.SetBounds(18, 24, 270, 26);
        _txtSearch.PlaceholderText = "Search by event or company";
        _txtSearch.BorderStyle = BorderStyle.FixedSingle;
        _txtSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(); }
        };

        _cboCategory.SetBounds(302, 24, 190, 26);
        _cboCategory.DropDownStyle = ComboBoxStyle.DropDownList;

        _chkFrom.Text = "From date";
        _chkFrom.AutoSize = true;
        _chkFrom.Location = new Point(510, 26);

        _dtpFrom.SetBounds(612, 24, 130, 26);
        _dtpFrom.Format = DateTimePickerFormat.Short;

        var btnSearch = Theme.MakeButton("Search", ButtonKind.Dark, 760, 16, 110);
        btnSearch.Click += (_, _) => Search();
        var btnClear = Theme.MakeButton("Clear", ButtonKind.Light, 880, 16, 106);
        btnClear.Click += (_, _) =>
        {
            _txtSearch.Clear();
            _cboCategory.SelectedIndex = 0;
            _chkFrom.Checked = false;
            Search();
        };

        filters.Controls.AddRange(new Control[] { _txtSearch, _cboCategory, _chkFrom, _dtpFrom, btnSearch, btnClear });
        Controls.Add(filters);

        // events table
        var tableCard = Theme.Card(28, 208, 1004, 326);
        tableCard.Padding = new Padding(12);
        Theme.StyleGrid(_grid);
        _grid.Dock = DockStyle.Fill;
        Theme.AddColumn(_grid, "Event", "Title", 170);
        Theme.AddColumn(_grid, "Company", "CompanyName", 120);
        Theme.AddColumn(_grid, "Category", "CategoryName", 80);
        Theme.AddColumn(_grid, "Venue", "VenueName", 110);
        Theme.AddColumn(_grid, "Starts", "StartTime", 120, "ddd dd MMM, h:mm tt");
        Theme.AddColumn(_grid, "From (PKR)", "MinPrice", 70, "N0");
        Theme.AddColumn(_grid, "Status", "Status", 70, status: true);
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) OpenBooking(); };
        tableCard.Controls.Add(_grid);
        Controls.Add(tableCard);

        // bottom row
        _lblCount.AutoSize = true;
        _lblCount.ForeColor = Theme.Muted;
        _lblCount.Location = new Point(32, 568);
        Controls.Add(_lblCount);

        var btnBook = Theme.MakeButton("Book tickets", ButtonKind.Primary, 872, 552, 160, 46);
        btnBook.Click += (_, _) => OpenBooking();
        Controls.Add(btnBook);
    }

    private void LoadCategories()
    {
        try
        {
            var items = new List<KeyValuePair<int, string>> { new(0, "All categories") };
            items.AddRange(_repo.GetCategories());
            _cboCategory.DisplayMember = "Value";
            _cboCategory.ValueMember = "Key";
            _cboCategory.DataSource = items;
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void Search()
    {
        try
        {
            string? text = string.IsNullOrWhiteSpace(_txtSearch.Text) ? null : _txtSearch.Text.Trim();
            int? category = _cboCategory.SelectedValue is int id && id > 0 ? id : null;
            DateTime? from = _chkFrom.Checked ? _dtpFrom.Value.Date : null;

            var events = _repo.SearchEvents(text, category, from);
            _grid.DataSource = events;
            _lblCount.Text = events.Count == 0
                ? "No events match your search. Clear the filters to see all events."
                : $"{events.Count} event(s) found. Select one and choose Book tickets.";
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void OpenBooking()
    {
        if (_grid.CurrentRow?.DataBoundItem is not EventSummary ev)
        {
            Theme.ShowInfo(this, "Select an event first.");
            return;
        }

        using (var form = new BookingForm(_customerId, ev))
        {
            form.ShowDialog(this);
        }
        Search();
    }
}
