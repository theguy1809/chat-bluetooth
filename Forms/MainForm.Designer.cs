using System.Drawing;
using System.Windows.Forms;
using BluetoothChat.Controls;

namespace BluetoothChat.Forms
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        // ---- header ----
        private Panel topPanel;
        private BrandPanel brandPanel;
        private Label lblNickname;
        private RoundedPanel nickShell;
        private TextBox txtNickname;
        private HealthPill healthPill;
        private ModernButton btnSound;
        private ModernButton btnLanguage;
        private ModernButton btnHelp;
        private ModernButton btnScan;
        private ModernButton btnListen;
        private ModernButton btnAutoJoin;
        private ModernButton btnJoinMac;
        private ModernButton btnDemo;
        private ModernButton btnGames;
        private Label lblVersion;
        private RoundedPanel macBar;
        private Label lblMac;
        private TextBox txtMac;
        private ModernButton btnCopyMac;
        private Label lblMacHint;

        // ---- sidebar ----
        private Panel leftPanel;
        private CardPanel grpDevices;
        private ThemedListView lvDevices;
        private ColumnHeader colDevName;
        private ColumnHeader colDevAddress;
        private Panel devButtonsPanel;
        private ModernButton btnConnect;
        private ModernButton btnPair;
        private Panel sidebarGap;
        private CardPanel grpChannels;
        private ThemedListView lvChannels;
        private ColumnHeader colChName;
        private ColumnHeader colChAddress;
        private ColumnHeader colChStatus;
        private Panel chButtonsPanel;
        private ModernButton btnDisconnect;

        // ---- chat ----
        private Panel rightPanel;
        private RoundedPanel chatCard;
        private Panel chatHeaderPanel;
        private Label lblChatTitle;
        private Label lblChatSubtitle;
        private Label lblTyping;
        private Panel headerDivider;
        private Panel transcriptPanel;
        private ModernButton btnJumpLatest;
        private Panel composerPanel;
        private RoundedPanel filePanel;
        private ModernButton btnSelectFile;
        private ModernButton btnSendFile;
        private Label lblFile;
        private SlimProgressBar progressBar;
        private Panel composerGap;
        private RoundedPanel inputShell;
        private TextBox txtInput;
        private ModernButton btnEmoji;
        private ModernButton btnSend;

        // ---- status ----
        private ThemedStatusStrip statusStrip;
        private ToolStripStatusLabel statusLabel;
        private ToolTip toolTip;

        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null) components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.toolTip = new ToolTip(this.components);

            // ============================================================ header
            this.topPanel = new Panel();
            this.brandPanel = new BrandPanel();
            this.lblNickname = new Label();
            this.nickShell = new RoundedPanel();
            this.txtNickname = new TextBox();
            this.healthPill = new HealthPill();
            this.btnSound = new ModernButton();
            this.btnLanguage = new ModernButton();
            this.btnHelp = new ModernButton();
            this.btnScan = new ModernButton();
            this.btnListen = new ModernButton();
            this.btnAutoJoin = new ModernButton();
            this.btnJoinMac = new ModernButton();
            this.btnDemo = new ModernButton();
            this.btnGames = new ModernButton();
            this.lblVersion = new Label();
            this.macBar = new RoundedPanel();
            this.lblMac = new Label();
            this.txtMac = new TextBox();
            this.btnCopyMac = new ModernButton();
            this.lblMacHint = new Label();

            this.topPanel.Dock = DockStyle.Top;
            this.topPanel.Height = 144;
            this.topPanel.BackColor = Theme.Header;
            this.topPanel.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.BorderSoft)) e.Graphics.DrawLine(pen, 0, this.topPanel.Height - 1, this.topPanel.Width, this.topPanel.Height - 1);
            };

            this.brandPanel.Location = new Point(16, 10);
            this.brandPanel.Size = new Size(330, 46);

            this.lblNickname.AutoSize = false;
            this.lblNickname.Size = new Size(76, 36);
            this.lblNickname.Location = new Point(696, 15);
            this.lblNickname.Text = "Nickname";
            this.lblNickname.ForeColor = Theme.TextMuted;
            this.lblNickname.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            this.lblNickname.TextAlign = ContentAlignment.MiddleRight;

            this.nickShell.Location = new Point(766, 14);
            this.nickShell.Size = new Size(164, 38);
            this.nickShell.CornerRadius = 7;
            this.nickShell.FillColor = Theme.InputBg;
            this.nickShell.BorderColor = Theme.Border;
            this.nickShell.Padding = new Padding(10, 0, 10, 0);
            this.nickShell.Controls.Add(this.txtNickname);

            this.txtNickname.BorderStyle = BorderStyle.None;
            this.txtNickname.BackColor = Theme.InputBg;
            this.txtNickname.ForeColor = Theme.Text;
            this.txtNickname.Font = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point);
            this.txtNickname.MaxLength = 32;
            this.txtNickname.Dock = DockStyle.Fill;
            this.txtNickname.TextAlign = HorizontalAlignment.Left;

            this.healthPill.Location = new Point(940, 18);
            this.healthPill.Size = new Size(176, 30);

            this.btnSound.Location = new Point(1124, 15);
            this.btnSound.Size = new Size(38, 36);
            this.btnSound.AccessibleName = "Toggle message sounds";
            this.btnSound.IconKind = ButtonIcon.Bell;
            this.btnSound.ButtonStyle = ModernButtonStyle.Ghost;
            this.btnSound.CornerRadius = 7;
            this.btnSound.TabStop = false;

            this.btnLanguage.Location = new Point(1076, 15);
            this.btnLanguage.Size = new Size(42, 36);
            this.btnLanguage.Text = "EN";
            this.btnLanguage.AccessibleName = "Switch language";
            this.btnLanguage.ButtonStyle = ModernButtonStyle.Ghost;
            this.btnLanguage.CornerRadius = 7;
            this.btnLanguage.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
            this.btnLanguage.TabStop = false;

            this.btnHelp.Location = new Point(1000, 15);
            this.btnHelp.Size = new Size(70, 36);
            this.btnHelp.Text = "Help";
            this.btnHelp.AccessibleName = "Help";
            this.btnHelp.ButtonStyle = ModernButtonStyle.Ghost;
            this.btnHelp.CornerRadius = 7;
            this.btnHelp.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
            this.btnHelp.TabStop = false;

            this.btnScan.Location = new Point(16, 66);
            this.btnScan.Size = new Size(122, 34);
            this.btnScan.Text = "Scan Devices";
            this.btnScan.ButtonStyle = ModernButtonStyle.Secondary;

            this.btnListen.Location = new Point(144, 66);
            this.btnListen.Size = new Size(116, 34);
            this.btnListen.Text = "Listen";
            this.btnListen.ButtonStyle = ModernButtonStyle.Primary;

            this.btnAutoJoin.Location = new Point(266, 66);
            this.btnAutoJoin.Size = new Size(106, 34);
            this.btnAutoJoin.Text = "Auto-Join";
            this.btnAutoJoin.ButtonStyle = ModernButtonStyle.Secondary;

            this.btnJoinMac.Location = new Point(378, 66);
            this.btnJoinMac.Size = new Size(130, 34);
            this.btnJoinMac.Text = "Join by MAC…";
            this.btnJoinMac.ButtonStyle = ModernButtonStyle.Secondary;

            this.btnDemo.Location = new Point(514, 66);
            this.btnDemo.Size = new Size(136, 34);
            this.btnDemo.Text = "Add Demo Peer";
            this.btnDemo.ButtonStyle = ModernButtonStyle.Secondary;

            this.btnGames.Location = new Point(656, 66);
            this.btnGames.Size = new Size(92, 34);
            this.btnGames.Text = "Games";
            this.btnGames.AccessibleName = "Games";
            this.btnGames.ButtonStyle = ModernButtonStyle.Secondary;

            this.lblVersion.AutoSize = false;
            this.lblVersion.Location = new Point(1020, 66);
            this.lblVersion.Size = new Size(142, 34);
            this.lblVersion.Text = "v1.7  ·  .NET 8";
            this.lblVersion.ForeColor = Theme.TextFaint;
            this.lblVersion.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            this.lblVersion.TextAlign = ContentAlignment.MiddleRight;

            this.macBar.Location = new Point(16, 108);
            this.macBar.Size = new Size(1148, 28);
            this.macBar.CornerRadius = 9;
            this.macBar.FillColor = Theme.InputBg;
            this.macBar.BorderColor = Theme.BorderSoft;
            this.macBar.Padding = new Padding(0);

            this.lblMac.AutoSize = false;
            this.lblMac.Location = new Point(12, 3);
            this.lblMac.Size = new Size(104, 22);
            this.lblMac.Text = "This PC MAC:";
            this.lblMac.ForeColor = Theme.TextMuted;
            this.lblMac.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point);
            this.lblMac.TextAlign = ContentAlignment.MiddleLeft;

            this.txtMac.Location = new Point(120, 3);
            this.txtMac.Size = new Size(146, 22);
            this.txtMac.ReadOnly = true;
            this.txtMac.TabStop = false;
            this.txtMac.BorderStyle = BorderStyle.None;
            this.txtMac.BackColor = Theme.InputBg;
            this.txtMac.ForeColor = Theme.Text;
            this.txtMac.Font = new Font("Consolas", 10.5F, FontStyle.Bold, GraphicsUnit.Point);
            this.txtMac.Text = "(Bluetooth off)";

            this.btnCopyMac.Location = new Point(276, 2);
            this.btnCopyMac.Size = new Size(58, 24);
            this.btnCopyMac.Text = "Copy";
            this.btnCopyMac.CornerRadius = 7;
            this.btnCopyMac.ButtonStyle = ModernButtonStyle.Secondary;
            this.btnCopyMac.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point);
            this.btnCopyMac.TabStop = false;

            this.lblMacHint.AutoSize = false;
            this.lblMacHint.Location = new Point(348, 3);
            this.lblMacHint.Size = new Size(780, 22);
            this.lblMacHint.Text = "Select a device to see its address  ·  share this MAC so your partner can Join by MAC";
            this.lblMacHint.ForeColor = Theme.TextFaint;
            this.lblMacHint.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            this.lblMacHint.TextAlign = ContentAlignment.MiddleLeft;
            this.lblMacHint.AutoEllipsis = true;

            this.macBar.Controls.Add(this.lblMac);
            this.macBar.Controls.Add(this.txtMac);
            this.macBar.Controls.Add(this.btnCopyMac);
            this.macBar.Controls.Add(this.lblMacHint);

            this.topPanel.Controls.Add(this.brandPanel);
            this.topPanel.Controls.Add(this.lblNickname);
            this.topPanel.Controls.Add(this.nickShell);
            this.topPanel.Controls.Add(this.healthPill);
            this.topPanel.Controls.Add(this.btnSound);
            this.topPanel.Controls.Add(this.btnLanguage);
            this.topPanel.Controls.Add(this.btnHelp);
            this.topPanel.Controls.Add(this.btnScan);
            this.topPanel.Controls.Add(this.btnListen);
            this.topPanel.Controls.Add(this.btnAutoJoin);
            this.topPanel.Controls.Add(this.btnJoinMac);
            this.topPanel.Controls.Add(this.btnDemo);
            this.topPanel.Controls.Add(this.btnGames);
            this.topPanel.Controls.Add(this.lblVersion);
            this.topPanel.Controls.Add(this.macBar);

            // ============================================================ sidebar
            this.leftPanel = new Panel();
            this.grpDevices = new CardPanel();
            this.lvDevices = new ThemedListView();
            this.colDevName = new ColumnHeader();
            this.colDevAddress = new ColumnHeader();
            this.devButtonsPanel = new Panel();
            this.btnConnect = new ModernButton();
            this.btnPair = new ModernButton();
            this.sidebarGap = new Panel();
            this.grpChannels = new CardPanel();
            this.lvChannels = new ThemedListView();
            this.colChName = new ColumnHeader();
            this.colChAddress = new ColumnHeader();
            this.colChStatus = new ColumnHeader();
            this.chButtonsPanel = new Panel();
            this.btnDisconnect = new ModernButton();

            this.leftPanel.Dock = DockStyle.Left;
            this.leftPanel.Width = 350;
            this.leftPanel.BackColor = Theme.Bg;
            this.leftPanel.Padding = new Padding(10, 10, 6, 12);

            this.grpDevices.Dock = DockStyle.Top;
            this.grpDevices.Height = 290;
            this.grpDevices.Title = "Bluetooth devices";
            this.grpDevices.Subtitle = "Windows device cache";
            this.grpDevices.Padding = new Padding(10, 42, 10, 10);

            this.lvDevices.Dock = DockStyle.Fill;
            this.lvDevices.Columns.AddRange(new ColumnHeader[] { this.colDevName, this.colDevAddress });
            this.colDevName.Text = "Device";
            this.colDevName.Width = 156;
            this.colDevAddress.Text = "Address";
            this.colDevAddress.Width = 132;

            this.devButtonsPanel.Dock = DockStyle.Bottom;
            this.devButtonsPanel.Height = 40;
            this.devButtonsPanel.BackColor = Theme.Surface;
            this.devButtonsPanel.Padding = new Padding(0, 8, 0, 0);

            this.btnConnect.Location = new Point(0, 8);
            this.btnConnect.Size = new Size(190, 30);
            this.btnConnect.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.btnConnect.Text = "Connect";
            this.btnConnect.ButtonStyle = ModernButtonStyle.Primary;

            this.btnPair.Location = new Point(196, 8);
            this.btnPair.Size = new Size(114, 30);
            this.btnPair.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            this.btnPair.Text = "Pair Selected";
            this.btnPair.ButtonStyle = ModernButtonStyle.Secondary;

            this.devButtonsPanel.Controls.Add(this.btnConnect);
            this.devButtonsPanel.Controls.Add(this.btnPair);

            this.grpDevices.Controls.Add(this.lvDevices);
            this.grpDevices.Controls.Add(this.devButtonsPanel);

            this.sidebarGap.Dock = DockStyle.Top;
            this.sidebarGap.Height = 10;
            this.sidebarGap.BackColor = Theme.Bg;

            this.grpChannels.Dock = DockStyle.Fill;
            this.grpChannels.Title = "Rooms & peers";
            this.grpChannels.Subtitle = "0 online";
            this.grpChannels.Padding = new Padding(10, 42, 10, 10);

            this.lvChannels.Dock = DockStyle.Fill;
            this.lvChannels.Columns.AddRange(new ColumnHeader[] { this.colChName, this.colChAddress, this.colChStatus });
            this.colChName.Text = "Channel";
            this.colChName.Width = 118;
            this.colChAddress.Text = "Address";
            this.colChAddress.Width = 116;
            this.colChStatus.Text = "Status";
            this.colChStatus.Width = 60;

            this.chButtonsPanel.Dock = DockStyle.Bottom;
            this.chButtonsPanel.Height = 40;
            this.chButtonsPanel.BackColor = Theme.Surface;
            this.chButtonsPanel.Padding = new Padding(0, 8, 0, 0);

            this.btnDisconnect.Location = new Point(0, 8);
            this.btnDisconnect.Size = new Size(310, 30);
            this.btnDisconnect.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.btnDisconnect.Text = "Disconnect Selected Peer";
            this.btnDisconnect.ButtonStyle = ModernButtonStyle.Danger;

            this.chButtonsPanel.Controls.Add(this.btnDisconnect);

            this.grpChannels.Controls.Add(this.lvChannels);
            this.grpChannels.Controls.Add(this.chButtonsPanel);

            this.leftPanel.Controls.Add(this.grpChannels);
            this.leftPanel.Controls.Add(this.sidebarGap);
            this.leftPanel.Controls.Add(this.grpDevices);

            // ============================================================ chat area
            this.rightPanel = new Panel();
            this.chatCard = new RoundedPanel();
            this.chatHeaderPanel = new Panel();
            this.lblChatTitle = new Label();
            this.lblChatSubtitle = new Label();
            this.lblTyping = new Label();
            this.headerDivider = new Panel();
            this.transcriptPanel = new Panel();
            this.btnJumpLatest = new ModernButton();
            this.composerPanel = new Panel();
            this.filePanel = new RoundedPanel();
            this.btnSelectFile = new ModernButton();
            this.btnSendFile = new ModernButton();
            this.lblFile = new Label();
            this.progressBar = new SlimProgressBar();
            this.composerGap = new Panel();
            this.inputShell = new RoundedPanel();
            this.txtInput = new TextBox();
            this.btnEmoji = new ModernButton();
            this.btnSend = new ModernButton();

            this.rightPanel.Dock = DockStyle.Fill;
            this.rightPanel.BackColor = Theme.Bg;
            this.rightPanel.Padding = new Padding(6, 10, 12, 12);

            this.chatCard.Dock = DockStyle.Fill;
            this.chatCard.CornerRadius = 10;
            this.chatCard.FillColor = Theme.ChatBg;
            this.chatCard.BorderColor = Theme.Border;
            this.chatCard.Padding = new Padding(1);

            this.chatHeaderPanel.Dock = DockStyle.Top;
            this.chatHeaderPanel.Height = 62;
            this.chatHeaderPanel.BackColor = Theme.ChatBg;
            this.chatHeaderPanel.Padding = new Padding(0);

            this.lblChatTitle.AutoSize = false;
            this.lblChatTitle.Location = new Point(18, 8);
            this.lblChatTitle.Size = new Size(460, 26);
            this.lblChatTitle.Text = "#  Public Room";
            this.lblChatTitle.ForeColor = Theme.Text;
            this.lblChatTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point);
            this.lblChatTitle.TextAlign = ContentAlignment.MiddleLeft;
            this.lblChatTitle.AutoEllipsis = true;

            this.lblChatSubtitle.AutoSize = false;
            this.lblChatSubtitle.Location = new Point(19, 34);
            this.lblChatSubtitle.Size = new Size(520, 18);
            this.lblChatSubtitle.Text = "No peers connected yet";
            this.lblChatSubtitle.ForeColor = Theme.TextMuted;
            this.lblChatSubtitle.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            this.lblChatSubtitle.TextAlign = ContentAlignment.MiddleLeft;
            this.lblChatSubtitle.AutoEllipsis = true;

            this.lblTyping.AutoSize = false;
            this.lblTyping.Location = new Point(560, 18);
            this.lblTyping.Size = new Size(232, 26);
            this.lblTyping.Text = "";
            this.lblTyping.ForeColor = Theme.AccentLight;
            this.lblTyping.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point);
            this.lblTyping.TextAlign = ContentAlignment.MiddleRight;
            this.lblTyping.AutoEllipsis = true;

            this.headerDivider.Dock = DockStyle.Bottom;
            this.headerDivider.Height = 1;
            this.headerDivider.BackColor = Theme.BorderSoft;

            this.chatHeaderPanel.Controls.Add(this.lblChatTitle);
            this.chatHeaderPanel.Controls.Add(this.lblChatSubtitle);
            this.chatHeaderPanel.Controls.Add(this.lblTyping);
            this.chatHeaderPanel.Controls.Add(this.headerDivider);

            this.transcriptPanel.Dock = DockStyle.Fill;
            this.transcriptPanel.BackColor = Theme.ChatBg;
            this.transcriptPanel.Padding = new Padding(0);

            this.btnJumpLatest.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            this.btnJumpLatest.Location = new Point(470, 260);
            this.btnJumpLatest.Size = new Size(156, 32);
            this.btnJumpLatest.Text = "↓  New messages";
            this.btnJumpLatest.ButtonStyle = ModernButtonStyle.Primary;
            this.btnJumpLatest.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
            this.btnJumpLatest.Visible = false;
            this.btnJumpLatest.TabStop = false;

            this.composerPanel.Dock = DockStyle.Bottom;
            this.composerPanel.Height = 128;
            this.composerPanel.BackColor = Theme.ChatBg;
            this.composerPanel.Padding = new Padding(14, 9, 14, 11);

            this.filePanel.Dock = DockStyle.Top;
            this.filePanel.Height = 42;
            this.filePanel.CornerRadius = 8;
            this.filePanel.FillColor = Theme.Surface;
            this.filePanel.BorderColor = Theme.BorderSoft;
            this.filePanel.Padding = new Padding(0);

            this.btnSelectFile.Location = new Point(7, 7);
            this.btnSelectFile.Size = new Size(112, 28);
            this.btnSelectFile.Text = "Attach File…";
            this.btnSelectFile.ButtonStyle = ModernButtonStyle.Secondary;
            this.btnSelectFile.CornerRadius = 8;
            this.btnSelectFile.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point);

            this.btnSendFile.Location = new Point(125, 7);
            this.btnSendFile.Size = new Size(94, 28);
            this.btnSendFile.Text = "Send File";
            this.btnSendFile.ButtonStyle = ModernButtonStyle.Primary;
            this.btnSendFile.CornerRadius = 8;
            this.btnSendFile.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
            this.btnSendFile.Enabled = false;

            this.lblFile.Location = new Point(229, 7);
            this.lblFile.Size = new Size(336, 28);
            this.lblFile.Text = "Drop a file here or click Attach File…";
            this.lblFile.ForeColor = Theme.TextMuted;
            this.lblFile.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            this.lblFile.TextAlign = ContentAlignment.MiddleLeft;
            this.lblFile.AutoEllipsis = true;

            this.progressBar.Location = new Point(572, 18);
            this.progressBar.Size = new Size(110, 6);
            this.progressBar.Minimum = 0;
            this.progressBar.Maximum = 1000;
            this.progressBar.Value = 0;
            this.progressBar.Visible = false;

            this.filePanel.Controls.Add(this.btnSelectFile);
            this.filePanel.Controls.Add(this.btnSendFile);
            this.filePanel.Controls.Add(this.lblFile);
            this.filePanel.Controls.Add(this.progressBar);

            this.composerGap.Dock = DockStyle.Top;
            this.composerGap.Height = 8;
            this.composerGap.BackColor = Theme.ChatBg;

            this.inputShell.Dock = DockStyle.Fill;
            this.inputShell.CornerRadius = 8;
            this.inputShell.FillColor = Theme.InputBg;
            this.inputShell.BorderColor = Theme.Border;
            this.inputShell.Padding = new Padding(0);

            this.txtInput.BorderStyle = BorderStyle.None;
            this.txtInput.BackColor = Theme.InputBg;
            this.txtInput.ForeColor = Theme.Text;
            this.txtInput.Font = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point);
            this.txtInput.Multiline = true;
            this.txtInput.ScrollBars = ScrollBars.None;
            this.txtInput.Location = new Point(12, 12);
            this.txtInput.Size = new Size(520, 34);
            this.txtInput.MaxLength = 4000;
            this.txtInput.PlaceholderText = "Type a message…";

            this.btnEmoji.Location = new Point(540, 11);
            this.btnEmoji.Size = new Size(38, 36);
            this.btnEmoji.AccessibleName = "Insert emoji";
            this.btnEmoji.IconKind = ButtonIcon.Smiley;
            this.btnEmoji.ButtonStyle = ModernButtonStyle.Ghost;
            this.btnEmoji.CornerRadius = 7;
            this.btnEmoji.TabStop = false;

            this.btnSend.Location = new Point(584, 11);
            this.btnSend.Size = new Size(88, 36);
            this.btnSend.Text = "Send";
            this.btnSend.ButtonStyle = ModernButtonStyle.Primary;
            this.btnSend.CornerRadius = 7;

            this.inputShell.Controls.Add(this.txtInput);
            this.inputShell.Controls.Add(this.btnEmoji);
            this.inputShell.Controls.Add(this.btnSend);

            this.composerPanel.Controls.Add(this.inputShell);
            this.composerPanel.Controls.Add(this.composerGap);
            this.composerPanel.Controls.Add(this.filePanel);

            this.chatCard.Controls.Add(this.transcriptPanel);
            this.chatCard.Controls.Add(this.composerPanel);
            this.chatCard.Controls.Add(this.chatHeaderPanel);
            this.rightPanel.Controls.Add(this.chatCard);

            // ============================================================ status strip
            this.statusStrip = new ThemedStatusStrip();
            this.statusLabel = new ToolStripStatusLabel();
            this.statusStrip.Items.AddRange(new ToolStripItem[] { this.statusLabel });
            this.statusLabel.Text = "Ready.";
            this.statusLabel.Spring = true;
            this.statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            this.statusLabel.ForeColor = Theme.TextMuted;
            this.statusLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            this.statusLabel.AutoSize = false;
            this.statusLabel.Height = 24;

            // ============================================================ form
            this.BackColor = Theme.Bg;
            this.ClientSize = new Size(1180, 790);
            this.MinimumSize = new Size(1040, 680);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Text = "Bluetooth Chat";
            this.Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            this.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            this.DoubleBuffered = true;
            this.Controls.Add(this.rightPanel);
            this.Controls.Add(this.leftPanel);
            this.Controls.Add(this.topPanel);
            this.Controls.Add(this.statusStrip);

            // ---- wiring (existing handlers kept; new handlers are wired in the constructor) ----
            this.btnScan.Click += new System.EventHandler(this.btnScan_Click);
            this.btnListen.Click += new System.EventHandler(this.btnListen_Click);
            this.btnDemo.Click += new System.EventHandler(this.btnDemo_Click);
            this.btnGames.Click += new System.EventHandler(this.btnGames_Click);
            this.btnJoinMac.Click += new System.EventHandler(this.btnJoinMac_Click);
            this.btnAutoJoin.Click += new System.EventHandler(this.btnAutoJoin_Click);
            this.btnCopyMac.Click += new System.EventHandler(this.btnCopyMac_Click);
            this.lvDevices.DoubleClick += new System.EventHandler(this.lvDevices_DoubleClick);
            this.lvDevices.SelectedIndexChanged += new System.EventHandler(this.lvDevices_SelectedIndexChanged);
            this.btnConnect.Click += new System.EventHandler(this.btnConnect_Click);
            this.btnPair.Click += new System.EventHandler(this.btnPair_Click);
            this.lvChannels.SelectedIndexChanged += new System.EventHandler(this.lvChannels_SelectedIndexChanged);
            this.btnDisconnect.Click += new System.EventHandler(this.btnDisconnect_Click);
            this.btnSelectFile.Click += new System.EventHandler(this.btnSelectFile_Click);
            this.btnSendFile.Click += new System.EventHandler(this.btnSendFile_Click);
            this.txtInput.KeyDown += new KeyEventHandler(this.txtInput_KeyDown);
            this.btnSend.Click += new System.EventHandler(this.btnSend_Click);
            this.txtNickname.Leave += new System.EventHandler(this.txtNickname_Leave);
            this.txtNickname.KeyDown += new KeyEventHandler(this.txtNickname_KeyDown);
            this.FormClosing += new FormClosingEventHandler(this.MainForm_FormClosing);

            // High-DPI scaling: set the design metrics only after Font and every child control
            // exist, so WinForms scales the whole control tree together.
            this.AutoScaleDimensions = new SizeF(96F, 96F);
            this.AutoScaleMode = AutoScaleMode.Dpi;
        }
    }
}
