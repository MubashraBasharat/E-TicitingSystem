#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>My profile: edit name / phone and change the password.</summary>
public class ProfileForm : Form
{
    private readonly User _user;
    private readonly FieldBox _name, _email, _phone, _role;
    private readonly FieldBox _current, _new, _confirm;
    private readonly Label _msgProfile, _msgPassword;

    public ProfileForm()
    {
        _user = AppSession.CurrentUser!;
        AppTheme.StyleForm(this, "My profile");
        ClientSize = new Size(900, 580);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        Controls.Add(AppTheme.MakeLabel("My profile", AppTheme.Title, AppTheme.Navy, 40, 26));
        Controls.Add(AppTheme.MakeLabel(_user.DisplayRole + (_user.CompanyName.Length > 0 ? "  ·  " + _user.CompanyName : ""),
                                        AppTheme.Body, AppTheme.Muted, 43, 78));

        var close = AppTheme.MakeButton("Close", Color.White, AppTheme.Navy, AppTheme.Cream, 760, 34, 100, 40);
        close.BorderColor = AppTheme.Border;
        close.Click += (s, e) => Close();
        Controls.Add(close);

        // ---- details card
        var card1 = new AppPanel { Left = 40, Top = 120, Width = 400, Height = 420, FillColor = Color.White, BorderColor = AppTheme.Border, Radius = 18 };
        card1.Controls.Add(AppTheme.MakeLabel("Details", AppTheme.H2, AppTheme.Navy, 24, 20));
        _name = Field(card1, "FULL NAME", 24, 64, false);
        _email = Field(card1, "EMAIL (CANNOT BE CHANGED)", 24, 136, false);
        _phone = Field(card1, "PHONE", 24, 208, false);
        _role = Field(card1, "ROLE", 24, 280, false);
        _name.Input.Text = _user.FullName;
        _email.Input.Text = _user.Email;
        _phone.Input.Text = _user.Phone;
        _role.Input.Text = _user.DisplayRole;
        _email.Input.ReadOnly = true;
        _role.Input.ReadOnly = true;
        var save = AppTheme.MakeButton("Save changes", AppTheme.Amber, AppTheme.Navy, Color.White, 24, 356, 352, 44);
        save.Click += (s, e) => SaveProfile();
        card1.Controls.Add(save);
        _msgProfile = AppTheme.MakeLabel("", AppTheme.Hint, AppTheme.Green, 24, 330, 352, 22);
        card1.Controls.Add(_msgProfile);
        Controls.Add(card1);

        // ---- password card
        var card2 = new AppPanel { Left = 460, Top = 120, Width = 400, Height = 420, FillColor = Color.White, BorderColor = AppTheme.Border, Radius = 18 };
        card2.Controls.Add(AppTheme.MakeLabel("Change password", AppTheme.H2, AppTheme.Navy, 24, 20));
        _current = Field(card2, "CURRENT PASSWORD", 24, 64, true);
        _new = Field(card2, "NEW PASSWORD", 24, 136, true);
        _confirm = Field(card2, "CONFIRM NEW PASSWORD", 24, 208, true);
        _msgPassword = AppTheme.MakeLabel("", AppTheme.Hint, AppTheme.Red, 24, 290, 352, 40);
        card2.Controls.Add(_msgPassword);
        var change = AppTheme.MakeButton("Change password", AppTheme.Navy, Color.White, Color.White, 24, 356, 352, 44);
        change.Click += (s, e) => ChangePassword();
        card2.Controls.Add(change);
        Controls.Add(card2);
    }

    private static FieldBox Field(Control parent, string caption, int x, int y, bool password)
    {
        parent.Controls.Add(AppTheme.MakeLabel(caption, AppTheme.Small, AppTheme.Muted, x + 2, y));
        var box = new FieldBox(password) { Left = x, Top = y + 20, Width = 352 };
        parent.Controls.Add(box);
        return box;
    }

    private void SaveProfile()
    {
        _msgProfile.ForeColor = AppTheme.Red;
        string name = _name.Input.Text.Trim();
        string phone = _phone.Input.Text.Trim();
        if (name.Length < 3) { _msgProfile.Text = "Please enter your full name."; return; }
        if (!Validators.IsPhone(phone)) { _msgProfile.Text = "Phone is not valid."; return; }
        try
        {
            UserRepository.UpdateProfile(_user.UserID, name, phone);
            _user.FullName = name;
            _user.Phone = phone;
            _msgProfile.ForeColor = AppTheme.Green;
            _msgProfile.Text = "Saved.";
        }
        catch (Exception ex) { _msgProfile.Text = ex.Message; }
    }

    private void ChangePassword()
    {
        _msgPassword.ForeColor = AppTheme.Red;
        string? problem = Validators.PasswordProblem(_new.Input.Text);
        if (_current.Input.Text.Length == 0) { _msgPassword.Text = "Enter your current password."; return; }
        if (problem != null) { _msgPassword.Text = problem; return; }
        if (_new.Input.Text != _confirm.Input.Text) { _msgPassword.Text = "The two new passwords are not the same."; return; }
        try
        {
            string? error = UserRepository.ChangePassword(_user.UserID, _current.Input.Text, _new.Input.Text);
            if (error != null) { _msgPassword.Text = error; return; }
            _current.Input.Clear(); _new.Input.Clear(); _confirm.Input.Clear();
            _msgPassword.ForeColor = AppTheme.Green;
            _msgPassword.Text = "Password changed.";
        }
        catch (Exception ex) { _msgPassword.Text = ex.Message; }
    }
}
