using System.Drawing;
using System.Windows.Forms;
using BluetoothChat.Controls;

namespace BluetoothChat.Forms
{
    /// <summary>Bilingual quick-start guide opened from the Help button in the top bar.</summary>
    internal sealed class HelpForm : Form
    {
        public HelpForm()
        {
            Text = Loc.HelpTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.Font;

            int width = 660;
            var body = new Label
            {
                Text = Loc.HelpBody,
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 18, 20, 10),
                ForeColor = Theme.Text,
                BackColor = Theme.Bg,
                UseMnemonic = false
            };

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = Theme.Bg,
                Padding = new Padding(16, 8, 16, 14)
            };

            var close = new ModernButton
            {
                Text = Loc.CloseButton,
                ButtonStyle = ModernButtonStyle.Primary,
                Dock = DockStyle.Right,
                Width = 108,
                CornerRadius = 9,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point)
            };
            close.Click += (s, e) => Close();

            footer.Controls.Add(close);
            Controls.Add(body);
            Controls.Add(footer);

            // Size the dialog to the measured text height for the active language/font.
            Size measured = TextRenderer.MeasureText(
                Loc.HelpBody, body.Font, new Size(width - 48, 4000),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int bodyHeight = measured.Height + 38;
            ClientSize = new Size(width, bodyHeight + footer.Height);

            AcceptButton = close;
            CancelButton = close;
        }
    }
}
