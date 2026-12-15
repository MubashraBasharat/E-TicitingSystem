using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using SmartETicketing.Data;
using SmartETicketing.Models;

namespace SmartETicketing.Forms
{
    // Gate screen of the ticket checker. Built in code, so no designer is needed.
    public class TicketValidationForm : Form
    {
        private readonly int _checkerId;
        private readonly ValidationRepository _repo = new ValidationRepository();

        private ComboBox cboEvent = new ComboBox();
        private TextBox txtCode = new TextBox();
        private Button btnCheck = new Button();
        private Label lblResult = new Label();
        private Label lblReason = new Label();
        private DataGridView grid = new DataGridView();

        private static readonly Color Navy = Color.FromArgb(27, 31, 59);
        private static readonly Color Amber = Color.FromArgb(242, 176, 30);

        public TicketValidationForm(int checkerId)
        {
            _checkerId = checkerId;
            BuildScreen();
            LoadEvents();
        }

        private void BuildScreen()
        {
            Text = "Ticket validation";
            Size = new Size(760, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 11);

            var title = new Label { Text = "Validate tickets at the gate", Font = new Font("Segoe UI", 18, FontStyle.Bold),
                                    ForeColor = Navy, Location = new Point(25, 20), AutoSize = true };

            var lblEvent = new Label { Text = "Event", Location = new Point(28, 75), AutoSize = true };
            cboEvent.Location = new Point(28, 100);
            cboEvent.Width = 690;
            cboEvent.DropDownStyle = ComboBoxStyle.DropDownList;
            cboEvent.SelectedIndexChanged += (s, e) => LoadScans();

            var lblCode = new Label { Text = "Ticket code (type it or scan the QR)", Location = new Point(28, 145), AutoSize = true };
            txtCode.Location = new Point(28, 170);
            txtCode.Width = 520;
            txtCode.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CheckTicket(); }   // QR scanners send Enter
            };

            btnCheck.Text = "Check ticket";
            btnCheck.Location = new Point(565, 167);
            btnCheck.Size = new Size(153, 36);
            btnCheck.BackColor = Navy;
            btnCheck.ForeColor = Color.White;
            btnCheck.FlatStyle = FlatStyle.Flat;
            btnCheck.Click += (s, e) => CheckTicket();

            lblResult.Location = new Point(28, 225);
            lblResult.Size = new Size(690, 60);
            lblResult.TextAlign = ContentAlignment.MiddleCenter;
            lblResult.Font = new Font("Segoe UI", 22, FontStyle.Bold);
            lblResult.Text = "Waiting for a ticket";
            lblResult.BackColor = Color.FromArgb(241, 243, 248);
            lblResult.ForeColor = Navy;

            lblReason.Location = new Point(28, 290);
            lblReason.Size = new Size(690, 30);
            lblReason.TextAlign = ContentAlignment.MiddleCenter;
            lblReason.ForeColor = Color.DimGray;

            var lblRecent = new Label { Text = "Recent scans of this event", Location = new Point(28, 335), AutoSize = true,
                                        Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = Navy };
            grid.Location = new Point(28, 365);
            grid.Size = new Size(690, 175);
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.RowHeadersVisible = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

            Controls.AddRange(new Control[] { title, lblEvent, cboEvent, lblCode, txtCode, btnCheck,
                                              lblResult, lblReason, lblRecent, grid });
        }

        private void LoadEvents()
        {
            try
            {
                DataTable events = _repo.GetCheckerEvents(_checkerId);
                cboEvent.DisplayMember = "Title";
                cboEvent.ValueMember = "EventID";
                cboEvent.DataSource = events;
                if (events.Rows.Count == 0)
                    lblReason.Text = "No upcoming or active events for your company.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Could not load events", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadScans()
        {
            if (cboEvent.SelectedValue == null || cboEvent.SelectedValue is DataRowView) return;
            try { grid.DataSource = _repo.GetRecentScans(Convert.ToInt32(cboEvent.SelectedValue)); }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void CheckTicket()
        {
            if (cboEvent.SelectedValue == null || cboEvent.SelectedValue is DataRowView)
            {
                MessageBox.Show("Choose an event first.");
                return;
            }
            if (string.IsNullOrWhiteSpace(txtCode.Text))
            {
                MessageBox.Show("Enter or scan a ticket code.");
                return;
            }

            try
            {
                ValidationResult r = _repo.Validate(txtCode.Text, Convert.ToInt32(cboEvent.SelectedValue), _checkerId);
                lblResult.Text = r.Result.ToUpper();
                lblReason.Text = r.Reason;
                lblResult.BackColor = r.IsValid ? Color.FromArgb(46, 160, 67) : Color.FromArgb(200, 50, 50);
                lblResult.ForeColor = Color.White;
                LoadScans();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Validation error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            txtCode.Clear();
            txtCode.Focus();
        }
    }
}
