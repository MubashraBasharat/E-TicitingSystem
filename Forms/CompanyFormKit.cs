using System.Globalization;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>Small layout helpers shared by the company screens (kept static: they hold no state).</summary>
public static class CompanyFormKit
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    // Design heights (96 dpi) of the native controls. Used instead of reading Control.Height, because the form
    // scales every value once; reading a font-based height at construction time would scale it twice.
    private const int TextLine = 17;
    private const int ComboLine = 23;
    private const int PickerLine = 24;

    /// <summary>Puts an input inside a rounded shell and removes its default border, so it matches the cards.</summary>
    public static void Embed(RoundedPanel shell, Control input, int inputHeight = 0)
    {
        input.Font = Theme.Body;
        int height = shell.Height;
        switch (input)
        {
            case TextBox box:
                box.BorderStyle = BorderStyle.None;
                box.BackColor = shell.FillColor;
                if (box.Multiline)
                    box.SetBounds(10, 7, shell.Width - 20, inputHeight > 0 ? inputHeight : height - 14);
                else
                    box.SetBounds(10, (height - TextLine) / 2, shell.Width - 20, TextLine);
                break;
            case ComboBox combo:
                combo.FlatStyle = FlatStyle.Flat;
                combo.BackColor = shell.FillColor;
                combo.SetBounds(6, (height - ComboLine) / 2, shell.Width - 12, ComboLine);
                break;
            default:
                input.SetBounds(6, (height - PickerLine) / 2, shell.Width - 12, PickerLine);
                break;
        }
        shell.Controls.Add(input);
    }

    /// <summary>Changes the colour of a shell and of the text box / combo box inside it.</summary>
    public static void Tint(RoundedPanel shell, Color color)
    {
        shell.FillColor = color;
        foreach (Control child in shell.Controls)
            if (child is TextBox or ComboBox) child.BackColor = color;
    }

    /// <summary>A stand-alone rounded input (search boxes, filters) that turns amber while it has focus.</summary>
    public static RoundedPanel Inset(Control input, int x, int y, int width, int height = 34)
    {
        var shell = Theme.Card(x, y, width, height, Theme.Cream, 10);
        Embed(shell, input);
        input.Enter += (_, _) => Tint(shell, Theme.AmberSoft);
        input.Leave += (_, _) => Tint(shell, Theme.Cream);
        return shell;
    }

    /// <summary>A small grey help text that wraps at the given width.</summary>
    public static Label Note(Control host, string text, int x, int y, int width, Color? color = null)
    {
        var label = new Label
        {
            Text = text,
            Font = Theme.Small,
            ForeColor = color ?? Theme.Muted,
            AutoSize = true,
            MaximumSize = new Size(width, 0),
            Location = new Point(x, y)
        };
        host.Controls.Add(label);
        return label;
    }

    /// <summary>A coloured message strip (company status, reschedule notice, refund rule). The text label is its only child.</summary>
    public static RoundedPanel Banner(Control host, string text, Color back, Color fore, int x, int y, int width, int height)
    {
        var panel = Theme.Card(x, y, width, height, back, 12);
        panel.Controls.Add(new Label
        {
            Text = text,
            Font = Theme.Small,
            ForeColor = fore,
            AutoSize = false,
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 0, 12, 0),
            TextAlign = ContentAlignment.MiddleLeft
        });
        host.Controls.Add(panel);
        return panel;
    }

    // ---------- status colours ----------
    public static (Color Back, Color Fore) CompanyStatusColors(string status) => status switch
    {
        "Approved" => (Theme.GreenSoft, Theme.Green),
        "Pending" => (Theme.AmberSoft, Theme.AmberText),
        "Rejected" or "Suspended" => (Theme.RedSoft, Theme.Red),
        _ => (Color.White, Theme.Navy)
    };

    /// <summary>Event status colours. Theme.StatusColors does not know "Rescheduled", so it is added here.</summary>
    public static (Color Back, Color Fore) EventStatusColors(string status)
        => status == "Rescheduled" ? (Theme.AmberSoft, Theme.AmberText) : Theme.StatusColors(status);

    /// <summary>Colours the "Rescheduled" cells of a grid status column (Theme colours the other statuses).</summary>
    public static void HighlightRescheduled(DataGridView grid)
    {
        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.CellStyle == null) return;
            if (grid.Columns[e.ColumnIndex].Tag as string != "status" || e.Value as string != "Rescheduled") return;
            e.CellStyle.BackColor = e.CellStyle.SelectionBackColor = Theme.AmberSoft;
            e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = Theme.AmberText;
        };
    }

    // ---------- grids ----------
    /// <summary>Right-aligned numeric grid column (numbers line up by their last digit).</summary>
    public static void AddNumberColumn(DataGridView grid, string header, string property, float weight, string? format = "N0")
    {
        Theme.AddColumn(grid, header, property, weight, format);
        var column = grid.Columns[grid.Columns.Count - 1];
        column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        column.DefaultCellStyle.Padding = new Padding(0, 0, 12, 0);
        column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        column.HeaderCell.Style.Padding = new Padding(0, 0, 12, 0);
    }

    /// <summary>A centred message that covers the empty body of a grid. Show it when the list has no rows.</summary>
    public static Label AttachEmptyState(DataGridView grid)
    {
        var label = new Label
        {
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.Body,
            ForeColor = Theme.Muted,
            BackColor = Color.White,
            Visible = false
        };
        grid.Controls.Add(label);

        void Fit() => label.SetBounds(0, grid.ColumnHeadersHeight, grid.ClientSize.Width,
                                      Math.Max(0, grid.ClientSize.Height - grid.ColumnHeadersHeight));
        grid.SizeChanged += (_, _) => Fit();
        Fit();
        return label;
    }

    // ---------- date and time ----------
    public static DateTimePicker DatePicker() => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "ddd dd MMM yyyy"
    };

    private static string ClockText(TimeSpan time) => (DateTime.Today + time).ToString("h:mm tt", Invariant);

    private static TimeSpan ParseClock(string text) => DateTime.ParseExact(text, "h:mm tt", Invariant).TimeOfDay;

    /// <summary>Fills a combo box with a time of day every 30 minutes (easier and safer than a spinner).</summary>
    public static void FillTimes(ComboBox box)
    {
        box.Items.Clear();
        for (int minutes = 0; minutes < 24 * 60; minutes += 30)
            box.Items.Add(ClockText(TimeSpan.FromMinutes(minutes)));
    }

    /// <summary>Selects a time of day; a time that is not on the 30-minute grid (e.g. 7:15 PM) is added in its place.</summary>
    public static void SetTime(ComboBox box, TimeSpan time)
    {
        string text = ClockText(time);
        int index = box.Items.IndexOf(text);
        if (index < 0)
        {
            index = 0;
            while (index < box.Items.Count && ParseClock((string)box.Items[index]!) < time) index++;
            box.Items.Insert(index, text);
        }
        box.SelectedIndex = index;
    }

    public static TimeSpan GetTime(ComboBox box) => box.SelectedItem is string text ? ParseClock(text) : TimeSpan.Zero;
}