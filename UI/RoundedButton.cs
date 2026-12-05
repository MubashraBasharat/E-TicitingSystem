using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmartETicketing.UI;

/// <summary>A flat button with rounded corners and a hover colour.</summary>
public class RoundedButton : Button
{
    private readonly Color _normal;
    private readonly Color _over;
    private readonly Color _text;
    private bool _hover;

    public int CornerRadius { get; set; } = 12;

    public RoundedButton(string text, ButtonKind kind = ButtonKind.Primary)
    {
        Text = text;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = Theme.BodyBold;
        DoubleBuffered = true;

        (_normal, _over, _text) = kind switch
        {
            ButtonKind.Dark   => (Theme.Navy, Theme.NavySoft, Color.White),
            ButtonKind.Light  => (Color.White, Theme.AmberSoft, Theme.Navy),
            ButtonKind.Danger => (Theme.Red, Color.FromArgb(186, 52, 52), Color.White),
            _                 => (Theme.Amber, Theme.AmberDark, Theme.Navy)
        };
        BackColor = _normal;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.Clear(Theme.BackdropOf(this));
        if (Width < 2 || Height < 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color fill = !Enabled ? Theme.Line : _hover ? _over : _normal;
        Color text = !Enabled ? Theme.Muted : _text;

        using var path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (_normal == Color.White)
        {
            using var pen = new Pen(Theme.Line);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
