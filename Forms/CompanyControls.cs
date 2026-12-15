using System.Drawing.Drawing2D;
using System.Globalization;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

// DPI note: every size and position below is a DESIGN value (96 dpi). The form scales them once
// (AutoScaleMode.Dpi). Nothing here reads a font-measured size (MeasureText, PreferredHeight, Control.Height)
// at construction time, because that would be scaled a second time and break the layout on 125% / 150% screens.

/// <summary>What a form needs from any input field, whatever control is inside it (polymorphism).</summary>
public interface IFormField
{
    event EventHandler? Changed;
    bool Enabled { get; set; }
    void ShowError(string message);
    void ClearError();
    void FocusInput();
}

/// <summary>A small coloured status label (Upcoming, Active, Approved...). Fixed width, so it never depends on text metrics.</summary>
public sealed class StatusPill : RoundedPanel
{
    public const int PillWidth = 108;
    private readonly Label _label;

    public StatusPill()
    {
        CornerRadius = 13;
        Size = new Size(PillWidth, 26);
        _label = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.BodyBold };
        Controls.Add(_label);
    }

    public void SetStatus(string text, (Color Back, Color Fore) colors)
    {
        FillColor = colors.Back;
        _label.ForeColor = colors.Fore;
        _label.Text = text;
    }
}

/// <summary>A text box that only accepts a number, shows thousands separators and keeps the value in Value.</summary>
public sealed class NumberBox : TextBox
{
    private bool _formatting;

    public int Decimals { get; set; }
    public decimal Minimum { get; set; }
    public decimal Maximum { get; set; } = 1_000_000_000m;
    public event EventHandler? ValueChanged;

    public decimal Value
    {
        get => TryGetValue(out var v) ? v : 0m;
        set => SetText(Math.Clamp(value, Minimum, Maximum));
    }

    public int IntValue => (int)Math.Clamp(Value, int.MinValue, int.MaxValue);

    public bool TryGetValue(out decimal value)
        => decimal.TryParse(Text.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    private void SetText(decimal v)
    {
        _formatting = true;
        try { Text = v.ToString("N" + Decimals, CultureInfo.InvariantCulture); }
        finally { _formatting = false; }
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar)) return;
        if (Decimals > 0 && e.KeyChar == '.' && !Text.Contains('.')) return;
        e.Handled = true;
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        if (!_formatting) ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        BeginInvoke(new Action(SelectAll));
    }

    protected override void OnLeave(EventArgs e)
    {
        base.OnLeave(e);
        if (TryGetValue(out var v)) SetText(Math.Clamp(v, Minimum, Maximum));
        else if (Text.Length > 0) SetText(Minimum);
    }
}

/// <summary>A rounded "pill" tab strip (Details | Plan | History). It paints itself from its real size, so it is DPI-safe.</summary>
public sealed class SegmentedTabs : Control
{
    private string[] _items = Array.Empty<string>();
    private bool[] _enabled = Array.Empty<bool>();
    private int _selected;
    private int _hover = -1;

    public event EventHandler? SelectedIndexChanged;

    public SegmentedTabs()
    {
        DoubleBuffered = true;
        Font = Theme.BodyBold;
        Cursor = Cursors.Hand;
    }

    public void SetItems(params string[] items)
    {
        _items = items;
        _enabled = Enumerable.Repeat(true, items.Length).ToArray();
        Invalidate();
    }

