using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>Small helpers shared by the company screens, so every form lays out fields the same way.</summary>
internal static class CompanyFormKit
{
    /// <summary>Adds a bold caption with an input underneath it and returns the input.</summary>
    public static T Field<T>(Control host, string caption, T input, int x, int y, int w) where T : Control
    {
        host.Controls.Add(Theme.MakeLabel(caption, Theme.BodyBold, Theme.Navy, x, y));
        input.SetBounds(x, y + 24, w, 28);
        input.Font = Theme.Body;
        host.Controls.Add(input);
        return input;
    }

    /// <summary>A small grey help text that wraps at the given width.</summary>
    public static Label Note(Control host, string text, int x, int y, int w, Color? color = null)
    {
        var label = new Label
        {
            Text = text,
            Font = Theme.Small,
            ForeColor = color ?? Theme.Muted,
            AutoSize = true,
            MaximumSize = new Size(w, 0),
            Location = new Point(x, y)
        };
        host.Controls.Add(label);
        return label;
    }

    /// <summary>A coloured message strip (used for company status and warnings).</summary>
    public static RoundedPanel Banner(Control host, string text, Color back, Color fore, int x, int y, int w, int h)
    {
        var panel = Theme.Card(x, y, w, h, back, 12);
        panel.Controls.Add(new Label
        {
            Text = text,
            Font = Theme.Small,
            ForeColor = fore,
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 0, 12, 0),
            TextAlign = ContentAlignment.MiddleLeft
        });
        host.Controls.Add(panel);
        return panel;
    }

    public static (Color Back, Color Fore) CompanyStatusColors(string status) => status switch
    {
        "Approved"             => (Theme.GreenSoft, Theme.Green),
        "Pending"              => (Theme.AmberSoft, Theme.AmberText),
        "Rejected" or "Suspended" => (Theme.RedSoft, Theme.Red),
        _                      => (Color.White, Theme.Navy)
    };

    /// <summary>Shows a validation message, puts the cursor in the faulty field and returns false.</summary>
    public static bool Fail(IWin32Window owner, Control focus, string message)
    {
        Theme.ShowError(owner, message);
        focus.Focus();
        return false;
    }

    public static DateTimePicker DatePicker() => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "ddd, dd MMM yyyy"
    };

    public static DateTimePicker TimePicker() => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "h:mm tt",
        ShowUpDown = true
    };
}