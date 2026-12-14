using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Module 2: register a new company (companyId = null) or edit an existing company's contact details.
/// A new company starts as Pending; an Admin approves it before it can create events.
/// </summary>
public class CompanyRegisterForm : CompanyScreenForm
{
    private readonly int? _companyId;

    private FormField<TextBox> _fName = null!;
    private FormField<TextBox> _fReg = null!;
    private FormField<TextBox> _fPhone = null!;
    private FormField<TextBox> _fEmail = null!;
    private RoundedPanel _formCard = null!;
    private RoundedPanel _successCard = null!;
    private Label _lblSuccess = null!;
    private RoundedButton _btnSubmit = null!;

    // edit mode: status side panel
    private StatusPill _pill = null!;
    private Label _lblStatusText = null!;
    private Label _lblRegValue = null!;
    private Label _lblSinceValue = null!;

    private CompanyRecord? _loaded;

    /// <summary>Set after a successful registration so the caller can continue with the new company.</summary>
    public int? RegisteredCompanyId { get; private set; }

    public CompanyRegisterForm(int? companyId = null, ICompanyPortalRepository? repo = null)
        : base(companyId == null ? "Register company" : "Company profile",
               companyId == null ? "Home  /  Company  /  Register" : "Home  /  Company  /  Profile",
               companyId == null ? "Register your company" : "Company profile",
               new Size(1000, 540), repo)
    {
        _companyId = companyId;

        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadCompany();
    }

    private bool IsEdit => _companyId != null;

    private void BuildUi()
    {
        if (IsEdit) BuildStatusPanel(); else BuildStepsPanel();

        // ---- the form ----
        _formCard = Theme.Card(384, 118, 588, 380);
        _fName = AddField(_formCard, nameof(CompanyRecord.CompanyName), "Company name",
            new TextBox { MaxLength = 100, PlaceholderText = "e.g. Lahore Live Events" }, 20, 20, 548);
        _fReg = AddField(_formCard, nameof(CompanyRecord.RegistrationNo), "Registration no.",
            new TextBox { MaxLength = 30, PlaceholderText = "e.g. REG-2024-015" }, 20, 92, 268);
        _fPhone = AddField(_formCard, nameof(CompanyRecord.Phone), "Phone",
            new TextBox { MaxLength = 20, PlaceholderText = "0300-1234567" }, 300, 92, 268, optional: true);
        _fEmail = AddField(_formCard, nameof(CompanyRecord.Email), "Email",
            new TextBox { MaxLength = 100, PlaceholderText = "contact@company.pk" }, 20, 164, 548, optional: true);
        _fReg.ShowHint(IsEdit ? "The registration number cannot be changed." : "Letters, numbers and dashes. Must be unique.");

        CompanyFormKit.Note(_formCard, "Customers and the platform admin use these details to reach your company.", 20, 242, 548);

        _btnSubmit = Theme.MakeButton(IsEdit ? "Save changes" : "Register company", ButtonKind.Primary, 20, 300, 268, 46);
        _btnSubmit.Click += (_, _) => Submit();
        var btnSecond = Theme.MakeButton(IsEdit ? "Close" : "Clear form", ButtonKind.Light, 300, 300, 268, 46);
        btnSecond.Click += (_, _) =>
        {
            if (IsEdit) Close();
            else ClearForm();
        };
        _formCard.Controls.Add(_btnSubmit);
        _formCard.Controls.Add(btnSecond);
        Controls.Add(_formCard);

        // ---- shown instead of the form after a successful registration ----
        _successCard = Theme.Card(384, 118, 588, 380);
        _successCard.Visible = false;
        _successCard.Controls.Add(Theme.MakeLabel("Registration submitted", Theme.Heading, Theme.Navy, 24, 28));
        _lblSuccess = new Label
        {
            Font = Theme.Body,
            ForeColor = Theme.Navy,
            AutoSize = true,
            MaximumSize = new Size(536, 0),
            Location = new Point(26, 90)
        };
        _successCard.Controls.Add(_lblSuccess);
        var done = Theme.MakeButton("Done", ButtonKind.Dark, 24, 300, 540, 46);
        done.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };
        _successCard.Controls.Add(done);
        Controls.Add(_successCard);

