using System;
using System.Drawing;
using System.Windows.Forms;
using BluetoothChat.Controls;

namespace BluetoothChat.Forms
{
    /// <summary>Small modal prompt for the "Join by MAC" command (RFCOMM peer address).</summary>
    internal sealed class MacPromptForm : Form
    {
        private readonly TextBox _textBox;

        public MacPromptForm()
        {
            Text = Loc.JoinRoomTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Ui(9.75F, FontStyle.Regular);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;

            int clientWidth = 420;
            Font labelFont = Theme.Ui(9.75F, FontStyle.Regular);
            Size measured = TextRenderer.MeasureText(
                Loc.JoinRoomPrompt, labelFont, new Size(clientWidth - 44, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            var label = new Label
            {
                Text = Loc.JoinRoomPrompt,
                Location = new Point(22, 20),
                AutoSize = false,
                Size = new Size(clientWidth - 44, Math.Max(22, measured.Height + 4)),
                Font = labelFont,
                ForeColor = Theme.Text,
                BackColor = Theme.Bg,
                UseMnemonic = false
            };

            int textTop = label.Bottom + 12;
            _textBox = new TextBox
            {
                Location = new Point(22, textTop),
                Width = clientWidth - 44,
                MaxLength = 32,
                PlaceholderText = Loc.MacPlaceholder,
                BackColor = Theme.InputBg,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Ui(10F, FontStyle.Regular)
            };

            string okText = Loc.ConnectButton;
            string cancelText = Loc.CancelButton;
            int okW = Math.Max(96, TextRenderer.MeasureText(okText, Font).Width + 34);
            int cancelW = Math.Max(96, TextRenderer.MeasureText(cancelText, Font).Width + 34);
            int buttonY = textTop + _textBox.Height + 22;
            int buttonH = 34;

            var ok = new ModernButton
            {
                Text = okText,
                DialogResult = DialogResult.OK,
                ButtonStyle = ModernButtonStyle.Primary,
                CornerRadius = 17,
                Font = Theme.Ui(9F, FontStyle.Bold),
                Location = new Point(clientWidth - 22 - cancelW - 10 - okW, buttonY),
                Size = new Size(okW, buttonH)
            };

            var cancel = new ModernButton
            {
                Text = cancelText,
                DialogResult = DialogResult.Cancel,
                ButtonStyle = ModernButtonStyle.Secondary,
                CornerRadius = 17,
                Font = Theme.Ui(9F, FontStyle.Bold),
                Location = new Point(clientWidth - 22 - cancelW, buttonY),
                Size = new Size(cancelW, buttonH)
            };

            ClientSize = new Size(clientWidth, buttonY + buttonH + 22);

            Controls.Add(label);
            Controls.Add(_textBox);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }

        public string MacText
        {
            get { return _textBox.Text; }
        }
    }
}
