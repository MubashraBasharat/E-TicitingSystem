using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>
/// Module 2. Register mode (companyId = null): the company details and the manager's login are saved together,
/// the company starts as Pending and appears in the admin's review queue.
/// Profile mode (companyId given): the company edits what customers see and what the admin reviews.
/// A rejected company that saves its profile goes back to Pending (the admin reviews it again).
/// </summary>
public class CompanyRegisterForm : CompanyScreenForm
{
    private const int TabProfile = 0, TabContact = 1, TabAdmin = 2, TabAccount = 3;
    private const string TypePrompt = "Select a type";

    private readonly int? _companyId;
    private readonly Dictionary<string, int> _tabOf = new();

    private Panel[] _panes = null!;
    private SegmentedTabs _tabs = null!;

    // profile tab
    private FormField<TextBox> _fName = null!;
    private FormField<ComboBox> _fType = null!;
    private FormField<TextBox> _fCity = null!;
    private FormField<TextBox> _fAbout = null!;
    private Label _lblChars = null!;
    // contact tab
    private FormField<TextBox> _fPhone = null!;
    private FormField<TextBox> _fEmail = null!;
    private FormField<TextBox> _fWebsite = null!;
    private FormField<TextBox> _fAddress = null!;
    // admin tab
    private FormField<TextBox> _fReg = null!;
    private FormField<TextBox> _fTax = null!;
    private FormField<TextBox> _fPerson = null!;
    private FormField<TextBox> _fPersonPhone = null!;
    // login tab (register mode only)
    private FormField<TextBox> _mName = null!;
    private FormField<TextBox> _mPhone = null!;
    private FormField<TextBox> _mEmail = null!;
    private FormField<TextBox> _mPass = null!;
    private FormField<TextBox> _mConfirm = null!;

    private RoundedPanel _formCard = null!;
    private RoundedPanel _successCard = null!;
    private Label _lblSuccess = null!;
    private RoundedButton _btnSubmit = null!;

    // profile mode: the left card
    private StatusPill _pill = null!;
    private Label _lblStatusText = null!;
    private RoundedPanel _noteBanner = null!;
    private Label _noteLabel = null!;
    private Label _prevName = null!;
    private Label _prevMeta = null!;
    private Label _prevAbout = null!;
    private Label _prevContact = null!;
    private Label _prevWeb = null!;
    private Label _lblPercent = null!;
    private RoundedPanel _barTrack = null!;
    private RoundedPanel _barFill = null!;

    private CompanyRecord? _loaded;

    /// <summary>Set after a successful registration so the caller can continue with the new company.</summary>
    public int? RegisteredCompanyId { get; private set; }

    public CompanyRegisterForm(int? companyId = null, ICompanyPortalRepository? repo = null)
        : base(companyId == null ? "Register company" : "Company profile",
               companyId == null ? "Home  /  Company  /  Register" : "Home  /  Company  /  Profile",
               companyId == null ? "Register your company" : "Company profile",
               new Size(1000, 580), repo ?? CompanyPortal.Repository(companyId))
    {
        _companyId = companyId;
        BuildUi();
        Populate(() => _fType.Input.SelectedIndex = 0);        // show "Select a type" without counting it as an edit
        ResumeLayout(false);
        Shown += (_, _) => LoadCompany();
    }

    private bool IsEdit => _companyId != null;

