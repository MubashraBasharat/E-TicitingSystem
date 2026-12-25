#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace SmartETicketing;

/// <summary>Register as Customer, or as Event Planner (creates a company that waits for Admin approval).</summary>
public class RegisterForm : Form
{
    private bool _planner;

    private readonly AppButton _btnCustomer;
    private readonly AppButton _btnPlanner;
    private readonly AppPanel _companyCard;
    private readonly FieldBox _name, _email, _phone, _pass, _confirm;
    private readonly FieldBox _cName, _cReg, _cEmail, _cPhone;
    private readonly Label _lblError;
    private readonly AppButton _btnCreate;

    public RegisterForm()
    {
        AppTheme.StyleForm(this, "Smart E-Ticketing - Create account");
        ClientSize = new Size(900, 660);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        Controls.Add(AppTheme.MakeLabel("Create your account.", AppTheme.Title, AppTheme.Navy, 40, 26));

        _btnCustomer = AppTheme.MakeButton("Customer", AppTheme.Navy, Color.White, AppTheme.Cream, 40, 90, 186, 40);
        _btnPlanner = AppTheme.MakeButton("Event Planner", Color.White, AppTheme.Muted, AppTheme.Cream, 234, 90, 186, 40);
        _btnCustomer.Click += (s, e) => SetPlanner(false);
        _btnPlanner.Click += (s, e) => { using var f = new SmartETicketing.Forms.CompanyRegisterForm(); f.ShowDialog(this); };
        Controls.Add(_btnCustomer);
        Controls.Add(_btnPlanner);

        // ---- personal details (left column)
        _name = AddField(this, "FULL NAME", 40, 150, 380, false, "Your full name");
        _email = AddField(this, "EMAIL", 40, 226, 380, false, "you@example.com");
        _phone = AddField(this, "PHONE (OPTIONAL)", 40, 302, 380, false, "03xx xxxxxxx");
        _pass = AddField(this, "PASSWORD", 40, 378, 380, true, "At least 8 characters, letters + numbers");
        _confirm = AddField(this, "CONFIRM PASSWORD", 40, 454, 380, true, "Type the password again");

        // ---- company details (right column, only for Event Planner)
        _companyCard = new AppPanel { Left = 460, Top = 90, Width = 400, Height = 430, FillColor = Color.White, BorderColor = AppTheme.Border, Radius = 18 };
        _companyCard.Controls.Add(AppTheme.MakeLabel("Company details", AppTheme.H2, AppTheme.Navy, 24, 20));
        _cName = AddField(_companyCard, "COMPANY NAME", 24, 70, 352, false, "e.g. Lahore Sports Events");
        _cReg = AddField(_companyCard, "REGISTRATION NO", 24, 146, 352, false, "e.g. LHR-2026-010");
        _cEmail = AddField(_companyCard, "COMPANY EMAIL (OPTIONAL)", 24, 222, 352, false, "info@company.pk");
        _cPhone = AddField(_companyCard, "COMPANY PHONE (OPTIONAL)", 24, 298, 352, false, "042xxxxxxxx");
        _companyCard.Controls.Add(AppTheme.MakeLabel("Your company stays Pending until the Admin approves it.", AppTheme.Hint, AppTheme.Muted, 24, 380, 352, 36));
        Controls.Add(_companyCard);

        _lblError = AppTheme.MakeLabel("", AppTheme.Body, AppTheme.Red, 40, 530, 820, 26);
        Controls.Add(_lblError);

        _btnCreate = AppTheme.MakeButton("Create account", AppTheme.Amber, AppTheme.Navy, AppTheme.Cream, 40, 572, 380, 50);
        _btnCreate.Click += (s, e) => Submit();
        Controls.Add(_btnCreate);
        AcceptButton = _btnCreate;

        var back = new LinkLabel { Text = "Back to login", AutoSize = true, Left = 444, Top = 588, LinkColor = AppTheme.Blue,
                                   ActiveLinkColor = AppTheme.Navy, BackColor = Color.Transparent };
        back.Click += (s, e) => Close();
        Controls.Add(back);

        SetPlanner(false);
    }

    private static FieldBox AddField(Control parent, string caption, int x, int y, int w, bool password, string placeholder)
    {
        parent.Controls.Add(AppTheme.MakeLabel(caption, AppTheme.Small, AppTheme.Muted, x + 2, y));
        var box = new FieldBox(password, placeholder) { Left = x, Top = y + 20, Width = w };
        parent.Controls.Add(box);
        return box;
    }

    private void SetPlanner(bool planner)
    {
        _planner = planner;
        AppTheme.SetPill(_btnCustomer, !planner);
        AppTheme.SetPill(_btnPlanner, planner);
        _companyCard.Visible = planner;
        _lblError.Text = "";
    }

    private void Submit()
    {
        _lblError.Text = "";
        string name = _name.Input.Text.Trim();
        string email = _email.Input.Text.Trim();
        string phone = _phone.Input.Text.Trim();
        string pass = _pass.Input.Text;

        if (name.Length < 3) { _lblError.Text = "Please enter your full name."; return; }
        if (!Validators.IsEmail(email)) { _lblError.Text = "Please enter a valid email address."; return; }
        if (!Validators.IsPhone(phone)) { _lblError.Text = "Phone may contain only digits, + and - (7 to 20 characters)."; return; }
        string? problem = Validators.PasswordProblem(pass);
        if (problem != null) { _lblError.Text = problem; return; }
        if (pass != _confirm.Input.Text) { _lblError.Text = "The two passwords are not the same."; return; }

        try
        {
            if (_planner)
            {
                string cName = _cName.Input.Text.Trim();
                string cReg = _cReg.Input.Text.Trim();
                string cPhone = _cPhone.Input.Text.Trim();
                if (cName.Length < 2) { _lblError.Text = "Please enter the company name."; return; }
                if (cReg.Length < 3) { _lblError.Text = "Please enter the company registration number."; return; }
                if (_cEmail.Input.Text.Trim().Length > 0 && !Validators.IsEmail(_cEmail.Input.Text)) { _lblError.Text = "The company email is not valid."; return; }
                if (!Validators.IsPhone(cPhone)) { _lblError.Text = "The company phone is not valid."; return; }

                if (!OtpVerifyForm.Verify(this, email, "Verify your email"))
                {
                    _lblError.Text = "Email was not verified, so the account was not created.";
                    return;
                }

                UserRepository.RegisterPlanner(cName, cReg, _cEmail.Input.Text, cPhone, name, email, pass, phone);
                MessageBox.Show("Your company was registered and is waiting for Admin approval.\nYou can login now with the Event Planner option.",
                                "Registered", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                if (!OtpVerifyForm.Verify(this, email, "Verify your email"))
                {
                    _lblError.Text = "Email was not verified, so the account was not created.";
                    return;
                }

                UserRepository.RegisterCustomer(name, email, pass, phone);
                MessageBox.Show("Your account is ready. You can login now.", "Registered",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            Close();
        }
        catch (InvalidOperationException ex) { _lblError.Text = ex.Message; }
        catch (Exception ex) { _lblError.Text = "Could not register: " + ex.Message; }
    }
}
