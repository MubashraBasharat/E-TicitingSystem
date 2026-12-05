using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmartETicketing.UI;

/// <summary>A panel with rounded corners, used for every card.</summary>
public class RoundedPanel : Panel
{
    private Color _fill = Color.White;

    public int CornerRadius { get; set; } = 16;

    public Color FillColor
    {
        get => _fill;
        set { _fill = value; BackColor = value; Invalidate(); }
    }

    public RoundedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = _fill;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.BackdropOf(this));
        if (Width < 2 || Height < 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
       int radius = Math.Min((int)(CornerRadius * DeviceDpi / 96f), Math.Min(Width, Height) / 2 - 1);
using var path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), radius);
        using var brush = new SolidBrush(_fill);
        g.FillPath(brush, path);
    }
}