        AcceptButton = _btnSubmit;
    }

    /// <summary>Register mode: the three steps a company goes through.</summary>
    private void BuildStepsPanel()
    {
        var card = Theme.Card(28, 118, 340, 380, Theme.Navy, 22);
        card.Controls.Add(Theme.MakeLabel("How it works", Theme.Title, Color.White, 24, 22));

        string[,] steps =
        {
            { "Register", "Tell us who you are. It takes a minute." },
            { "Admin review", "A platform admin checks and approves your company." },
            { "Start selling", "Add venues and events, then set your ticket prices." }
        };
        for (int i = 0; i < 3; i++)
        {
            int y = 84 + i * 92;
            var badge = Theme.Card(24, y, 34, 34, Theme.Amber, 17);
            badge.Controls.Add(new Label
            {
                Text = (i + 1).ToString(),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.BodyBold,
                ForeColor = Theme.Navy
            });
            card.Controls.Add(badge);
            card.Controls.Add(Theme.MakeLabel(steps[i, 0], Theme.BodyBold, Color.White, 72, y));
            CompanyFormKit.Note(card, steps[i, 1], 72, y + 24, 240, Theme.OnNavy);
        }
        Controls.Add(card);
    }

    /// <summary>Edit mode: current approval status and key facts.</summary>
    private void BuildStatusPanel()
    {
        var card = Theme.Card(28, 118, 340, 380, Theme.Navy, 22);
        card.Controls.Add(Theme.MakeLabel("Approval status", Theme.Small, Theme.Amber, 24, 24));
        _pill = new StatusPill { Location = new Point(24, 48) };
        card.Controls.Add(_pill);
        _lblStatusText = new Label
        {
            Font = Theme.Body,
            ForeColor = Theme.OnNavy,
            AutoSize = true,
            MaximumSize = new Size(292, 0),
            Location = new Point(24, 90)
        };
        card.Controls.Add(_lblStatusText);

        card.Controls.Add(Theme.MakeLabel("Registration no.", Theme.Small, Theme.Amber, 24, 224));
        _lblRegValue = Theme.MakeLabel("", Theme.Title, Color.White, 24, 244);
        card.Controls.Add(_lblRegValue);
        card.Controls.Add(Theme.MakeLabel("Registered on", Theme.Small, Theme.Amber, 24, 296));
        _lblSinceValue = Theme.MakeLabel("", Theme.Title, Color.White, 24, 316);
        card.Controls.Add(_lblSinceValue);
        Controls.Add(card);
    }

    protected override void OnSaveRequested() => Submit();

    // ---------- data ----------
    private void LoadCompany()
    {
        if (!IsEdit) { _fName.FocusInput(); return; }

        CompanyRecord? company = null;
        if (!TryRun(() => company = Repo.GetCompany(_companyId!.Value))) return;
        if (company == null)
        {
            Theme.ShowError(this, "This company could not be found.");
            Close();
            return;
        }

        _loaded = company;
        Populate(() =>
        {
            _fName.Input.Text = company.CompanyName;
            _fReg.Input.Text = company.RegistrationNo;
            _fPhone.Input.Text = company.Phone ?? "";
            _fEmail.Input.Text = company.Email ?? "";
        });
        _fReg.Lock(true);

        _pill.SetStatus(company.Status, CompanyFormKit.CompanyStatusColors(company.Status));
        _lblRegValue.Text = company.RegistrationNo;
        _lblSinceValue.Text = company.CreatedAt.ToString("dd MMM yyyy");
        _lblStatusText.Text = company.Status switch
        {
            "Approved" => "Your company is approved. You can create venues and events and sell tickets.",
            "Pending" => "An admin has not reviewed your company yet. You can keep editing your details; events unlock after approval.",
            "Rejected" => "An admin rejected this registration. Please contact the platform admin.",
            "Suspended" => "Your company is suspended, so new events and bookings are blocked. Contact the platform admin.",
            _ => ""
        };
        _fName.FocusInput();
    }

    private void ClearForm()
    {
        if (!ConfirmDiscard()) return;
        Populate(() =>
        {
            _fName.Input.Clear();
            _fReg.Input.Clear();
            _fPhone.Input.Clear();
            _fEmail.Input.Clear();
        });
        ClearErrors();
        _fName.FocusInput();
    }

    private static string? NullIfBlank(string text) => text.Length == 0 ? null : text;

    private void Submit()
    {
        if (!_formCard.Visible) return;

        var company = new CompanyRecord
        {
            CompanyID = _companyId ?? 0,
            CompanyName = _fName.Input.Text.Trim(),
            RegistrationNo = _fReg.Input.Text.Trim(),
            Phone = NullIfBlank(_fPhone.Input.Text.Trim()),
            Email = NullIfBlank(_fEmail.Input.Text.Trim()),
            Status = _loaded?.Status ?? "Pending"
        };
        if (!ShowErrors(company.Validate())) return;

        if (IsEdit)
        {
            if (!TryRun(() => Repo.UpdateCompany(company))) return;
            ResetDirty();
            Toast("Company details saved.");
            return;
        }

        int id = 0;
        if (!TryRun(() => id = Repo.RegisterCompany(company))) return;

        RegisteredCompanyId = id;
        ResetDirty();
        _lblSuccess.Text = $"Thank you. {company.CompanyName} was registered as company #{id}.\n\n" +
                           "Its status is Pending. A platform admin will review it, and you can start creating events once it is Approved.";
        _formCard.Visible = false;
        _successCard.Visible = true;
        AcceptButton = null;
    }
}