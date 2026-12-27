using System;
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
            Font = Theme.Ui(9.75F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Font;

            int width = 680;
            var body = new Label
            {
                Text = Loc.HelpBody,
                Dock = DockStyle.Fill,
                Padding = new Padding(26, 22, 26, 12),
                ForeColor = Theme.Text,
                BackColor = Theme.Bg,
                UseMnemonic = false
            };

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = Theme.Bg,
                Padding = new Padding(22, 10, 22, 16)
            };

            var close = new ModernButton
            {
                Text = Loc.CloseButton,
                ButtonStyle = ModernButtonStyle.Primary,
                Dock = DockStyle.Right,
                Width = 112,
                CornerRadius = 18,
                Font = Theme.Ui(9.25F, FontStyle.Bold)
            };
            close.Click += (s, e) => Close();

            footer.Controls.Add(close);
            Controls.Add(body);
            Controls.Add(footer);

            // Size the dialog to the measured text height for the active language/font.
            Size measured = TextRenderer.MeasureText(
                Loc.HelpBody, body.Font, new Size(width - 52, 4000),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int bodyHeight = measured.Height + 44;
            ClientSize = new Size(width, bodyHeight + footer.Height);

            AcceptButton = close;
            CancelButton = close;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }
    }
}