    // =====================================================================================
    //  layout
    // =====================================================================================
    private void BuildUi()
    {
        if (IsEdit) BuildStatusPanel(); else BuildStepsPanel();

        _formCard = Theme.Card(384, 118, 588, 440);
        var main = new Panel { Bounds = new Rectangle(10, 10, 568, 420), BackColor = Color.White };
        _formCard.Controls.Add(main);

        _tabs = new SegmentedTabs { Bounds = new Rectangle(10, 4, IsEdit ? 372 : 496, 38) };
        _tabs.SetItems(IsEdit ? new[] { "Profile", "Contact", "Admin details" }
                              : new[] { "Profile", "Contact", "Admin details", "Your login" });
        _tabs.SelectedIndexChanged += (_, _) => ShowTab();
        main.Controls.Add(_tabs);

        _panes = new Panel[IsEdit ? 3 : 4];
        for (int i = 0; i < _panes.Length; i++)
        {
            _panes[i] = new Panel { Bounds = new Rectangle(10, 52, 548, 296), BackColor = Color.White, Visible = i == 0 };
            main.Controls.Add(_panes[i]);
        }

        BuildProfilePane();
        BuildContactPane();
        BuildAdminPane();
        if (!IsEdit) BuildAccountPane();

        _btnSubmit = Theme.MakeButton(IsEdit ? "Save changes" : "Register company", ButtonKind.Primary, 10, 364, 266, 46);
        _btnSubmit.Click += (_, _) => Submit();
        var second = Theme.MakeButton(IsEdit ? "Close" : "Clear form", ButtonKind.Light, 288, 364, 266, 46);
        second.Click += (_, _) =>
        {
            if (IsEdit) Close();
            else ClearForm();
        };
        main.Controls.Add(_btnSubmit);
        main.Controls.Add(second);
        Controls.Add(_formCard);

        // shown instead of the form after a successful registration
        _successCard = Theme.Card(384, 118, 588, 440);
        _successCard.Visible = false;
        _successCard.Controls.Add(Theme.MakeLabel("Request sent", Theme.Heading, Theme.Navy, 24, 28));
        _lblSuccess = new Label
        {
            Font = Theme.Body,
            ForeColor = Theme.Navy,
            AutoSize = true,
            MaximumSize = new Size(536, 0),
            Location = new Point(26, 92)
        };
        _successCard.Controls.Add(_lblSuccess);
        var done = Theme.MakeButton("Done", ButtonKind.Dark, 24, 370, 540, 46);
        done.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };
        _successCard.Controls.Add(done);
        Controls.Add(_successCard);

