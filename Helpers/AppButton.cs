#nullable enable
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Flat rounded button (navy / amber / white styles come from the Figma design).</summary>
public class AppButton : Button
{
    public Color FillColor { get; set; } = AppTheme.Navy;
    public Color TextColor { get; set; } = Color.White;
    public Color CornerColor { get; set; } = AppTheme.Cream;   // colour behind the corners
    public Color BorderColor { get; set; } = Color.Transparent;
    public int Radius { get; set; } = 12;
    private bool _hover;

    public AppButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = AppTheme.BodyBold;
        Height = 44;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(CornerColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = !Enabled ? Color.FromArgb(205, 205, 198) : (_hover ? ControlPaint.Dark(FillColor, 0.08f) : FillColor);
        using var path = AppPanel.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (BorderColor != Color.Transparent)
        {
            using var pen = new Pen(BorderColor, 1f);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? TextColor : Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
