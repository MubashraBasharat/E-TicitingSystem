using SmartETicketing.Data;
using SmartETicketing.Models;
using SmartETicketing.UI;

namespace SmartETicketing.Forms;

/// <summary>Module 8 (FR-12): the company manager sees the refunds of the OWN company and marks them Processed.</summary>
public class RefundsForm : Form
{
    private readonly int _managerId;
    private readonly RefundRepository _repo = new();

    private readonly DataGridView _grid = new();
    private Label _lblPending = null!;
    private Label _lblPendingAmount = null!;
    private Label _lblProcessed = null!;
    private RoundedButton _btnProcess = null!;

    public RefundsForm(int managerId)
    {
        _managerId = managerId;

        SuspendLayout();
        Theme.ApplyForm(this, "Refunds", new Size(1060, 640));
        BuildUi();
        ResumeLayout(false);

        Shown += (_, _) => LoadRefunds();
    }

    private void BuildUi()
    {
        Theme.AddHeader(this, "Home  /  Refunds", "Refunds");

        _lblPending = AddStat("Waiting to be processed", 28, Theme.Amber, Theme.Navy, Theme.Navy);
        _lblPendingAmount = AddStat("Amount waiting", 369, Theme.Navy, Theme.OnNavy, Color.White);
        _lblProcessed = AddStat("Processed", 710, Color.White, Theme.Muted, Theme.Green);

        var tableCard = Theme.Card(28, 226, 1004, 330);
        tableCard.Padding = new Padding(12);
        Theme.StyleGrid(_grid);
        _grid.Dock = DockStyle.Fill;
        Theme.AddColumn(_grid, "#", "RefundID", 30);
        Theme.AddColumn(_grid, "Ticket code", "TicketCode", 190);
        Theme.AddColumn(_grid, "Event", "EventTitle", 140);
        Theme.AddColumn(_grid, "Customer", "CustomerName", 100);
        Theme.AddColumn(_grid, "Amount (PKR)", "Amount", 70, "N0");
        Theme.AddColumn(_grid, "Status", "Status", 75, status: true);
        Theme.AddColumn(_grid, "Requested", "CreatedAt", 100, "dd MMM, h:mm tt");
        Theme.AddColumn(_grid, "Processed", "ProcessedAt", 100, "dd MMM, h:mm tt");
        _grid.SelectionChanged += (_, _) => UpdateButton();
        tableCard.Controls.Add(_grid);
        Controls.Add(tableCard);

        _btnProcess = Theme.MakeButton("Mark as processed", ButtonKind.Primary, 28, 574, 200, 44);
        _btnProcess.Enabled = false;
        _btnProcess.Click += (_, _) => ProcessSelected();
        Controls.Add(_btnProcess);

        var btnRefresh = Theme.MakeButton("Refresh", ButtonKind.Light, 244, 574, 120, 44);
        btnRefresh.Click += (_, _) => LoadRefunds();
        Controls.Add(btnRefresh);

        Controls.Add(Theme.MakeLabel("Only refunds of your own company are listed. No real money moves in this system.",
            Theme.Small, Theme.Muted, 384, 587));
    }

    private Label AddStat(string caption, int x, Color fill, Color captionColor, Color valueColor)
    {
        var card = Theme.Card(x, 112, 322, 96, fill, 20);
        card.Controls.Add(Theme.MakeLabel(caption, Theme.Small, captionColor, 22, 14));
        var value = Theme.MakeLabel("0", Theme.Display, valueColor, 20, 34);
        card.Controls.Add(value);
        Controls.Add(card);
        return value;
    }

    private void LoadRefunds()
    {
        try
        {
            var refunds = _repo.GetForManager(_managerId);
            _grid.DataSource = refunds;
            _lblPending.Text = refunds.Count(r => r.IsPending).ToString();
            _lblPendingAmount.Text = Theme.Pkr(refunds.Where(r => r.IsPending).Sum(r => r.Amount));
            _lblProcessed.Text = refunds.Count(r => !r.IsPending).ToString();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
        UpdateButton();
    }

    private void UpdateButton()
        => _btnProcess.Enabled = _grid.CurrentRow?.DataBoundItem is Refund { Status: "Pending" };

    private void ProcessSelected()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Refund refund || !refund.IsPending) return;

        if (!Theme.Confirm(this,
                $"Mark the refund of {Theme.Pkr(refund.Amount)} for {refund.CustomerName} as processed?",
                "Process refund"))
            return;

        try
        {
            _repo.ProcessRefund(refund.RefundID, _managerId);
            LoadRefunds();
        }
        catch (Exception ex)
        {
            Theme.ShowError(this, ex.Message);
        }
    }
}
