using System.Text.RegularExpressions;
using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Module 2: register a new company (companyId = null) or edit an existing company's details.
/// A new company starts as Pending; an Admin approves it before it can create events.
/// </summary>
public class CompanyRegisterForm : Form
{
    private readonly int? _companyId;
    private readonly CompanyPortalRepository _repo = new();

    private readonly TextBox _txtName = new();
    private readonly TextBox _txtRegNo = new();
    private readonly TextBox _txtEmail = new();
    private readonly TextBox _txtPhone = new();
    private RoundedPanel _statusCard = null!;
    private Label _lblStatusTitle = null!;
    private Label _lblStatusText = null!;
    private RoundedButton _btnSubmit = null!;

    /// <summary>Set after a successful registration so the caller can continue with the new company.</summary>
    public int? RegisteredCompanyId { get; private set; }

    public CompanyRegisterForm(int? companyId = null)
    {
        _companyId = companyId;

        SuspendLayout();
        Theme.ApplyForm(this, companyId == null ? "Register company" : "Company profile", new Size(820, 580));
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadCompany();
    }

    private bool IsEdit => _companyId != null;

    private void BuildUi()
    {
        Theme.AddHeader(this,
            IsEdit ? "Home  /  Company  /  Profile" : "Home  /  Company  /  Register",
            IsEdit ? "Company profile" : "Register your company");

        var card = Theme.Card(28, 124, 764, 420);

        _txtName.MaxLength = 100;
        _txtName.PlaceholderText = "e.g. Lahore Live Events";
        CompanyFormKit.Field(card, "Company name *", _txtName, 24, 24, 340);

        _txtRegNo.MaxLength = 30;
        _txtRegNo.PlaceholderText = "e.g. REG-2024-015";
        CompanyFormKit.Field(card, "Registration number *", _txtRegNo, 380, 24, 360);
        CompanyFormKit.Note(card, "Letters, numbers and dashes. Must be unique.", 380, 80, 360);

        _txtEmail.MaxLength = 100;
        _txtEmail.PlaceholderText = "contact@company.pk";
        CompanyFormKit.Field(card, "Contact email", _txtEmail, 24, 116, 340);

        _txtPhone.MaxLength = 20;
        _txtPhone.PlaceholderText = "0300-1234567";
        CompanyFormKit.Field(card, "Contact phone", _txtPhone, 380, 116, 360);
        CompanyFormKit.Note(card, "Email and phone are optional but help customers reach you.", 24, 172, 716);

        // status strip: explains what happens next / shows the current status
        _statusCard = Theme.Card(24, 212, 716, 100, Theme.AmberSoft, 14);
        _lblStatusTitle = Theme.MakeLabel("", Theme.BodyBold, Theme.AmberText, 20, 14);
        _lblStatusText = new Label
        {
            Font = Theme.Body,
            ForeColor = Theme.AmberText,
            AutoSize = true,
            MaximumSize = new Size(676, 0),
            Location = new Point(20, 42)
        };
        _statusCard.Controls.Add(_lblStatusTitle);
        _statusCard.Controls.Add(_lblStatusText);
        card.Controls.Add(_statusCard);

        _btnSubmit = Theme.MakeButton(IsEdit ? "Save changes" : "Register company", ButtonKind.Primary, 24, 340, 350, 48);
        _btnSubmit.Click += (_, _) => Submit();
        card.Controls.Add(_btnSubmit);

        var btnClose = Theme.MakeButton(IsEdit ? "Close" : "Clear form", ButtonKind.Light, 390, 340, 350, 48);
        btnClose.Click += (_, _) =>
        {
            if (IsEdit) Close();
            else ClearForm();
        };
        card.Controls.Add(btnClose);

        Controls.Add(card);
        ShowStatus(IsEdit ? "" : "Pending");
    }

    private void LoadCompany()
    {
        if (!IsEdit) return;
        try
        {
            var c = _repo.GetCompany(_companyId!.Value);
            if (c == null)
            {
                Theme.ShowError(this, "This company could not be found.");
                Close();
                return;
            }
            _txtName.Text = c.CompanyName;
            _txtRegNo.Text = c.RegistrationNo;
            _txtRegNo.ReadOnly = true;            // the registration number identifies the company and is not editable
            _txtEmail.Text = c.Email ?? "";
            _txtPhone.Text = c.Phone ?? "";
            ShowStatus(c.Status);
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }

    private void ShowStatus(string status)
    {
        var (back, fore) = status == "" ? (Theme.AmberSoft, Theme.AmberText) : CompanyFormKit.CompanyStatusColors(status);
        _statusCard.FillColor = back;
        _lblStatusTitle.ForeColor = fore;
        _lblStatusText.ForeColor = fore;

        (_lblStatusTitle.Text, _lblStatusText.Text) = status switch
        {
            "Pending" when IsEdit => ("Status: Pending approval", "An admin has not reviewed your company yet. You can edit your details meanwhile; events unlock after approval."),
            "Approved"  => ("Status: Approved", "Your company is approved. You can create venues, events and sell tickets."),
            "Rejected"  => ("Status: Rejected", "An admin rejected this registration. Please contact the platform admin."),
            "Suspended" => ("Status: Suspended", "Your company is suspended, so new events and bookings are blocked. Contact the platform admin."),
            _           => ("What happens next", "After you register, your company is Pending. A platform admin reviews it. " +
                            "Once it is Approved you can create events and sell tickets.")
        };
    }

    private void ClearForm()
    {
        _txtName.Clear();
        _txtRegNo.Clear();
        _txtEmail.Clear();
        _txtPhone.Clear();
        _txtName.Focus();
    }

    private void Submit()
    {
        string name = _txtName.Text.Trim();
        string regNo = _txtRegNo.Text.Trim();
        string email = _txtEmail.Text.Trim();
        string phone = _txtPhone.Text.Trim();

        if (name.Length < 2)
        { CompanyFormKit.Fail(this, _txtName, "Please enter the company name (at least 2 characters)."); return; }
        if (!Regex.IsMatch(regNo, @"^[A-Za-z0-9\-/]{3,30}$"))
        { CompanyFormKit.Fail(this, _txtRegNo, "The registration number needs 3 to 30 letters, numbers or dashes."); return; }
        if (email.Length > 0 && !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        { CompanyFormKit.Fail(this, _txtEmail, "That email address does not look right. Example: name@company.pk"); return; }
        if (phone.Length > 0 && !Regex.IsMatch(phone, @"^[0-9+\-\s()]{7,20}$"))
        { CompanyFormKit.Fail(this, _txtPhone, "Enter a phone number with 7 to 20 digits (spaces, + and - are fine)."); return; }

        _btnSubmit.Enabled = false;
        try
        {
            var company = new CompanyRecord
            {
                CompanyID = _companyId ?? 0,
                CompanyName = name,
                RegistrationNo = regNo,
                Email = email.Length > 0 ? email : null,
                Phone = phone.Length > 0 ? phone : null
            };

            if (IsEdit)
            {
                _repo.UpdateCompany(company);
                Theme.ShowInfo(this, "Company details saved.");
            }
            else
            {
                RegisteredCompanyId = _repo.RegisterCompany(company);
                Theme.ShowInfo(this, $"Registration submitted (company #{RegisteredCompanyId}).\n\n" +
                                     "Your company is Pending. You can start using the dashboard once an admin approves it.");
                DialogResult = DialogResult.OK;
                Close();
            }
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
        finally
        {
            _btnSubmit.Enabled = true;
        }
    }
}