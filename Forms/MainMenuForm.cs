using SmartETicketing.Data;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>Home screen after login. Shows the tiles that belong to the user's role.</summary>
public class MainMenuForm : Form
{
    private readonly int _userId;
    private readonly string _fullName;
    private readonly string _role;
    private readonly BookingRepository _bookings = new();
    private readonly RefundRepository _refunds = new();
    private Label _heroNumber = null!;
    private Label _heroText = null!;

    public MainMenuForm(int userId, string fullName, string role)
    {
        _userId = userId;
        _fullName = fullName;
        _role = role;

        SuspendLayout();
        Theme.ApplyForm(this, "Smart E-Ticketing", new Size(960, 580));
        StartPosition = FormStartPosition.CenterScreen;
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => RefreshHero();
    }

    private void BuildUi()
    {
        // who is logged in
        var avatar = Theme.Card(36, 30, 46, 46, Theme.Navy, 23);
        avatar.Controls.Add(new Label
        {
            Text = _fullName.Length > 0 ? _fullName[..1].ToUpperInvariant() : "?",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Theme.Amber,
            Font = Theme.Title
        });
        Controls.Add(avatar);
        Controls.Add(Theme.MakeLabel(_fullName, Theme.BodyBold, Theme.Navy, 94, 34));
        Controls.Add(Theme.MakeLabel(_role, Theme.Small, Theme.Muted, 94, 56));

        var exit = Theme.MakeButton("Exit", ButtonKind.Light, 824, 32, 100, 40);
        exit.Click += (_, _) => Close();
        Controls.Add(exit);

        // greeting
        string firstName = _fullName.Split(' ')[0];
        Controls.Add(Theme.MakeLabel($"{Theme.Greeting()},\n{firstName}.", Theme.Display, Theme.Navy, 32, 96));

        // dark hero card
        var hero = Theme.Card(36, 224, 888, 150, Theme.Navy, 22);
        _heroNumber = Theme.MakeLabel("", Theme.Display, Color.White, 28, 24);
        _heroText = Theme.MakeLabel("", Theme.Body, Theme.OnNavy, 30, 80);
        hero.Controls.Add(_heroNumber);
        hero.Controls.Add(_heroText);
        hero.Controls.Add(Theme.Card(30, 116, 90, 6, Theme.Amber, 3));
        Controls.Add(hero);

        // tiles for this role
        if (_role == "Customer")
        {
            AddTile("Browse events", "Find an event and book tickets", Color.White, Theme.Navy, Theme.Muted, 36,
                () => Open(new BrowseEventsForm(_userId)));
            AddTile("My bookings", "Tickets, cancellations and refunds", Theme.Amber, Theme.Navy, Theme.NavySoft, 492,
                () => Open(new MyBookingsForm(_userId)));
        }
        else if (_role == "Company Manager")
        {
            AddTile("Refunds", "Review and process refund requests", Theme.Amber, Theme.Navy, Theme.NavySoft, 36,
                () => Open(new RefundsForm(_userId)));
        }
        else
        {
            Controls.Add(Theme.MakeLabel("There are no booking or refund screens for this role.",
                Theme.Body, Theme.Muted, 36, 410));
        }
    }

    private void AddTile(string title, string subtitle, Color fill, Color titleColor, Color subColor, int x, Action open)
    {
        var tile = Theme.Card(x, 400, 432, 120, fill, 20);
        tile.Cursor = Cursors.Hand;
        var t = new Label { Text = title, Font = Theme.Title, ForeColor = titleColor, AutoSize = true, Location = new Point(24, 26), Cursor = Cursors.Hand };
        var s = new Label { Text = subtitle, Font = Theme.Body, ForeColor = subColor, AutoSize = true, Location = new Point(24, 68), Cursor = Cursors.Hand };
        tile.Controls.Add(t);
        tile.Controls.Add(s);

        void OnClick(object? sender, EventArgs e) => open();
        tile.Click += OnClick;
        t.Click += OnClick;
        s.Click += OnClick;
        Controls.Add(tile);
    }

    private void Open(Form form)
    {
        using (form)
        {
            form.ShowDialog(this);
        }
        RefreshHero();
    }

    private void RefreshHero()
    {
        try
        {
            if (_role == "Customer")
            {
                int open = _bookings.SearchEvents(null, null, null).Count;
                _heroNumber.Text = open == 1 ? "1 event" : $"{open} events";
                _heroText.Text = "open for booking right now";
            }
            else if (_role == "Company Manager")
            {
                int pending = _refunds.GetForManager(_userId).Count(r => r.IsPending);
                _heroNumber.Text = pending == 1 ? "1 refund" : $"{pending} refunds";
                _heroText.Text = "waiting to be processed";
            }
            else
            {
                _heroNumber.Text = _role;
                _heroText.Text = "Your screens are in other modules.";
            }
        }
        catch (Exception ex)
        {
            _heroNumber.Text = "No data";
            _heroText.Text = ex.Message;
        }
    }
}
