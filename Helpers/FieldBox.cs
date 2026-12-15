#nullable enable
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Rounded white input box. Use .Input to read / write the text.</summary>
public class FieldBox : AppPanel
{
    public TextBox Input { get; }

    public FieldBox(bool password = false, string placeholder = "")
    {
        Radius = 10;
        FillColor = Color.White;
        BorderColor = AppTheme.Border;
        Height = 42;
        Input = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = AppTheme.Body,
            BackColor = Color.White,
            ForeColor = AppTheme.Navy,
            UseSystemPasswordChar = password,
            PlaceholderText = placeholder
        };
        Controls.Add(Input);
        Resize += (s, e) => PlaceInput();
        Click += (s, e) => Input.Focus();
        PlaceInput();
    }

    private void PlaceInput()
    {
        Input.Left = 12;
        Input.Width = Math.Max(20, Width - 24);
        Input.Top = Math.Max(0, (Height - Input.PreferredHeight) / 2);
    }
}
