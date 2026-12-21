using System.Drawing;
using System.Windows.Forms;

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
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.FromArgb(11, 17, 28);
            ForeColor = Color.FromArgb(229, 238, 252);

            int clientWidth = 400;
            var label = new Label
            {
                Text = Loc.JoinRoomPrompt,
                Location = new Point(14, 14),
                AutoSize = true,
                MaximumSize = new Size(clientWidth - 28, 0),
                ForeColor = ForeColor,
                BackColor = BackColor
            };

            int textTop = label.Bottom + 8;
            _textBox = new TextBox
            {
                Location = new Point(14, textTop),
                Width = clientWidth - 28,
                MaxLength = 32,
                PlaceholderText = Loc.MacPlaceholder,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = ForeColor,
                BorderStyle = BorderStyle.FixedSingle
            };

            string okText = Loc.ConnectButton;
            string cancelText = Loc.CancelButton;
            int okW = System.Math.Max(84, TextRenderer.MeasureText(okText, Font).Width + 24);
            int cancelW = System.Math.Max(84, TextRenderer.MeasureText(cancelText, Font).Width + 24);
            int buttonY = textTop + _textBox.Height + 16;

            var ok = new Button
            {
                Text = okText,
                DialogResult = DialogResult.OK,
                Location = new Point(clientWidth - 14 - cancelW - 8 - okW, buttonY),
                Size = new Size(okW, 28)
            };

            var cancel = new Button
            {
                Text = cancelText,
                DialogResult = DialogResult.Cancel,
                Location = new Point(clientWidth - 14 - cancelW, buttonY),
                Size = new Size(cancelW, 28)
            };

            ClientSize = new Size(clientWidth, buttonY + 28 + 14);

            Controls.Add(label);
            Controls.Add(_textBox);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        public string MacText
        {
            get { return _textBox.Text; }
        }
    }
}
