using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using SmartETicketing.Data;

namespace SmartETicketing.Forms
{
    // Event planner (company manager) screen: move an event to a new time.
    public class RescheduleEventForm : Form
    {
        private readonly int _managerId;
        private readonly RescheduleRepository _repo = new RescheduleRepository();

        private ComboBox cboEvent = new ComboBox();
        private DateTimePicker dtpStart = new DateTimePicker();
        private DateTimePicker dtpEnd = new DateTimePicker();
        private TextBox txtReason = new TextBox();

        private static readonly Color Navy = Color.FromArgb(27, 31, 59);

        public RescheduleEventForm(int managerId)
        {
            _managerId = managerId;
            BuildScreen();
            LoadEvents();
        }

        private void BuildScreen()
        {
            Text = "Reschedule event";
            Size = new Size(560, 520);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 11);

            var title = new Label { Text = "Change event time", Font = new Font("Segoe UI", 18, FontStyle.Bold),
                                    ForeColor = Navy, Location = new Point(25, 15), AutoSize = true };

            var l1 = new Label { Text = "Event", Location = new Point(28, 70), AutoSize = true };
            cboEvent.Location = new Point(28, 95);
            cboEvent.Width = 490;
            cboEvent.DropDownStyle = ComboBoxStyle.DropDownList;
            cboEvent.SelectedIndexChanged += (s, e) => FillCurrentTimes();

            var l2 = new Label { Text = "New start", Location = new Point(28, 145), AutoSize = true };
            dtpStart.Location = new Point(28, 170);
            dtpStart.Width = 490;
            dtpStart.Format = DateTimePickerFormat.Custom;
            dtpStart.CustomFormat = "dd MMM yyyy  hh:mm tt";

            var l3 = new Label { Text = "New end", Location = new Point(28, 215), AutoSize = true };
            dtpEnd.Location = new Point(28, 240);
            dtpEnd.Width = 490;
            dtpEnd.Format = DateTimePickerFormat.Custom;
            dtpEnd.CustomFormat = "dd MMM yyyy  hh:mm tt";

            var l4 = new Label { Text = "Reason (customers will see it)", Location = new Point(28, 285), AutoSize = true };
            txtReason.Location = new Point(28, 310);
            txtReason.Width = 490;
            txtReason.MaxLength = 200;

            var note = new Label { Text = "Customers keep their tickets. They get 48 hours to ask a full refund.",
                                   Location = new Point(28, 355), Size = new Size(490, 45), ForeColor = Color.DimGray };

            var btn = new Button { Text = "Save new time", Location = new Point(28, 410), Size = new Size(490, 42),
                                   BackColor = Navy, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btn.Click += (s, e) => Save();

            Controls.AddRange(new Control[] { title, l1, cboEvent, l2, dtpStart, l3, dtpEnd, l4, txtReason, note, btn });
        }

        private void LoadEvents()
        {
            try
            {
                DataTable t = _repo.GetManagerEvents(_managerId);
                cboEvent.DisplayMember = "Title";
                cboEvent.ValueMember = "EventID";
                cboEvent.DataSource = t;
                if (t.Rows.Count == 0) MessageBox.Show("No upcoming events to reschedule.");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Could not load events", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void FillCurrentTimes()
        {
            var row = cboEvent.SelectedItem as DataRowView;
            if (row == null) return;
            dtpStart.Value = Convert.ToDateTime(row["StartTime"]);
            dtpEnd.Value = Convert.ToDateTime(row["EndTime"]);
        }

        private void Save()
        {
            DataRowView row = cboEvent.SelectedItem as DataRowView;
            if (row == null) { MessageBox.Show("Choose an event."); return; }

            var ask = MessageBox.Show("Move \"" + row["Title"] + "\" to " + dtpStart.Value.ToString("dd MMM yyyy hh:mm tt") + "?",
                                      "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ask != DialogResult.Yes) return;

            try
            {
                _repo.RescheduleEvent(Convert.ToInt32(row["EventID"]), _managerId, dtpStart.Value, dtpEnd.Value, txtReason.Text);
                MessageBox.Show("Event time changed. Customers can now see the notice.");
                LoadEvents();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Could not reschedule", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }
}
