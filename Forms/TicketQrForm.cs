using System;
using System.Drawing;
using System.Windows.Forms;
using SmartETicketing.Services;

namespace SmartETicketing.Forms
{
    // Shows the QR image of one ticket (Module 6)
    public class TicketQrForm : Form
    {
        public TicketQrForm(string ticketCode, string eventTitle)
        {
            Text = "Your ticket";
            Size = new Size(420, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 11);

            var lblTitle = new Label { Text = eventTitle, Font = new Font("Segoe UI", 16, FontStyle.Bold),
                                       ForeColor = Color.FromArgb(27, 31, 59), Location = new Point(20, 20),
                                       Size = new Size(370, 60), TextAlign = ContentAlignment.MiddleCenter };

            var pic = new PictureBox { Location = new Point(50, 90), Size = new Size(300, 300),
                                       SizeMode = PictureBoxSizeMode.Zoom };
            try
            {
                IQrCodeGenerator generator = new QrCodeService();
                pic.Image = generator.Generate(ticketCode);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "QR error");
            }

            var lblCode = new Label { Text = ticketCode, Font = new Font("Consolas", 13, FontStyle.Bold),
                                      Location = new Point(20, 410), Size = new Size(370, 30),
                                      TextAlign = ContentAlignment.MiddleCenter };
            var lblHelp = new Label { Text = "Show this code at the gate.", ForeColor = Color.DimGray,
                                      Location = new Point(20, 450), Size = new Size(370, 30),
                                      TextAlign = ContentAlignment.MiddleCenter };

            Controls.AddRange(new Control[] { lblTitle, pic, lblCode, lblHelp });
        }
    }
}