    public void SetEnabled(int index, bool enabled)
    {
        if (index < 0 || index >= _enabled.Length) return;
        _enabled[index] = enabled;
        Invalidate();
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value == _selected || value < 0 || value >= _items.Length) return;
            _selected = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int IndexAt(Point p)
        => _items.Length == 0 || p.X < 0 || p.X >= Width ? -1 : Math.Min(_items.Length - 1, p.X * _items.Length / Width);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = IndexAt(e.Location);
        if (index == _hover) return;
        _hover = index;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int index = IndexAt(e.Location);
        if (index >= 0 && _enabled[index]) SelectedIndex = index;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.BackdropOf(this));
        if (_items.Length == 0 || Width < 4 || Height < 4) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var track = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2))
        using (var trackBrush = new SolidBrush(Theme.Cream))
            g.FillPath(trackBrush, track);

        int segment = Width / _items.Length;
        int pad = Math.Max(2, Height / 10);
        for (int i = 0; i < _items.Length; i++)
        {
            var rect = new Rectangle(i * segment + pad, pad, segment - 2 * pad, Height - 2 * pad - 1);
            bool selected = i == _selected;
            if (selected)
            {
                using var path = Theme.RoundedRect(rect, rect.Height / 2);
                using var brush = new SolidBrush(Theme.Navy);
                g.FillPath(brush, path);
            }
            else if (i == _hover && _enabled[i])
            {
                using var path = Theme.RoundedRect(rect, rect.Height / 2);
                using var brush = new SolidBrush(Theme.AmberSoft);
                g.FillPath(brush, path);
            }

            Color text = selected ? Color.White : _enabled[i] ? Theme.Navy : Theme.Muted;
            TextRenderer.DrawText(g, _items[i], Font, rect, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}

/// <summary>
/// One labelled input in the app's style: caption, rounded cream box that turns amber on focus and red on error,
/// and one line underneath for the error (or a muted hint). Fixed design height: StandardHeight.
/// </summary>
public sealed class FormField<T> : Panel, IFormField where T : Control
{
    private const int CaptionHeight = 20;
    private const int ShellHeight = 34;
    private const int MessageHeight = 18;

    /// <summary>Height of a normal one-line field, so forms can stack them.</summary>
    public const int StandardHeight = CaptionHeight + ShellHeight + MessageHeight;

    private static readonly Color Locked = Color.FromArgb(236, 233, 223);

    private readonly RoundedPanel _shell;
    private readonly Label _message;
    private string? _hint;
    private bool _hasError;
    private bool _focused;
    private bool _locked;

    public T Input { get; }
    public event EventHandler? Changed;

    public FormField(string caption, T input, int width, bool optional = false, int inputHeight = 0)
    {
        Input = input;
        DoubleBuffered = true;

        // caption row: the labels flow one after another, so no text width has to be measured
        var captionRow = new FlowLayoutPanel
        {
            Location = Point.Empty,
            Size = new Size(width, CaptionHeight),
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        var captionLabel = new Label
        {
            Text = caption,
            Font = Theme.BodyBold,
            ForeColor = Theme.Navy,
            AutoSize = true,
            Margin = Padding.Empty
        };
        captionRow.Controls.Add(captionLabel);
        if (optional)
        {
            captionRow.Controls.Add(new Label
            {
                Text = "optional",
                Font = Theme.Small,
                ForeColor = Theme.Muted,
                AutoSize = true,
                Margin = new Padding(6, 3, 0, 0)
            });
        }
        Controls.Add(captionRow);

        int shellHeight = inputHeight > 0 ? inputHeight + 14 : ShellHeight;
        _shell = Theme.Card(0, CaptionHeight, width, shellHeight, Theme.Cream, 10);
        CompanyFormKit.Embed(_shell, input, inputHeight);
        Controls.Add(_shell);

        _message = new Label
        {
            Font = Theme.Small,
            ForeColor = Theme.Muted,
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(2, CaptionHeight + shellHeight),
            Size = new Size(width, MessageHeight)
        };
        Controls.Add(_message);
        Size = new Size(width, CaptionHeight + shellHeight + MessageHeight);

        input.Enter += (_, _) => { _focused = true; UpdateShell(); };
        input.Leave += (_, _) => { _focused = false; UpdateShell(); };
        switch (input)
        {
            case ComboBox combo: combo.SelectedIndexChanged += OnInputChanged; break;
            case DateTimePicker picker: picker.ValueChanged += OnInputChanged; break;
            default: input.TextChanged += OnInputChanged; break;
        }
    }

    public void ShowError(string message)
    {
        _hasError = true;
        _message.ForeColor = Theme.Red;
        _message.Text = message;
        UpdateShell();
    }

    public void ClearError()
    {
        _hasError = false;
        _message.ForeColor = Theme.Muted;
        _message.Text = _hint ?? "";
        UpdateShell();
    }

    /// <summary>A muted help line under the field (shown while there is no error).</summary>
    public void ShowHint(string? text)
    {
        _hint = text;
        if (!_hasError) _message.Text = text ?? "";
    }

    /// <summary>Makes the field read-only and greyed (e.g. the registration number once it is saved).</summary>
    public void Lock(bool locked)
    {
        _locked = locked;
        if (Input is TextBox box) box.ReadOnly = locked;
        UpdateShell();
    }

    public void FocusInput() => Input.Focus();

    private void OnInputChanged(object? sender, EventArgs e)
    {
        if (_hasError) ClearError();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateShell()
    {
        Color color = !Enabled || _locked ? Locked
                    : _hasError ? Theme.RedSoft
                    : _focused ? Theme.AmberSoft
                    : Theme.Cream;
        CompanyFormKit.Tint(_shell, color);
    }

    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        if (Parent != null) BackColor = Theme.BackdropOf(this);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        UpdateShell();
    }
}