        if (IsEdit)
        {
            foreach (var field in new IFormField[] { _fName, _fType, _fCity, _fAbout, _fPhone, _fEmail, _fWebsite,
                                                     _fAddress, _fTax, _fPerson, _fPersonPhone })
                field.Changed += (_, _) => UpdatePreview();
        }
    }

    /// <summary>Adds a field to a tab and remembers which tab it is on (so an error can switch to it).</summary>
    private FormField<T> Add<T>(int tab, string key, string caption, T input, int x, int y, int width,
                                bool optional = false, int inputHeight = 0) where T : Control
    {
        _tabOf[key] = tab;
        return AddField(_panes[tab], key, caption, input, x, y, width, optional, inputHeight);
    }

    private void BuildProfilePane()
    {
        _fName = Add(TabProfile, nameof(CompanyRecord.CompanyName), "Company name",
            new TextBox { MaxLength = 100, PlaceholderText = "e.g. Lahore Live Events" }, 0, 0, 548);
        _fType = Add(TabProfile, nameof(CompanyRecord.CompanyType), "Company type",
            new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 0, 72, 264);
        _fType.Input.Items.Add(TypePrompt);
        _fType.Input.Items.AddRange(PortalRules.CompanyTypes);
        _fCity = Add(TabProfile, nameof(CompanyRecord.City), "City",
            new TextBox { MaxLength = 50, PlaceholderText = "e.g. Lahore" }, 284, 72, 264);
        _fAbout = Add(TabProfile, nameof(CompanyRecord.Description), "About your company",
            new TextBox { Multiline = true, MaxLength = PortalRules.MaxDescription, ScrollBars = ScrollBars.Vertical },
            0, 144, 548, optional: true, inputHeight: 72);
        _fAbout.ShowHint("Customers read this next to your events.");

        _lblChars = Theme.MakeLabel($"0 / {PortalRules.MaxDescription}", Theme.Small, Theme.Muted, 466, 147);
        _panes[TabProfile].Controls.Add(_lblChars);
        _lblChars.BringToFront();
        _fAbout.Input.TextChanged += (_, _) => _lblChars.Text = $"{_fAbout.Input.TextLength} / {PortalRules.MaxDescription}";
    }

    private void BuildContactPane()
    {
        _fPhone = Add(TabContact, nameof(CompanyRecord.Phone), "Phone",
            new TextBox { MaxLength = 20, PlaceholderText = "042-1234567" }, 0, 0, 264, optional: true);
        _fEmail = Add(TabContact, nameof(CompanyRecord.Email), "E-mail",
            new TextBox { MaxLength = 100, PlaceholderText = "info@company.pk" }, 284, 0, 264, optional: true);
        _fWebsite = Add(TabContact, nameof(CompanyRecord.Website), "Website",
            new TextBox { MaxLength = 150, PlaceholderText = "www.company.pk" }, 0, 72, 548, optional: true);
        _fAddress = Add(TabContact, nameof(CompanyRecord.Address), "Address",
            new TextBox { Multiline = true, MaxLength = 200, ScrollBars = ScrollBars.Vertical },
            0, 144, 548, optional: true, inputHeight: 44);
        _fAddress.ShowHint("Customers see the phone, e-mail, website and address.");
    }

    private void BuildAdminPane()
    {
        _fReg = Add(TabAdmin, nameof(CompanyRecord.RegistrationNo), "Registration no.",
            new TextBox { MaxLength = 30, PlaceholderText = "e.g. REG-2024-015" }, 0, 0, 264);
        _fReg.ShowHint(IsEdit ? "This cannot be changed." : "Must be unique.");
        _fTax = Add(TabAdmin, nameof(CompanyRecord.TaxNumber), "Tax number (NTN)",
            new TextBox { MaxLength = 20, PlaceholderText = "e.g. 1234567-8" }, 284, 0, 264, optional: true);
        _fPerson = Add(TabAdmin, nameof(CompanyRecord.ContactPerson), "Contact person",
            new TextBox { MaxLength = 100, PlaceholderText = "Who can the admin call?" }, 0, 72, 264);
        _fPersonPhone = Add(TabAdmin, nameof(CompanyRecord.ContactPhone), "Contact phone",
            new TextBox { MaxLength = 20, PlaceholderText = "0300-1234567" }, 284, 72, 264);
        CompanyFormKit.Note(_panes[TabAdmin],
            "Only the platform admin sees these details. They are used to check that your company is genuine before it is approved.",
            0, 156, 548);
    }

    private void BuildAccountPane()
    {
        _mName = Add(TabAccount, ManagerFields.Name, "Your full name",
            new TextBox { MaxLength = 100, PlaceholderText = "The company manager" }, 0, 0, 264);
        _mPhone = Add(TabAccount, ManagerFields.Phone, "Your phone",
            new TextBox { MaxLength = 20, PlaceholderText = "0300-1234567" }, 284, 0, 264, optional: true);
        _mEmail = Add(TabAccount, ManagerFields.Email, "Your e-mail",
            new TextBox { MaxLength = 100, PlaceholderText = "you sign in with this address" }, 0, 72, 548);
        _mPass = Add(TabAccount, ManagerFields.Password, "Password",
            new TextBox { MaxLength = 64, UseSystemPasswordChar = true }, 0, 144, 264);
        _mPass.ShowHint("8+ characters, a letter and a number");
        _mConfirm = Add(TabAccount, ManagerFields.Confirm, "Confirm password",
            new TextBox { MaxLength = 64, UseSystemPasswordChar = true }, 284, 144, 264);
    }

    /// <summary>Register mode: the three steps a company goes through.</summary>
    private void BuildStepsPanel()
    {
        var card = Theme.Card(28, 118, 340, 440, Theme.Navy, 22);
        card.Controls.Add(Theme.MakeLabel("How it works", Theme.Title, Color.White, 24, 22));

        string[,] steps =
        {
            { "Register", "Fill in your profile, the admin details and a login. It takes about three minutes." },
            { "Admin review", "A platform admin checks your details and approves your company." },
            { "Start selling", "Add venues and events, then set your ticket prices and refund rules." }
        };
        for (int i = 0; i < 3; i++)
        {
            int y = 88 + i * 104;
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
            CompanyFormKit.Note(card, steps[i, 1], 72, y + 24, 244, Theme.OnNavy);
        }
        Controls.Add(card);
    }

    /// <summary>Profile mode: approval status, the admin's note and a preview of what customers see.</summary>
    private void BuildStatusPanel()
    {
        var card = Theme.Card(28, 118, 340, 440, Theme.Navy, 22);
        card.Controls.Add(Theme.MakeLabel("Approval status", Theme.Small, Theme.Amber, 24, 18));
        _pill = new StatusPill { Location = new Point(24, 40) };
        card.Controls.Add(_pill);
        _lblStatusText = new Label
        {
            Font = Theme.Body,
            ForeColor = Theme.OnNavy,
            AutoSize = true,
            MaximumSize = new Size(292, 0),
            Location = new Point(24, 76)
        };
        card.Controls.Add(_lblStatusText);
        _noteBanner = CompanyFormKit.Banner(card, "", Theme.RedSoft, Theme.Red, 24, 148, 292, 56);
        _noteLabel = (Label)_noteBanner.Controls[0];
        _noteBanner.Visible = false;

        card.Controls.Add(Theme.MakeLabel("Customers will see", Theme.Small, Theme.Amber, 24, 218));
        _prevName = FixedLabel(card, Theme.Title, Color.White, 24, 238, 292, 28);
        _prevMeta = FixedLabel(card, Theme.Small, Theme.OnNavy, 24, 268, 292, 18);
        _prevAbout = FixedLabel(card, Theme.Body, Theme.OnNavy, 24, 290, 292, 54);
        _prevContact = FixedLabel(card, Theme.Small, Theme.OnNavy, 24, 348, 292, 18);
        _prevWeb = FixedLabel(card, Theme.Small, Theme.Amber, 24, 368, 292, 18);

        card.Controls.Add(Theme.MakeLabel("Profile completeness", Theme.Small, Theme.Amber, 24, 396));
        _lblPercent = Theme.MakeLabel("0%", Theme.Small, Color.White, 282, 396);
        card.Controls.Add(_lblPercent);
        _barTrack = Theme.Card(24, 418, 292, 10, Theme.NavySoft, 5);
        _barFill = Theme.Card(24, 418, 0, 10, Theme.Amber, 5);
        card.Controls.Add(_barTrack);
        card.Controls.Add(_barFill);
        _barFill.BringToFront();
        Controls.Add(card);
    }

    private static Label FixedLabel(Control host, Font font, Color color, int x, int y, int width, int height)
    {
        var label = new Label
        {
            Font = font,
            ForeColor = color,
            AutoSize = false,
            AutoEllipsis = true,
            Bounds = new Rectangle(x, y, width, height)
        };
        host.Controls.Add(label);
        return label;
    }

    private void ShowTab()
    {
        for (int i = 0; i < _panes.Length; i++) _panes[i].Visible = i == _tabs.SelectedIndex;
    }

    private int TabOf(string field) => _tabOf.TryGetValue(field, out var tab) ? tab : 0;

    protected override void OnSaveRequested() => Submit();

    // =====================================================================================
    //  data
    // =====================================================================================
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
            _fType.Input.SelectedItem = company.CompanyType;
            _fCity.Input.Text = company.City;
            _fAbout.Input.Text = company.Description ?? "";
            _fPhone.Input.Text = company.Phone ?? "";
            _fEmail.Input.Text = company.Email ?? "";
            _fWebsite.Input.Text = company.Website ?? "";
            _fAddress.Input.Text = company.Address ?? "";
            _fReg.Input.Text = company.RegistrationNo;
            _fTax.Input.Text = company.TaxNumber ?? "";
            _fPerson.Input.Text = company.ContactPerson;
            _fPersonPhone.Input.Text = company.ContactPhone;
        });
        _fReg.Lock(true);                       // the registration number identifies the company
        ClearErrors();
        ShowStatus(company);
        UpdatePreview();
        _btnSubmit.Text = company.Status == "Rejected" ? "Save and send for review" : "Save changes";
        _fName.FocusInput();
    }

    private void ShowStatus(CompanyRecord company)
    {
        _pill.SetStatus(company.Status, CompanyFormKit.CompanyStatusColors(company.Status));
        string reviewed = company.ReviewedAt == null ? "" : $" Reviewed on {company.ReviewedAt:dd MMM yyyy}.";
        _lblStatusText.Text = company.Status switch
        {
            "Approved" => "Customers can find your company and book your events." + reviewed,
            "Pending" => "Waiting for the platform admin to review your company. You can improve your profile meanwhile.",
            "Rejected" => "The admin did not approve this request. Fix what the note says and save: it goes back for review." + reviewed,
            "Suspended" => "Your company is suspended, so new events and bookings are blocked." + reviewed,
            _ => ""
        };
        _noteBanner.Visible = !string.IsNullOrWhiteSpace(company.ReviewNote)
                              && (company.Status is "Rejected" or "Suspended");
        _noteLabel.Text = "Admin note: " + company.ReviewNote;
    }

    /// <summary>Live preview of the public profile and the completeness bar (profile mode).</summary>
    private void UpdatePreview()
    {
        var company = ReadCompany();
        _prevName.Text = company.CompanyName.Length > 0 ? company.CompanyName : "Your company name";

        var meta = new List<string>();
        if (PortalRules.CompanyTypes.Contains(company.CompanyType) && company.CompanyType != "Other") meta.Add(company.CompanyType);
        if (company.City.Length > 0) meta.Add(company.City);
        _prevMeta.Text = string.Join("  |  ", meta);

        _prevAbout.Text = string.IsNullOrWhiteSpace(company.Description)
            ? "Add a short description so customers know who you are."
            : company.Description;
        _prevContact.Text = string.Join("  |  ", new[] { company.Phone, company.Email }.Where(x => !string.IsNullOrWhiteSpace(x)));
        _prevWeb.Text = company.Website ?? "";

        int percent = company.ProfileCompleteness;
        _lblPercent.Text = percent + "%";
        _barFill.FillColor = percent >= 80 ? Theme.Green : Theme.Amber;
        _barFill.Width = (int)(_barTrack.Width * percent / 100.0);
        _barFill.Visible = _barFill.Width >= 4;
    }

    private static string? NullIfBlank(string text) => text.Length == 0 ? null : text;

    private CompanyRecord ReadCompany() => new()
    {
        CompanyID = _companyId ?? 0,
        CompanyName = _fName.Input.Text.Trim(),
        RegistrationNo = _fReg.Input.Text.Trim(),
        CompanyType = _fType.Input.SelectedItem as string ?? "",
        City = _fCity.Input.Text.Trim(),
        Address = NullIfBlank(_fAddress.Input.Text.Trim()),
        Phone = NullIfBlank(_fPhone.Input.Text.Trim()),
        Email = NullIfBlank(_fEmail.Input.Text.Trim()),
        Website = NullIfBlank(_fWebsite.Input.Text.Trim()),
        Description = NullIfBlank(_fAbout.Input.Text.Trim()),
        TaxNumber = NullIfBlank(_fTax.Input.Text.Trim()),
        ContactPerson = _fPerson.Input.Text.Trim(),
        ContactPhone = _fPersonPhone.Input.Text.Trim(),
        Status = _loaded?.Status ?? "Pending"
    };

    private ManagerAccount ReadManager() => new()
    {
        FullName = _mName.Input.Text.Trim(),
        Email = _mEmail.Input.Text.Trim(),
        Phone = NullIfBlank(_mPhone.Input.Text.Trim()),
        Password = _mPass.Input.Text
    };

    private IEnumerable<FormField<TextBox>> TextFields()
    {
        var fields = new List<FormField<TextBox>>
        {
            _fName, _fCity, _fAbout, _fPhone, _fEmail, _fWebsite, _fAddress, _fReg, _fTax, _fPerson, _fPersonPhone
        };
        if (!IsEdit) fields.AddRange(new[] { _mName, _mPhone, _mEmail, _mPass, _mConfirm });
        return fields;
    }

    private void ClearForm()
    {
        if (!ConfirmDiscard()) return;
        Populate(() =>
        {
            foreach (var field in TextFields()) field.Input.Clear();
            _fType.Input.SelectedIndex = 0;
        });
        ClearErrors();
        _tabs.SelectedIndex = TabProfile;
        _fName.FocusInput();
    }

    // =====================================================================================
    //  save
    // =====================================================================================
    private void Submit()
    {
        if (!_formCard.Visible) return;

        var company = ReadCompany();
        var errors = company.Validate();
        ManagerAccount? manager = null;
        if (!IsEdit)
        {
            manager = ReadManager();
            var managerErrors = manager.Validate();
            errors.AddRange(managerErrors);
            if (managerErrors.All(e => e.Field != ManagerFields.Password) && _mPass.Input.Text != _mConfirm.Input.Text)
                errors.Add(new FieldError(ManagerFields.Confirm, "The two passwords do not match."));
        }

        if (errors.Count > 0)
        {
            errors = errors.OrderBy(e => TabOf(e.Field)).ToList();   // show the first problem, on its own tab
            _tabs.SelectedIndex = TabOf(errors[0].Field);
        }
        if (!ShowErrors(errors)) return;

        _btnSubmit.Enabled = false;
        try
        {
            if (IsEdit) SaveProfile(company);
            else Register(company, manager!);
        }
        finally
        {
            _btnSubmit.Enabled = true;
        }
    }

    private void SaveProfile(CompanyRecord company)
    {
        bool resubmit = _loaded?.Status == "Rejected";
        if (!TryRun(() => Repo.UpdateCompany(company))) return;

        ResetDirty();
        Toast(resubmit ? "Sent to the admin again." : "Profile saved.");
        LoadCompany();            // shows the new status
    }

    private void Register(CompanyRecord company, ManagerAccount manager)
    {
        int id;
        try
        {
            id = Repo.RegisterCompany(company, manager);
        }
        catch (BusinessRuleException ex)
        {
            if (ex.Field != null) _tabs.SelectedIndex = TabOf(ex.Field);     // e.g. the registration no. is already used
            ShowErrors(new[] { new FieldError(ex.Field ?? "", ex.Message) });
            return;
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, "Something went wrong: " + ex.Message);
            return;
        }

        RegisteredCompanyId = id;
        ResetDirty();
        _lblSuccess.Text =
            $"Thank you. {company.CompanyName} was registered as company #{id}.\n\n" +
            "Status: Pending. The platform admin has received your request and will review your details.\n\n" +
            $"You can sign in with {manager.Email}. Events and ticket sales unlock once the admin approves your company.";
        _formCard.Visible = false;
        _successCard.Visible = true;
    }
}