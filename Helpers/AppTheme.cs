#nullable enable
using System.Data;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Colours, fonts and small UI helpers taken from the Figma design (cream background, navy cards, amber accent).</summary>
public static class AppTheme
{
    // ---- colours
    public static readonly Color Cream = ColorTranslator.FromHtml("#F1EEE3");
    public static readonly Color Navy = ColorTranslator.FromHtml("#111A2E");
    public static readonly Color Amber = ColorTranslator.FromHtml("#FFB83D");
    public static readonly Color Blue = ColorTranslator.FromHtml("#3B5BDB");
    public static readonly Color Green = ColorTranslator.FromHtml("#2E9E6B");
    public static readonly Color Orange = ColorTranslator.FromHtml("#C77F00");
    public static readonly Color Red = ColorTranslator.FromHtml("#D64545");
    public static readonly Color Muted = ColorTranslator.FromHtml("#8A8A85");
    public static readonly Color OnNavy = ColorTranslator.FromHtml("#9AA3B5");
    public static readonly Color Border = ColorTranslator.FromHtml("#E3DFD0");
    public static readonly Color RowAlt = ColorTranslator.FromHtml("#FAF8F1");
    public static readonly Color White = Color.White;

    // ---- fonts (Georgia = serif headings like the design, Segoe UI = body)
    public static readonly Font Display = new("Georgia", 28f, FontStyle.Bold);
    public static readonly Font Title = new("Georgia", 22f, FontStyle.Bold);
    public static readonly Font H2 = new("Georgia", 14f, FontStyle.Bold);
    public static readonly Font KpiValue = new("Georgia", 24f, FontStyle.Bold);
    public static readonly Font Body = new("Segoe UI", 10f);
    public static readonly Font BodyBold = new("Segoe UI", 10f, FontStyle.Bold);
    public static readonly Font Hint = new("Segoe UI", 9f);
    public static readonly Font Small = new("Segoe UI", 8f, FontStyle.Bold);

    // ---- basic helpers
    public static void StyleForm(Form f, string title)
    {
        f.Text = title;
        f.BackColor = Cream;
        f.Font = Body;
        f.StartPosition = FormStartPosition.CenterScreen;
    }

    public static Label MakeLabel(string text, Font font, Color color, int x, int y, int w = 0, int h = 0)
    {
        var l = new Label { Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent, Left = x, Top = y };
        if (w > 0) { l.AutoSize = false; l.Width = w; l.Height = h > 0 ? h : 24; }
        else l.AutoSize = true;
        return l;
    }

    public static AppButton MakeButton(string text, Color fill, Color textColor, Color corner, int x, int y, int w, int h = 44)
        => new AppButton { Text = text, FillColor = fill, TextColor = textColor, CornerColor = corner, Left = x, Top = y, Width = w, Height = h };

    /// <summary>Segment / tab button: active = navy, inactive = white.</summary>
    public static void SetPill(AppButton b, bool active)
    {
        b.FillColor = active ? Navy : White;
        b.TextColor = active ? White : Muted;
        b.BorderColor = active ? Color.Transparent : Border;
        b.Invalidate();
    }

    public static string Money(object? v)
        => v == null || v == DBNull.Value ? "0" : Convert.ToDecimal(v).ToString("N0");

    public static string Greeting()
    {
        int h = DateTime.Now.Hour;
        return h < 12 ? "Good morning" : h < 17 ? "Good afternoon" : "Good evening";
    }

    public static decimal SumOf(DataTable t, string column, string filter = "")
    {
        object o = t.Compute($"SUM({column})", filter);
        return o == DBNull.Value ? 0m : Convert.ToDecimal(o);
    }

    // ---- layout helpers for the dashboards
    /// <summary>Title + subtitle on the left, a button bar on the right.</summary>
    public static TableLayoutPanel MakeHeader(string title, string subtitle, out Label subtitleLabel, out FlowLayoutPanel buttonBar)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var left = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        left.Controls.Add(MakeLabel(title, Title, Navy, 0, 0));
        subtitleLabel = MakeLabel(subtitle, Body, Muted, 3, 52);
        left.Controls.Add(subtitleLabel);

        buttonBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent, Padding = new Padding(0, 8, 0, 0)
        };
        t.Controls.Add(left, 0, 0);
        t.Controls.Add(buttonBar, 1, 0);
        return t;
    }

    public static TableLayoutPanel MakeKpiRow(params KpiCard[] cards)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = cards.Length, RowCount = 1, BackColor = Color.Transparent };
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < cards.Length; i++)
        {
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cards.Length));
            t.Controls.Add(cards[i], i, 0);
        }
        cards[^1].Margin = new Padding(0, 0, 0, 10);
        return t;
    }

    /// <summary>White rounded card that holds a grid.</summary>
    public static AppPanel MakeGridCard(DataGridView grid)
    {
        var card = new AppPanel { Dock = DockStyle.Fill, FillColor = White, BorderColor = Border, Padding = new Padding(12), Radius = 16 };
        grid.Dock = DockStyle.Fill;
        card.Controls.Add(grid);
        return card;
    }

    /// <summary>One header row for the buttons above a grid.</summary>
    public static AppButton SmallButton(string text, Color fill, Color textColor)
    {
        var b = MakeButton(text, fill, textColor, Cream, 0, 0, 118, 36);
        b.Margin = new Padding(0, 0, 10, 0);
        return b;
    }

    // ---- grids
    public static DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            BorderStyle = BorderStyle.None,
            BackgroundColor = White,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor = Border,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 42,
            Font = Body
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = Navy;
        g.ColumnHeadersDefaultCellStyle.ForeColor = White;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Navy;
        g.ColumnHeadersDefaultCellStyle.SelectionForeColor = White;
        g.ColumnHeadersDefaultCellStyle.Font = BodyBold;
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 0, 0);
        g.DefaultCellStyle.BackColor = White;
        g.DefaultCellStyle.ForeColor = Navy;
        g.DefaultCellStyle.SelectionBackColor = Amber;
        g.DefaultCellStyle.SelectionForeColor = Navy;
        g.DefaultCellStyle.Padding = new Padding(8, 0, 0, 0);
        g.AlternatingRowsDefaultCellStyle.BackColor = RowAlt;
        g.RowTemplate.Height = 36;
        return g;
    }

    private static readonly string[] MoneyColumns =
        { "Revenue", "Commission", "NetPayout", "PenaltyIncome", "UnitPrice", "TotalAmount" };

    /// <summary>Call AFTER setting DataSource: nice header texts, money and date formats.</summary>
    public static void FinishGrid(DataGridView g)
    {
        foreach (DataGridViewColumn c in g.Columns)
        {
            c.HeaderText = Regex.Replace(c.Name, "(?<=[a-z])(?=[A-Z])", " ");
            if (c.Name.EndsWith("ID")) c.FillWeight = 40;
            if (Array.IndexOf(MoneyColumns, c.Name) >= 0)
            {
                c.DefaultCellStyle.Format = "N2";
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            else if (c.Name is "StartTime" or "BookingDate" or "CreatedAt")
            {
                c.DefaultCellStyle.Format = "dd MMM yyyy HH:mm";
            }
        }
    }

    public static Color StatusColor(string v) => v switch
    {
        "Paid" or "Approved" or "Active" or "Upcoming" => Green,
        "Pending" or "Refund Pending" or "Rescheduled" => Orange,
        "Rejected" or "Suspended" or "Cancelled" or "Deactivated" => Red,
        _ => Muted                                   // Completed, Refunded ...
    };

    /// <summary>Colours the text of status columns (like the green "Paid" / orange "Pending" pills of the design).</summary>
    public static void ColorStatusColumns(DataGridView g, params string[] columnNames)
    {
        g.CellFormatting += (s, e) =>
        {
            if (e.RowIndex < 0 || e.Value == null) return;
            if (Array.IndexOf(columnNames, g.Columns[e.ColumnIndex].Name) < 0) return;
            e.CellStyle.ForeColor = StatusColor(e.Value.ToString() ?? "");
            e.CellStyle.Font = BodyBold;
        };
    }
}
