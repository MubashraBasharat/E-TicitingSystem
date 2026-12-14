using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Base class of the company screens. It gives every screen the same header, toast messages,
/// inline field errors, unsaved-changes guard and keyboard shortcuts (Ctrl+S save, Ctrl+N new, Esc close),
/// so each screen only has to describe its own layout and rules.
/// </summary>
public abstract class CompanyScreenForm : Form
{
    private readonly Dictionary<string, IFormField> _fields = new();
    private readonly RoundedPanel _toast;
    private readonly Label _toastLabel;
    private readonly System.Windows.Forms.Timer _toastTimer = new() { Interval = 3500 };
    private bool _suppressDirty;

    /// <summary>Storage used by this screen. Depends on the interface only, never on a concrete class.</summary>
    protected ICompanyPortalRepository Repo { get; }

    /// <summary>True while the form holds edits that have not been saved.</summary>
    protected bool IsDirty { get; private set; }

    protected CompanyScreenForm(string windowTitle, string breadcrumb, string heading, Size clientSize,
                                ICompanyPortalRepository? repo)
    {
        // IMPORTANT: layout must be suspended BEFORE the theme is applied (MainMenuForm and BookingForm do the same).
        // Otherwise the form is DPI-scaled while it is still empty, the controls added later are never scaled,
        // and on a 125% / 150% screen the fonts grow but the layout does not.
        // The derived form calls ResumeLayout(false) once, at the end of its constructor. It must NOT call SuspendLayout itself.
        SuspendLayout();
        Repo = repo ?? new CompanyPortalRepository();
        Theme.ApplyForm(this, windowTitle, clientSize);
        KeyPreview = true;
        Theme.AddHeader(this, breadcrumb, heading);

        _toastLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.BodyBold,
            AutoEllipsis = true
        };
        _toast = Theme.Card(clientSize.Width - 28 - 360, 28, 360, 40, Theme.GreenSoft, 14);
        _toast.Visible = false;
        _toast.Controls.Add(_toastLabel);
        Controls.Add(_toast);
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); _toast.Visible = false; };
    }

    // ---------- hooks the screens override ----------
    protected virtual void OnSaveRequested() { }
    protected virtual void OnNewRequested() { }

    /// <summary>Called when Esc is pressed. Return true if the screen handled it (e.g. closed a panel); false closes the form.</summary>
    protected virtual bool OnEscapePressed() => false;

    // ---------- fields and validation ----------
    /// <summary>Creates a themed field, adds it to the host and registers it under the model property name it edits.</summary>
    protected FormField<T> AddField<T>(Control host, string key, string caption, T input, int x, int y, int width,
                                       bool optional = false, int inputHeight = 0) where T : Control
    {
        var field = new FormField<T>(caption, input, width, optional, inputHeight) { Location = new Point(x, y) };
        host.Controls.Add(field);
        _fields[key] = field;
        field.Changed += (_, _) => MarkDirty();
        return field;
    }

    protected void ClearErrors()
    {
        foreach (var field in _fields.Values) field.ClearError();
    }

    /// <summary>Shows each error under its field. Returns true when there are no errors.</summary>
    protected bool ShowErrors(IReadOnlyCollection<FieldError> errors)
    {
        ClearErrors();
        if (errors.Count == 0) return true;

        IFormField? first = null;
        foreach (var error in errors)
        {
            if (!_fields.TryGetValue(error.Field, out var field)) continue;
            field.ShowError(error.Message);
            first ??= field;
        }

        if (first == null)
        {
            Theme.ShowError(this, errors.First().Message);
            return false;
        }
        first.FocusInput();
        Toast("Please check the highlighted fields.", true);
        return false;
    }

    /// <summary>
    /// Runs storage work. A broken business rule is shown under its field when it names one,
    /// otherwise in a message box; any other failure is reported in plain words. Returns true on success.
    /// </summary>
    protected bool TryRun(Action work)
    {
        try
        {
            work();
            return true;
        }
        catch (BusinessRuleException ex)
        {
            if (ex.Field != null && _fields.TryGetValue(ex.Field, out var field))
            {
                field.ShowError(ex.Message);
                field.FocusInput();
            }
            else
            {
                Theme.ShowError(this, ex.Message);
            }
            return false;
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, "Something went wrong: " + ex.Message);
            return false;
        }
    }

    // ---------- unsaved changes ----------
    protected void MarkDirty()
    {
        if (!_suppressDirty) IsDirty = true;
    }

    protected void ResetDirty() => IsDirty = false;

    /// <summary>Fills the form from code without counting it as a user edit.</summary>
    protected void Populate(Action fill)
    {
        _suppressDirty = true;
        try { fill(); }
        finally
        {
            _suppressDirty = false;
            IsDirty = false;
        }
    }

    protected bool ConfirmDiscard()
        => !IsDirty || Theme.Confirm(this, "You have unsaved changes. Discard them?", "Unsaved changes");

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !ConfirmDiscard()) e.Cancel = true;
        base.OnFormClosing(e);
    }

    // ---------- feedback ----------
    protected void Toast(string message, bool isError = false)
    {
        var (back, fore) = isError ? (Theme.RedSoft, Theme.Red) : (Theme.GreenSoft, Theme.Green);
        _toast.FillColor = back;
        _toastLabel.ForeColor = fore;
        _toastLabel.Text = message;
        _toast.Visible = true;
        _toast.BringToFront();
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ---------- keyboard ----------
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.S:
                OnSaveRequested();
                return true;
            case Keys.Control | Keys.N:
                OnNewRequested();
                return true;
            case Keys.Escape when ActiveControl is not ComboBox { DroppedDown: true }:
                if (!OnEscapePressed()) Close();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toastTimer.Dispose();
        base.Dispose(disposing);
    }
}