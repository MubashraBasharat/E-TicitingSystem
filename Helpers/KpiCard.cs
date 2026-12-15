#nullable enable
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Big number card (like the "3 classes" / "18.3" cards of the Figma design).</summary>
public class KpiCard : AppPanel
{
    private readonly Label _caption, _value, _hint;

    public KpiCard(string caption, Color fill, Color valueColor, Color textColor)
    {
        Radius = 18;
        FillColor = fill;
        Dock = DockStyle.Fill;
        Margin = new Padding(0, 0, 16, 10);

        _caption = new Label { Text = caption.ToUpper(), Font = AppTheme.Small, ForeColor = textColor, BackColor = Color.Transparent,
                               AutoSize = false, AutoEllipsis = true, Left = 20, Top = 16, Height = 18, Width = 150 };
        _value = new Label { Text = "-", Font = AppTheme.KpiValue, ForeColor = valueColor, BackColor = Color.Transparent,
                             AutoSize = false, AutoEllipsis = true, Left = 18, Top = 38, Height = 44, Width = 150 };
        _hint = new Label { Text = "", Font = AppTheme.Hint, ForeColor = textColor, BackColor = Color.Transparent,
                            AutoSize = false, AutoEllipsis = true, Left = 20, Top = 88, Height = 22, Width = 150 };
        Controls.AddRange(new Control[] { _caption, _value, _hint });

        Resize += (s, e) =>
        {
            int w = Math.Max(40, Width - 40);
            _caption.Width = w; _value.Width = w; _hint.Width = w;
        };
    }

    public void SetValue(string value, string hint)
    {
        _value.Text = value;
        _hint.Text = hint;
    }
}
