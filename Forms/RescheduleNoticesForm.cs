using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using SmartETicketing.Data;

namespace SmartETicketing.Forms
{
    // Customer screen: events that were moved. Keep the ticket (do nothing) or ask a refund.
    public class RescheduleNoticesForm : Form
    {
        private readonly int _customerId;
        private readonly RescheduleRepository _repo = new RescheduleRepository();
        private DataGridView grid = new DataGridView();
        private Label lblEmpty = new Label();

        private static readonly Color Navy = Color.FromArgb(27, 31, 59);

        public RescheduleNoticesForm(int customerId)
        {
            _customerId = customerId;
            BuildScreen();
            LoadNotices();
        }

        private void BuildScreen()
        {
            Text = "Rescheduled events";
            Size = new Size(860, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 11);

            var title = new Label { Text = "Events with a new time", Font = new Font("Segoe UI", 18, FontStyle.Bold),
                                    ForeColor = Navy, Location = new Point(25, 15), AutoSize = true };
            var help = new Label { Text = "Your ticket stays valid for the new time. If the new time does not suit you, " +
                                          "ask a full refund before the deadline.",
                                   Location = new Point(28, 58), Size = new Size(790, 45), ForeColor = Color.DimGray };

            grid.Location = new Point(28, 110);
            grid.Size = new Size(790, 250);
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.RowHeadersVisible = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            lblEmpty.Location = new Point(28, 370);
            lblEmpty.Size = new Size(500, 30);
            lblEmpty.ForeColor = Color.DimGray;

            var btnRefund = new Button { Text = "Ask for refund", Location = new Point(560, 375), Size = new Size(258, 42),
                                         BackColor = Navy, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnRefund.Click += (s, e) => AskRefund();

            Controls.AddRange(new Control[] { title, help, grid, lblEmpty, btnRefund });
        }

        private void LoadNotices()
        {
            try
            {
                DataTable t = _repo.GetNotices(_customerId);
                grid.DataSource = t;
                lblEmpty.Text = t.Rows.Count == 0 ? "No rescheduled events for you." : "";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Could not load", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void AskRefund()
        {
            if (grid.CurrentRow == null) { MessageBox.Show("Select a ticket first."); return; }

            DataRowView row = (DataRowView)grid.CurrentRow.DataBoundItem;
            if (!Convert.ToBoolean(row["CanRefund"]))
            {
                MessageBox.Show("The refund time has ended. Your ticket stays valid for the new time.");
                return;
            }

            var ask = MessageBox.Show("Cancel this ticket and get a full refund?", "Confirm",
                                      MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ask != DialogResult.Yes) return;

            try
            {
                _repo.RefundRescheduled(Convert.ToInt32(row["TicketID"]), _customerId);
                MessageBox.Show("Done. Your refund is pending.");
                LoadNotices();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Refund", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }
}
