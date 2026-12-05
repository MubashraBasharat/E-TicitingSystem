using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmartETicketing.UI;

public enum ButtonKind { Primary, Dark, Light, Danger }

/// <summary>
/// Colours, fonts and small helpers shared by every form.
/// The look comes from the Figma design: cream page, dark navy cards, amber accent, blue and green details.
/// </summary>
public static class Theme
{
    // ---------- palette ----------
    public static readonly Color Cream     = ColorTranslator.FromHtml("#F1EDE2");   // page background
    public static readonly Color Navy      = ColorTranslator.FromHtml("#101A2E");   // hero cards, table headers
    public static readonly Color NavySoft  = ColorTranslator.FromHtml("#22304D");
    public static readonly Color Amber     = ColorTranslator.FromHtml("#FDB63C");   // main accent
    public static readonly Color AmberDark = ColorTranslator.FromHtml("#E9A01F");
    public static readonly Color AmberSoft = ColorTranslator.FromHtml("#FFF0D0");
    public static readonly Color AmberText = ColorTranslator.FromHtml("#8A5A00");
    public static readonly Color Blue      = ColorTranslator.FromHtml("#3558E0");
    public static readonly Color BlueSoft  = ColorTranslator.FromHtml("#E4EAFD");
    public static readonly Color Green     = ColorTranslator.FromHtml("#2E9E6B");
    public static readonly Color GreenSoft = ColorTranslator.FromHtml("#DDF2E7");
    public static readonly Color Red       = ColorTranslator.FromHtml("#D64545");
    public static readonly Color RedSoft   = ColorTranslator.FromHtml("#FBE1E1");
    public static readonly Color Muted     = ColorTranslator.FromHtml("#7C8190");
    public static readonly Color OnNavy    = ColorTranslator.FromHtml("#BEC5D6");   // soft text on navy cards
    public static readonly Color Line      = ColorTranslator.FromHtml("#E3DED0");

    // ---------- fonts ----------
    public static readonly Font Body      = new("Segoe UI", 10f);
    public static readonly Font BodyBold  = new("Segoe UI", 10f, FontStyle.Bold);
    public static readonly Font Small     = new("Segoe UI", 9f);
    public static readonly Font Heading   = new("Georgia", 24f, FontStyle.Bold);
    public static readonly Font Title     = new("Georgia", 15f, FontStyle.Bold);
    public static readonly Font Display   = new("Georgia", 30f, FontStyle.Bold);
    public static readonly Font Mono      = new("Consolas", 11f);

    // ---------- forms ----------
    public static void ApplyForm(Form f, string title, Size clientSize)
    {
        f.AutoScaleDimensions = new SizeF(96F, 96F);
        f.AutoScaleMode = AutoScaleMode.Dpi;
        f.Text = title;
        f.Font = Body;
        f.BackColor = Cream;
        f.ClientSize = clientSize;
        f.StartPosition = FormStartPosition.CenterParent;
        f.FormBorderStyle = FormBorderStyle.FixedSingle;
        f.MaximizeBox = false;
    }

    /// <summary>Back chip, breadcrumb and serif title at the top of a screen (as in the Figma screens).</summary>
    public static void AddHeader(Form f, string breadcrumb, string title)
    {
        var back = new RoundedButton("<", ButtonKind.Light)
        {
            Location = new Point(28, 22), Size = new Size(38, 38), CornerRadius = 19
        };
        back.Click += (_, _) => f.Close();
        f.Controls.Add(back);
        f.Controls.Add(MakeLabel(breadcrumb, Small, Muted, 78, 31));
        f.Controls.Add(MakeLabel(title, Heading, Navy, 26, 64));
    }

    // ---------- small builders ----------
    public static Label MakeLabel(string text, Font font, Color color, int x, int y)
        => new() { Text = text, Font = font, ForeColor = color, AutoSize = true, Location = new Point(x, y) };

    public static RoundedPanel Card(int x, int y, int w, int h, Color? fill = null, int radius = 16)
        => new() { Location = new Point(x, y), Size = new Size(w, h), FillColor = fill ?? Color.White, CornerRadius = radius };

    public static RoundedButton MakeButton(string text, ButtonKind kind, int x, int y, int w, int h = 42)
        => new(text, kind) { Location = new Point(x, y), Size = new Size(w, h) };

    // ---------- helpers ----------
    public static Color BackdropOf(Control c) => c.Parent switch
    {
        RoundedPanel p => p.FillColor,
        { } parent => parent.BackColor,
        _ => Cream
    };

    public static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static string Pkr(decimal value)
        => value % 1 == 0 ? $"PKR {value:N0}" : $"PKR {value:N2}";

    public static string Greeting()
    {
        int h = DateTime.Now.Hour;
        return h < 12 ? "Good morning" : h < 18 ? "Good afternoon" : "Good evening";
    }

    public static void ShowError(IWin32Window owner, string message)
        => MessageBox.Show(owner, message, "Smart E-Ticketing", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static void ShowInfo(IWin32Window owner, string message)
        => MessageBox.Show(owner, message, "Smart E-Ticketing", MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(IWin32Window owner, string message, string title)
        => MessageBox.Show(owner, message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    // ---------- tables ----------
    public static void StyleGrid(DataGridView g)
    {
        g.BorderStyle = BorderStyle.None;
        g.BackgroundColor = Color.White;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 40;
        g.ColumnHeadersDefaultCellStyle.BackColor = Navy;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Navy;
        g.ColumnHeadersDefaultCellStyle.Font = BodyBold;
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 0, 0);
        g.RowHeadersVisible = false;
        g.RowTemplate.Height = 38;
        g.DefaultCellStyle.Font = Body;
        g.DefaultCellStyle.BackColor = Color.White;
        g.DefaultCellStyle.ForeColor = Navy;
        g.DefaultCellStyle.SelectionBackColor = AmberSoft;
        g.DefaultCellStyle.SelectionForeColor = Navy;
        g.DefaultCellStyle.Padding = new Padding(8, 0, 0, 0);
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.GridColor = Line;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.ReadOnly = true;
        g.MultiSelect = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.AutoGenerateColumns = false;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.CellFormatting += FormatStatusCell;
    }

    public static void AddColumn(DataGridView g, string header, string property,
                                 float weight = 100, string? format = null, bool status = false)
    {
        var col = new DataGridViewTextBoxColumn
        {
            HeaderText = header,
            DataPropertyName = property,
            FillWeight = weight,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        if (format != null) col.DefaultCellStyle.Format = format;
        if (status) col.Tag = "status";
        g.Columns.Add(col);
    }

    public static (Color Back, Color Fore) StatusColors(string status) => status switch
    {
        "Paid" or "Processed" or "Active" or "Valid"   => (GreenSoft, Green),
        "Pending" or "Refund Pending"                  => (AmberSoft, AmberText),
        "Cancelled" or "Rejected"                      => (RedSoft, Red),
        "Refunded" or "Upcoming"                       => (BlueSoft, Blue),
        "Used" or "Completed"                          => (Color.FromArgb(236, 233, 223), Muted),
        _                                              => (Color.White, Navy)
    };

    private static void FormatStatusCell(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (sender is not DataGridView g || e.ColumnIndex < 0 || e.RowIndex < 0) return;
        if (g.Columns[e.ColumnIndex].Tag as string != "status" || e.Value is not string text) return;
        var (back, fore) = StatusColors(text);
                var style = e.CellStyle;
        if (style == null) return;
        style.BackColor = back;
        style.ForeColor = fore;
        style.SelectionBackColor = back;
        style.SelectionForeColor = fore;
        style.Font = BodyBold;
    }
}
