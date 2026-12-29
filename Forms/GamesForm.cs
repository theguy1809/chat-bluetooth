using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using BluetoothChat.Controls;

namespace BluetoothChat.Forms
{
    /// <summary>
    /// Modeless game room: Chess, Caro and Tag played over the existing Bluetooth peer
    /// connections (or against the built-in Demo Peer). No Wi-Fi or internet is used.
    /// </summary>
    public sealed class GamesForm : Form
    {
        private sealed class PeerItem
        {
            public string PeerId;
            public string Display;
            public override string ToString() { return Display; }
        }

        private readonly ChatServer _server;
        private readonly UserPreferences _prefs;
        private readonly Label _lblTitle = new Label();
        private readonly Label _lblSubtitle = new Label();
        private readonly Label _lblOpponent = new Label();
        private readonly Label _lblStatus = new Label();
        private readonly Label _lblDifficulty = new Label();
        private readonly Label _lblDifficultyValue = new Label();
        private readonly ModernSlider _sldDifficulty = new ModernSlider();
        private readonly ModernButton _btnChess;
        private readonly ModernButton _btnCaro;
        private readonly ModernButton _btnTag;
        private readonly ModernButton _btnSabotage;
        private readonly ModernButton _btnInvite;
        private readonly ModernButton _btnResign;
        private readonly ModernButton _btnRematch;
        private readonly ModernButton _btnSabTask;
        private readonly ModernButton _btnSabStrike;
        private readonly ModernButton _btnSabReport;
        private readonly ModernButton _btnSabEmergency;
        private readonly ModernButton _btnSabStart;
        private readonly ModernDropDown _cboOpponent = new ModernDropDown();
        private readonly GameBoard _board = new GameBoard();
        private readonly SabotageBoard _sabBoard = new SabotageBoard();
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 600 };

        private GameKind _kind = GameKind.Chess;
        private BoardGame _game;
        private int _myPlayer = BoardGame.PlayerHost;
        private string _activePeerId;
        private string _opponentName = string.Empty;
        private bool _rematchPending;
        private string _premoveText;

        // Sabotage: the host runs _sab and broadcasts per-player snapshots; guests render _sabSnap.
        private SabotageGame _sab;
        private SabotageSnapshot _sabSnap;
        private long _sabSnapTick;
        private string _sabSelectedTarget;
        private int _sabLastEventSeq = -1;
        private int _sabLastBroadcastVersion = -1;

        private string _pendingPeerId;
        private string _pendingName = string.Empty;
        private GameKind _pendingKind;

        private string _notice;
        private DateTime _noticeUntil = DateTime.MinValue;
        private string _peerSignature = "?";
        private bool _layoutReady;
        private bool _closingHandled;
        private bool _inviteRowVisible = true;

        public GamesForm(ChatServer server) : this(server, null)
        {
        }

        public GamesForm(ChatServer server, UserPreferences prefs)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            _prefs = prefs;

            Text = Loc.GameWindowTitle;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Ui(9.5f);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            MinimizeBox = true;
            MaximizeBox = false;
            ShowInTaskbar = false;
            DoubleBuffered = true;

            _lblTitle.AutoSize = false;
            _lblTitle.Font = Theme.Ui(15.5f, FontStyle.Bold);
            _lblTitle.ForeColor = Theme.Text;
            _lblTitle.BackColor = Color.Transparent;
            _lblTitle.TextAlign = ContentAlignment.MiddleLeft;

            _lblSubtitle.AutoSize = false;
            _lblSubtitle.Font = Theme.Ui(9.5f);
            _lblSubtitle.ForeColor = Theme.TextMuted;
            _lblSubtitle.BackColor = Color.Transparent;
            _lblSubtitle.TextAlign = ContentAlignment.MiddleLeft;

            _lblOpponent.AutoSize = false;
            _lblOpponent.Font = Theme.Ui(9f, FontStyle.Bold);
            _lblOpponent.ForeColor = Theme.TextMuted;
            _lblOpponent.BackColor = Color.Transparent;
            _lblOpponent.TextAlign = ContentAlignment.MiddleLeft;

            _lblStatus.AutoSize = false;
            _lblStatus.Font = Theme.Ui(9.5f);
            _lblStatus.ForeColor = Theme.TextMuted;
            _lblStatus.BackColor = Color.Transparent;
            _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatus.AutoEllipsis = true;

            _lblDifficulty.AutoSize = false;
            _lblDifficulty.Font = Theme.Ui(9f, FontStyle.Bold);
            _lblDifficulty.ForeColor = Theme.TextMuted;
            _lblDifficulty.BackColor = Color.Transparent;
            _lblDifficulty.TextAlign = ContentAlignment.MiddleLeft;

            _lblDifficultyValue.AutoSize = false;
            _lblDifficultyValue.Font = Theme.Ui(9f, FontStyle.Bold);
            _lblDifficultyValue.ForeColor = Theme.Text;
            _lblDifficultyValue.BackColor = Color.Transparent;
            _lblDifficultyValue.TextAlign = ContentAlignment.MiddleRight;

            _sldDifficulty.Minimum = GameBot.MinChessDifficulty;
            _sldDifficulty.Maximum = GameBot.MaxChessDifficulty;
            _sldDifficulty.Value = _prefs != null
                ? GameBot.ClampChessDifficulty(_prefs.ChessDifficulty)
                : GameBot.ChessDifficulty;
            GameBot.ChessDifficulty = _sldDifficulty.Value;

            _btnChess = MakeButton(ModernButtonStyle.Secondary);
            _btnCaro = MakeButton(ModernButtonStyle.Secondary);
            _btnTag = MakeButton(ModernButtonStyle.Secondary);
            _btnSabotage = MakeButton(ModernButtonStyle.Secondary);
            _btnInvite = MakeButton(ModernButtonStyle.Primary);
            _btnResign = MakeButton(ModernButtonStyle.Danger);
            _btnRematch = MakeButton(ModernButtonStyle.Primary);
            _btnSabTask = MakeButton(ModernButtonStyle.Primary);
            _btnSabStrike = MakeButton(ModernButtonStyle.Danger);
            _btnSabReport = MakeButton(ModernButtonStyle.Primary);
            _btnSabEmergency = MakeButton(ModernButtonStyle.Secondary);
            _btnSabStart = MakeButton(ModernButtonStyle.Primary);

            _cboOpponent.Font = Theme.Ui(9.5f);
            _cboOpponent.AccessibleName = Loc.GameOpponentLabel;
            _cboOpponent.PlaceholderText = Loc.NoOpponentAvailable;

            _board.BackColor = Theme.Bg;
            _board.Placeholder = Loc.GameBoardPlaceholder;
            _sabBoard.BackColor = Theme.Bg;
            _sabBoard.Visible = false;

            foreach (ModernButton action in new[] { _btnSabTask, _btnSabStrike, _btnSabReport, _btnSabEmergency, _btnSabStart })
                action.Visible = false;

            Controls.AddRange(new Control[]
            {
                _lblTitle, _lblSubtitle, _lblOpponent, _lblStatus,
                _lblDifficulty, _sldDifficulty, _lblDifficultyValue, _cboOpponent,
                _btnChess, _btnCaro, _btnTag, _btnSabotage, _btnInvite, _btnResign, _btnRematch,
                _btnSabTask, _btnSabStrike, _btnSabReport, _btnSabEmergency, _btnSabStart, _board, _sabBoard
            });

            _btnChess.Click += (s, e) => SelectGame(GameKind.Chess);
            _btnCaro.Click += (s, e) => SelectGame(GameKind.Caro);
            _btnTag.Click += (s, e) => SelectGame(GameKind.Tag);
            _btnSabotage.Click += (s, e) => SelectGame(GameKind.Sabotage);
            _btnInvite.Click += (s, e) => Invite();
            _btnResign.Click += (s, e) => Resign();
            _btnRematch.Click += (s, e) => Rematch();
            _cboOpponent.SelectedIndexChanged += (s, e) =>
            {
                RefreshStatus();
                UpdateGameUi();
                if (_layoutReady) LayoutControls();
            };
            _sldDifficulty.ValueChanged += (s, e) => OnDifficultyChanged();
            _board.CellClicked += OnBoardCellClicked;
            _board.CancelClicked += CancelChessPreMove;
            _sabBoard.RoomClicked += OnSabRoomClicked;
            _sabBoard.PlayerClicked += OnSabPlayerClicked;
            _sabBoard.VoteClicked += OnSabVoteClicked;
            _sabBoard.TaskSolved += OnSabTaskSolved;
            _sabBoard.TaskCancelled += () => UpdateGameUi();
            _btnSabTask.Click += (s, e) => StartOwnTask();
            _btnSabStrike.Click += (s, e) => DoStrike();
            _btnSabReport.Click += (s, e) => DoReport();
            _btnSabEmergency.Click += (s, e) => DoEmergency();
            _btnSabStart.Click += (s, e) => StartSabotageGame();

            _server.GameDataReceived += Server_GameDataReceived;
            _server.PeerConnected += Server_PeerUpdated;
            _server.PeerUpdated += Server_PeerUpdated;
            _server.PeerDisconnected += Server_PeerDisconnected;
            _server.PeerDropped += Server_PeerDropped;

            _timer.Tick += (s, e) => OnTimerTick();
            _timer.Start();

            FormClosing += GamesForm_FormClosing;
            FormClosed += (s, e) => Dispose();
        }

        private static ModernButton MakeButton(ModernButtonStyle style)
        {
            return new ModernButton
            {
                ButtonStyle = style,
                CornerRadius = 17,
                Font = Theme.Ui(9.5f, FontStyle.Bold),
                TabStop = true
            };
        }

        // ---------------------------------------------------------------- scaling + layout

        private int S(int design)
        {
            float scale = DeviceDpi > 0 ? DeviceDpi / 96f : 1f;
            return (int)Math.Round(design * scale);
        }

        private static int Measure(Control control, string text)
        {
            if (control == null || string.IsNullOrEmpty(text)) return 0;
            Size size = TextRenderer.MeasureText(text, control.Font, new Size(4000, 400),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            return size.Width;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && _game != null && _game.Kind == GameKind.Chess && !_game.IsOver &&
                (_premoveText != null || _board.SelectedRow >= 0))
            {
                CancelChessPreMove();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!_layoutReady)
            {
                // Keep the whole game room inside the current screen's working area, even on
                // small or high-DPI displays where the design size would not fit.
                Rectangle work = Screen.FromControl(this).WorkingArea;
                int chromeW = Width - ClientSize.Width;
                int chromeH = Height - ClientSize.Height;
                int maxOuterW = Math.Max(S(560) + chromeW, work.Width - S(16));
                int maxOuterH = Math.Max(S(480) + chromeH, work.Height - S(16));
                MinimumSize = new Size(Math.Min(S(840), maxOuterW), Math.Min(S(690), maxOuterH));
                int clientW = Math.Min(S(920), maxOuterW - chromeW);
                int clientH = Math.Min(S(750), maxOuterH - chromeH);
                ClientSize = new Size(Math.Max(S(520), clientW), Math.Max(S(440), clientH));
                _layoutReady = true;
            }
            ApplyLanguage();
            RefreshOpponents();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Rectangle work = Screen.FromControl(this).WorkingArea;
            int x = Owner != null ? Owner.Left + (Owner.Width - Width) / 2 : Left;
            int y = Owner != null ? Owner.Top + (Owner.Height - Height) / 2 : Top;
            x = Math.Max(work.Left, Math.Min(x, work.Right - Width));
            y = Math.Max(work.Top, Math.Min(y, work.Bottom - Height));
            Location = new Point(x, y);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutControls();
        }

        private void LayoutControls()
        {
            if (!_layoutReady || IsDisposed) return;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;

            int pad = S(18);
            _lblTitle.Location = new Point(pad, S(8));
            _lblTitle.Size = new Size(Math.Max(0, w - pad * 2), S(30));
            _lblSubtitle.Location = new Point(pad, S(38));
            _lblSubtitle.Size = new Size(Math.Max(0, w - pad * 2), S(22));

            int rowY = S(74);
            int rowH = S(34);
            int x = pad;

            ApplyTabWidth(_btnChess, Loc.GameName(GameKind.Chess), 96);
            ApplyTabWidth(_btnCaro, Loc.GameName(GameKind.Caro), 84);
            ApplyTabWidth(_btnTag, Loc.GameName(GameKind.Tag), 96);
            ApplyTabWidth(_btnSabotage, Loc.GameName(GameKind.Sabotage), 104);
            foreach (ModernButton b in new[] { _btnChess, _btnCaro, _btnTag, _btnSabotage })
            {
                b.Location = new Point(x, rowY);
                b.Height = rowH;
                x += b.Width + S(8);
            }
            int controlsLeft = x;

            bool sabotage = _kind == GameKind.Sabotage;
            bool sabHost = sabotage && _sab != null && _myPlayer == BoardGame.PlayerHost;
            bool sabLobby = sabHost && _sab.IsLobby;

            bool sabPendingOnly = sabotage && _pendingPeerId != null && _sab == null && _sabSnap == null;
            _btnInvite.Text = _pendingPeerId != null
                ? Loc.GameWaitingButton
                : (sabLobby ? Loc.SabInvitePlayerButton : Loc.GameInviteButton);
            int inviteW = Math.Max(S(124), Measure(_btnInvite, _btnInvite.Text) + S(30));
            int inviteX = w - pad - inviteW;
            _btnInvite.Location = new Point(inviteX, rowY);
            _btnInvite.Size = new Size(inviteW, rowH);

            _lblOpponent.Text = Loc.GameOpponentLabel;
            int oppLabelW = Math.Max(S(64), Measure(_lblOpponent, _lblOpponent.Text) + S(16));
            int comboRight = inviteX - S(10);
            _cboOpponent.ItemHeight = S(30);
            _cboOpponent.DropDownHeight = S(240);
            int available = comboRight - controlsLeft - S(12);
            bool showOppLabel = available >= oppLabelW + S(8) + S(120);
            int labelW = showOppLabel ? oppLabelW : 0;
            int comboW = Math.Min(S(280), Math.Max(S(96), available - labelW - (showOppLabel ? S(8) : 0)));
            int comboX = Math.Max(controlsLeft, comboRight - comboW);
            int oppLabelX = Math.Max(controlsLeft, comboX - S(8) - oppLabelW);
            _lblOpponent.Visible = _inviteRowVisible && showOppLabel;
            _lblOpponent.Location = new Point(oppLabelX, rowY);
            _lblOpponent.Size = new Size(oppLabelW, rowH);
            _cboOpponent.Visible = _inviteRowVisible;
            _cboOpponent.Location = new Point(comboX, rowY);
            _cboOpponent.Size = new Size(comboW, rowH);
            _btnInvite.Visible = _inviteRowVisible;

            int statusY = rowY + rowH + S(10);
            bool showDifficulty = _kind == GameKind.Chess && DemoOpponentSelected();
            _lblDifficulty.Visible = showDifficulty;
            _lblDifficultyValue.Visible = showDifficulty;
            _sldDifficulty.Visible = showDifficulty;

            int statusRight = w - pad;
            if (showDifficulty)
            {
                _lblDifficulty.Text = Loc.ChessDifficultyLabel;
                _lblDifficultyValue.Text = Loc.ChessDifficultyName(_sldDifficulty.Value);

                int maxValueW = 0;
                for (int i = GameBot.MinChessDifficulty; i <= GameBot.MaxChessDifficulty; i++)
                    maxValueW = Math.Max(maxValueW, Measure(_lblDifficultyValue, Loc.ChessDifficultyName(i)));

                int diffLabelW = Math.Max(S(56), Measure(_lblDifficulty, _lblDifficulty.Text) + S(4));
                int diffValueW = Math.Max(S(48), maxValueW + S(4));
                int diffSliderW = S(120);
                int gapLabel = S(8);
                int gapValue = S(6);
                int gapStatus = S(12);
                int minStatusW = S(120);
                int availableW = Math.Max(S(240), w - pad * 2);
                int maxDiffW = Math.Max(S(120), availableW - minStatusW - gapStatus);
                int wanted = diffLabelW + gapLabel + diffSliderW + gapValue + diffValueW;
                if (wanted > maxDiffW)
                {
                    int shrunk = Math.Max(S(64), diffSliderW - (wanted - maxDiffW));
                    if (diffLabelW + gapLabel + shrunk + gapValue + diffValueW > maxDiffW)
                        shrunk = Math.Max(S(40), maxDiffW - diffLabelW - gapLabel - gapValue - diffValueW);
                    diffSliderW = shrunk;
                }

                int totalW = diffLabelW + gapLabel + diffSliderW + gapValue + diffValueW;
                int diffX = Math.Max(pad, w - pad - totalW);
                int diffY = statusY;
                int diffH = S(28);
                _lblDifficulty.Location = new Point(diffX, diffY);
                _lblDifficulty.Size = new Size(diffLabelW, diffH);
                _sldDifficulty.Location = new Point(diffX + diffLabelW + gapLabel, diffY);
                _sldDifficulty.Size = new Size(diffSliderW, diffH);
                _lblDifficultyValue.Location = new Point(diffX + diffLabelW + gapLabel + diffSliderW + gapValue, diffY);
                _lblDifficultyValue.Size = new Size(diffValueW, diffH);
                statusRight = Math.Max(pad + S(40), diffX - gapStatus);
            }

            _lblStatus.Location = new Point(pad, statusY);
            _lblStatus.Size = new Size(Math.Max(0, statusRight - pad), S(26));

            int bottomH = S(36);
            int bottomY = h - pad - bottomH;
            _btnRematch.Text = sabotage ? Loc.SabNewRoundButton : Loc.GameRematchButton;
            _btnResign.Text = sabotage
                ? (sabPendingOnly ? Loc.SabCancelInviteButton
                    : (sabHost && _sab.IsLobby ? Loc.SabCancelLobbyButton
                        : (sabHost && _sab.IsLive ? Loc.SabEndMatchButton : Loc.SabLeaveButton)))
                : Loc.GameResignButton;
            int rematchW = Math.Max(S(112), Measure(_btnRematch, _btnRematch.Text) + S(30));
            int resignW = Math.Max(S(104), Measure(_btnResign, _btnResign.Text) + S(30));
            _btnRematch.Location = new Point(w - pad - rematchW, bottomY);
            _btnRematch.Size = new Size(rematchW, bottomH);
            _btnResign.Location = new Point(_btnRematch.Left - S(8) - resignW, bottomY);
            _btnResign.Size = new Size(resignW, bottomH);

            int boardTop = statusY + S(26) + S(8);
            int actionRowH = S(34);
            int actionsY = bottomY - S(8) - actionRowH;
            int boardBottom = sabotage ? actionsY - S(10) : bottomY - S(10);
            int availH = Math.Max(S(220), boardBottom - boardTop);
            int availW = Math.Max(S(240), w - pad * 2);

            if (sabotage)
            {
                _sabBoard.Location = new Point(pad, boardTop);
                _sabBoard.Size = new Size(availW, availH);

                int ax = pad;
                foreach (ModernButton b in new[] { _btnSabStart, _btnSabTask, _btnSabStrike, _btnSabReport, _btnSabEmergency })
                {
                    if (!b.Visible) continue;
                    int bw = Math.Max(S(92), Measure(b, b.Text) + S(30));
                    b.Location = new Point(ax, actionsY);
                    b.Size = new Size(bw, actionRowH);
                    ax += bw + S(8);
                }
                _board.Location = new Point((w - Math.Min(availW, availH)) / 2, boardTop);
                _board.Size = new Size(Math.Min(availW, availH), Math.Min(availW, availH));
            }
            else
            {
                int side = Math.Max(S(260), Math.Min(availW - S(16), availH));
                int bx = (w - side) / 2;
                int by = boardTop + Math.Max(0, (availH - side) / 2);
                _board.Location = new Point(bx, by);
                _board.Size = new Size(side, side);
            }
        }

        private void ApplyTabWidth(ModernButton button, string text, int minDesign)
        {
            if (!string.Equals(button.Text, text, StringComparison.Ordinal)) button.Text = text;
            int width = Math.Max(S(minDesign), Measure(button, text) + S(30));
            if (button.Width != width) button.Width = width;
            if (button.Height != S(34)) button.Height = S(34);
        }

        // ---------------------------------------------------------------- language

        public void ApplyLanguage()
        {
            if (IsDisposed) return;
            Text = Loc.GameWindowTitle;
            _lblTitle.Text = Loc.GameWindowTitle;
            _lblSubtitle.Text = Loc.GameSubtitle;
            _lblOpponent.Text = Loc.GameOpponentLabel;
            _cboOpponent.AccessibleName = Loc.GameOpponentLabel;
            _cboOpponent.PlaceholderText = Loc.NoOpponentAvailable;
            _btnChess.Text = Loc.GameName(GameKind.Chess);
            _btnCaro.Text = Loc.GameName(GameKind.Caro);
            _btnTag.Text = Loc.GameName(GameKind.Tag);
            _btnSabotage.Text = Loc.GameName(GameKind.Sabotage);
            _btnResign.Text = Loc.GameResignButton;
            _btnRematch.Text = Loc.GameRematchButton;
            UpdateDifficultyLabels();
            _board.Placeholder = Loc.GameBoardPlaceholder;
            UpdateGameButtons();
            _board.Invalidate();
            _sabBoard.Invalidate();
            RefreshStatus();
            UpdateGameUi();
            LayoutControls();
        }

        private void UpdateGameButtons()
        {
            SetTabStyle(_btnChess, _kind == GameKind.Chess);
            SetTabStyle(_btnCaro, _kind == GameKind.Caro);
            SetTabStyle(_btnTag, _kind == GameKind.Tag);
            SetTabStyle(_btnSabotage, _kind == GameKind.Sabotage);
        }

        private static void SetTabStyle(ModernButton button, bool selected)
        {
            ModernButtonStyle style = selected ? ModernButtonStyle.Primary : ModernButtonStyle.Secondary;
            if (button.ButtonStyle != style) button.ButtonStyle = style;
            button.Invalidate();
        }

        private bool SabotageAwaitingHost
        {
            get
            {
                return _kind == GameKind.Sabotage && _sab == null && _sabSnap == null &&
                       _activePeerId != null && _myPlayer == BoardGame.PlayerGuest;
            }
        }

        private void SelectGame(GameKind kind)
        {
            if (_kind == kind) return;
            // A live board game or an open Sabotage lobby/match locks the tab strip.
            if (_kind == GameKind.Sabotage && (_sab != null || _sabSnap != null || SabotageAwaitingHost)) return;
            if (kind == GameKind.Sabotage && _game != null && !_game.IsOver) return;
            _kind = kind;
            // Switching tabs after a finished match returns to the lobby for the new game.
            if (_game != null && _game.IsOver)
            {
                _game = null;
                _activePeerId = null;
                _rematchPending = false;
                _premoveText = null;
                _board.SetGame(null, BoardGame.PlayerHost);
                _board.Invalidate();
            }
            _peerSignature = "?";
            UpdateGameButtons();
            RefreshOpponents();
            RefreshStatus();
            UpdateGameUi();
            if (_layoutReady) LayoutControls();
        }

        // ---------------------------------------------------------------- opponents

        private PeerSession FindPeer(string peerId)
        {
            if (string.IsNullOrWhiteSpace(peerId)) return null;
            foreach (PeerSession peer in _server.Peers)
            {
                if (string.Equals(peer.PeerId, peerId, StringComparison.OrdinalIgnoreCase)) return peer;
            }
            return null;
        }

        private static string PeerAddressLabel(PeerSession peer)
        {
            if (string.Equals(peer.PeerId, ChatServer.DemoPeerId, StringComparison.OrdinalIgnoreCase))
                return Loc.LocalDemoAddress;
            return peer.AddressText;
        }

        private bool DemoOpponentSelected()
        {
            var item = _cboOpponent.SelectedItem as PeerItem;
            if (item != null)
                return string.Equals(item.PeerId, ChatServer.DemoPeerId, StringComparison.OrdinalIgnoreCase);
            return _activePeerId != null &&
                   string.Equals(_activePeerId, ChatServer.DemoPeerId, StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateDifficultyLabels()
        {
            _lblDifficulty.Text = Loc.ChessDifficultyLabel;
            _lblDifficultyValue.Text = Loc.ChessDifficultyName(_sldDifficulty.Value);
            _sldDifficulty.AccessibleName = Loc.ChessDifficultyLabel;
            _sldDifficulty.AccessibleDescription = _lblDifficultyValue.Text;
        }

        private void OnDifficultyChanged()
        {
            int level = GameBot.ClampChessDifficulty(_sldDifficulty.Value);
            GameBot.ChessDifficulty = level;
            UpdateDifficultyLabels();
            if (_prefs != null)
            {
                _prefs.ChessDifficulty = level;
                _prefs.Save();
            }
            if (_layoutReady) LayoutControls();
        }

        private void RefreshOpponents()
        {
            if (IsDisposed || _cboOpponent == null) return;

            string requiredCap = _kind == GameKind.Sabotage ? Protocol.CapSabotage : Protocol.CapGames;
            var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_sab != null)
            {
                foreach (SabotagePlayer sp in _sab.Players)
                {
                    if (!sp.IsHost && !string.IsNullOrEmpty(sp.PeerId)) excluded.Add(sp.PeerId);
                }
            }

            var peers = new List<PeerSession>();
            foreach (PeerSession peer in _server.Peers)
            {
                if (peer.IsClosed) continue;
                if (excluded.Contains(peer.PeerId)) continue;
                if (!peer.Supports(requiredCap)) continue;
                peers.Add(peer);
            }
            peers.Sort((a, b) => string.Compare(a.Nickname, b.Nickname, StringComparison.CurrentCultureIgnoreCase));

            string signature = string.Join("|", peers.Select(p => p.PeerId + ":" + p.Nickname));
            if (signature == _peerSignature) return;
            _peerSignature = signature;

            string previous = (_cboOpponent.SelectedItem as PeerItem)?.PeerId;
            _cboOpponent.BeginUpdate();
            _cboOpponent.Items.Clear();
            int select = -1;
            foreach (PeerSession peer in peers)
            {
                var item = new PeerItem
                {
                    PeerId = peer.PeerId,
                    Display = peer.Nickname + "  ·  " + PeerAddressLabel(peer)
                };
                int index = _cboOpponent.Items.Add(item);
                if (previous != null && string.Equals(previous, peer.PeerId, StringComparison.OrdinalIgnoreCase))
                    select = index;
            }
            if (select < 0 && _cboOpponent.Items.Count > 0) select = 0;
            if (select >= 0) _cboOpponent.SelectedIndex = select;
            _cboOpponent.EndUpdate();

            RefreshStatus();
            UpdateGameUi();
            if (_layoutReady) LayoutControls();
        }

        private void SetNotice(string text, int seconds = 6)
        {
            _notice = text;
            _noticeUntil = string.IsNullOrEmpty(text) ? DateTime.MinValue : DateTime.UtcNow.AddSeconds(seconds);
            RefreshStatus();
        }

        private void OnTimerTick()
        {
            if (IsDisposed) return;

            bool changed = false;
            if (!string.IsNullOrEmpty(_notice) && DateTime.UtcNow >= _noticeUntil)
            {
                _notice = null;
                changed = true;
            }

            if (_activePeerId != null)
            {
                PeerSession active = FindPeer(_activePeerId);
                string name = active != null ? active.Nickname : _opponentName;
                if (!string.IsNullOrEmpty(name) && name != _opponentName)
                {
                    _opponentName = name;
                    changed = true;
                }
                if (active == null && _game != null && !_game.IsOver)
                {
                    _game.EndEarly(_myPlayer, "disconnect");
                    ClearPreMoveState();
                    _board.Invalidate();
                    RefreshStatus();
                    UpdateGameUi();
                }
            }

            // Sabotage host: advance timers and local bots, then push snapshots when state changed.
            if (_sab != null && _myPlayer == BoardGame.PlayerHost && !IsDisposed)
            {
                long now = Environment.TickCount64;
                if (_sab.IsLive)
                {
                    _sab.Tick(now);
                    SabotageBot.Step(_sab, now);
                }
                if (_sab.Version != _sabLastBroadcastVersion) SyncSabotage();
            }
            if (_kind == GameKind.Sabotage && _sabSnap != null)
            {
                _sabBoard.Invalidate();
                if (_sabSnap.IsMeeting) RefreshStatus();
            }

            RefreshOpponents();
            if (changed)
            {
                RefreshStatus();
                UpdateGameUi();
            }
        }

        private void Post(Action action)
        {
            if (IsDisposed || action == null) return;
            try
            {
                if (!IsHandleCreated) return;
                if (InvokeRequired) BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void Server_GameDataReceived(PeerSession source, string data)
        {
            if (source == null) return;
            string peerId = source.PeerId;
            string peerName = source.Nickname;
            string json = data;
            Post(() => HandleGameData(peerId, peerName, json));
        }

        /// <summary>Called by MainForm when a GAME frame arrives (including the first invite that opens this form).</summary>
        public void HandleIncomingGame(PeerSession source, string data)
        {
            if (IsDisposed || source == null) return;
            HandleGameData(source.PeerId, source.Nickname, data);
        }

        private void Server_PeerUpdated(PeerSession peer)
        {
            Post(RefreshOpponents);
        }

        private void Server_PeerDisconnected(string peerId, string reason)
        {
            string id = peerId;
            Post(() => HandlePeerGone(id));
        }

        private void Server_PeerDropped(PeerSession peer, string reason)
        {
            if (peer == null) return;
            string id = peer.PeerId;
            Post(() => HandlePeerGone(id));
        }

        private void HandlePeerGone(string peerId)
        {
            if (IsDisposed || string.IsNullOrEmpty(peerId)) return;

            if (_pendingPeerId != null && string.Equals(_pendingPeerId, peerId, StringComparison.OrdinalIgnoreCase))
            {
                _pendingPeerId = null;
                _pendingName = string.Empty;
                SetNotice(Loc.GameRematchNeedsPeer);
            }

            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                SabotagePlayer sp = _sab.FindByPeer(peerId);
                if (sp != null && !sp.IsHost)
                {
                    string leftName;
                    if (_sab.PlayerLeft(sp.Id, Environment.TickCount64, out leftName))
                    {
                        _peerSignature = "?";
                        SyncSabotage();
                    }
                }
            }
            else if (_sab == null && _kind == GameKind.Sabotage && _activePeerId != null &&
                     string.Equals(_activePeerId, peerId, StringComparison.OrdinalIgnoreCase))
            {
                // A Sabotage guest lost the host (mid-match, in the lobby, or while joining).
                bool wasPending = _pendingPeerId != null && string.Equals(_pendingPeerId, peerId, StringComparison.OrdinalIgnoreCase);
                _sabSnap = null;
                _sabSelectedTarget = null;
                _sabLastEventSeq = -1;
                _sabBoard.SetSnapshot(null);
                _activePeerId = null;
                _rematchPending = false;
                if (wasPending)
                {
                    _pendingPeerId = null;
                    _pendingName = string.Empty;
                }
                SetNotice(Loc.SabNoticeHostLeft);
            }

            if (_activePeerId != null && string.Equals(_activePeerId, peerId, StringComparison.OrdinalIgnoreCase))
            {
                if (_game != null && !_game.IsOver)
                {
                    _game.EndEarly(_myPlayer, "disconnect");
                    ClearPreMoveState();
                    _board.Invalidate();
                }
                _rematchPending = false;
            }

            _peerSignature = "?";
            RefreshOpponents();
            RefreshStatus();
            UpdateGameUi();
        }

        // ---------------------------------------------------------------- game protocol

        private void HandleGameData(string peerId, string peerName, string json)
        {
            if (IsDisposed || string.IsNullOrWhiteSpace(peerId)) return;
            GameMessage msg = GameMessage.TryParse(json);
            if (msg == null || string.IsNullOrWhiteSpace(msg.Action)) return;

            string action = msg.Action;
            string fromName = string.IsNullOrWhiteSpace(msg.From) ? peerName : msg.From;

            if (action == GameActions.Invite)
            {
                GameKind kind;
                if (!GameKinds.TryParse(msg.Game, out kind))
                {
                    SendGame(peerId, new GameMessage { Action = GameActions.Decline, Note = "unsupported" });
                    return;
                }

                bool busy;
                if (kind == GameKind.Sabotage)
                {
                    // An open Sabotage lobby takes more guests; a live, ended or full session does not.
                    busy = _pendingPeerId != null ||
                           (_sab != null ? (!_sab.IsLobby || _sab.Players.Count >= SabotageRules.MaxPlayers) : _sabSnap != null);
                }
                else
                {
                    busy = _pendingPeerId != null || (_game != null && !_game.IsOver) || _sab != null || _sabSnap != null;
                }
                if (busy)
                {
                    SendGame(peerId, new GameMessage { Action = GameActions.Decline, Game = GameKinds.ToWire(kind), Note = "busy" });
                    return;
                }

                PeerSession inviter = FindPeer(peerId);
                if (inviter == null) return;
                if (kind == GameKind.Sabotage && !inviter.Supports(Protocol.CapSabotage))
                {
                    SendGame(peerId, new GameMessage { Action = GameActions.Decline, Game = "sabotage", Note = "unsupported" });
                    return;
                }

                DialogResult answer = MessageBox.Show(this,
                    Loc.GameInvitePrompt(fromName, Loc.GameName(kind)),
                    Loc.GameInviteTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes)
                {
                    SendGame(peerId, new GameMessage { Action = GameActions.Decline, Game = GameKinds.ToWire(kind) });
                    return;
                }

                if (FindPeer(peerId) == null) return;
                _pendingPeerId = null;
                _pendingName = string.Empty;
                StartActive(kind, peerId, fromName, BoardGame.PlayerGuest);
                SendGame(peerId, new GameMessage { Action = GameActions.Accept, Game = GameKinds.ToWire(kind) });
                RefreshStatus();
                UpdateGameUi();
                return;
            }

            if (action == GameActions.Accept)
            {
                if (_pendingPeerId == null || !string.Equals(_pendingPeerId, peerId, StringComparison.OrdinalIgnoreCase)) return;
                GameKind kind = _pendingKind;
                string name = _pendingName;
                _pendingPeerId = null;
                _pendingName = string.Empty;

                if (kind == GameKind.Sabotage && _kind == GameKind.Sabotage && _myPlayer == BoardGame.PlayerHost && _sab != null)
                {
                    // A further guest accepted an invite to the open lobby.
                    if (_sab.FindByPeer(peerId) != null)
                    {
                        // Already seated (e.g. the Demo Peer added its bots when the invite opened).
                        SyncSabotage(true);
                        RefreshStatus();
                        UpdateGameUi();
                        return;
                    }
                    if (_sab.IsLobby && _sab.Players.Count < SabotageRules.MaxPlayers)
                    {
                        SabotagePlayer added = AddSabotageGuest(peerId, name);
                        if (added != null)
                        {
                            SyncSabotage(true);
                            RefreshStatus();
                            UpdateGameUi();
                            return;
                        }
                    }
                    SendGame(peerId, new GameMessage { Action = GameActions.SabEnd, Game = "sabotage", Note = "full" });
                    SetNotice(Loc.SabNoticeLobbyFull);
                    RefreshStatus();
                    UpdateGameUi();
                    return;
                }

                StartActive(kind, peerId, name, BoardGame.PlayerHost);
                return;
            }

            if (action == GameActions.Decline)
            {
                if (_pendingPeerId != null && string.Equals(_pendingPeerId, peerId, StringComparison.OrdinalIgnoreCase))
                {
                    _pendingPeerId = null;
                    _pendingName = string.Empty;
                    SetNotice(Loc.GameDeclined(fromName));
                    RefreshOpponents();
                }
                return;
            }

            if (action == GameActions.Cancel)
            {
                if (_pendingPeerId != null && string.Equals(_pendingPeerId, peerId, StringComparison.OrdinalIgnoreCase))
                {
                    _pendingPeerId = null;
                    _pendingName = string.Empty;
                    SetNotice(Loc.GameInviteCancelled(fromName));
                    RefreshOpponents();
                }
                return;
            }

            // ---- Sabotage frames. Guests render snapshots; the host accepts actions from any seated peer.
            if (action == GameActions.SabState)
            {
                if (_kind != GameKind.Sabotage || _sab != null || _myPlayer == BoardGame.PlayerHost) return;
                if (_sabSnap != null && _activePeerId != null && !string.Equals(_activePeerId, peerId, StringComparison.OrdinalIgnoreCase)) return;
                if (_pendingPeerId != null && !string.Equals(_pendingPeerId, peerId, StringComparison.OrdinalIgnoreCase)) return;
                PeerSession hostPeer = FindPeer(peerId);
                if (hostPeer == null || !hostPeer.Supports(Protocol.CapSabotage)) return;
                SabotageSnapshot snap = SabotageSnapshot.TryParse(msg.Data);
                if (snap == null) return;

                if (_sabSnap == null)
                {
                    _activePeerId = peerId;
                    _opponentName = string.IsNullOrWhiteSpace(hostPeer.Nickname) ? fromName : hostPeer.Nickname;
                    _myPlayer = BoardGame.PlayerGuest;
                    _sabLastEventSeq = -1;
                    _sabSelectedTarget = null;
                    _rematchPending = false;
                    _notice = null;
                    _noticeUntil = DateTime.MinValue;
                }
                SetSabotageSnapshot(snap);
                return;
            }

            if (action == GameActions.SabEnd)
            {
                if (_kind != GameKind.Sabotage || _myPlayer == BoardGame.PlayerHost) return;
                bool fromActive = _activePeerId != null && string.Equals(_activePeerId, peerId, StringComparison.OrdinalIgnoreCase);
                bool hadSnap = _sabSnap != null;
                if (hadSnap && _activePeerId != null && !fromActive) return;
                string note = msg.Note ?? string.Empty;
                if (_pendingPeerId != null && string.Equals(_pendingPeerId, peerId, StringComparison.OrdinalIgnoreCase))
                {
                    _pendingPeerId = null;
                    _pendingName = string.Empty;
                }
                _sabSnap = null;
                _sabSelectedTarget = null;
                _sabLastEventSeq = -1;
                _sabBoard.SetSnapshot(null);
                if (fromActive || hadSnap) _activePeerId = null;
                _rematchPending = false;
                bool full = note == "full" || note == "busy";
                SetNotice(full ? Loc.SabNoticeLobbyFull : (note == "host-closed" ? Loc.SabNoticeHostClosed : Loc.SabNoticeHostLeft));
                _peerSignature = "?";
                RefreshOpponents();
                return;
            }

            if (action == GameActions.SabAction)
            {
                if (_sab == null || _myPlayer != BoardGame.PlayerHost) return;
                HandleSabotageAction(peerId, msg);
                return;
            }

            if ((action == GameActions.RematchRequest || action == GameActions.Rematch) &&
                string.Equals(msg.Game, "sabotage", StringComparison.OrdinalIgnoreCase))
            {
                if (_sab != null && _myPlayer == BoardGame.PlayerHost)
                {
                    if (action == GameActions.RematchRequest && _sab.IsEnded &&
                        _sab.FindByPeer(peerId) != null)
                    {
                        ResetSabotageToLobby();
                        SendGame(peerId, new GameMessage { Action = GameActions.Rematch, Game = "sabotage" }, true);
                    }
                }
                else if (action == GameActions.Rematch)
                {
                    _rematchPending = false;
                    RefreshStatus();
                    UpdateGameUi();
                }
                return;
            }

            // Everything below must come from the opponent in the active board match.
            if (_activePeerId == null || !string.Equals(_activePeerId, peerId, StringComparison.OrdinalIgnoreCase)) return;

            if (action == GameActions.Move)
            {
                if (_game == null || _game.IsOver) return;
                if (_game.CurrentPlayer == _myPlayer) return; // not the opponent's turn
                if (msg.Move == null) return;
                if (_game.TryApplyMove(msg.Move))
                {
                    _board.ClearSelection();
                    _board.Invalidate();
                    if (_game.Kind == GameKind.Chess) TryExecutePreMove();
                    RefreshStatus();
                    UpdateGameUi();
                }
                return;
            }

            if (action == GameActions.Resign)
            {
                if (_game == null || _game.IsOver) return;
                _game.EndEarly(_myPlayer, "resign");
                ClearPreMoveState();
                _board.Invalidate();
                RefreshStatus();
                UpdateGameUi();
                return;
            }

            if (action == GameActions.RematchRequest)
            {
                if (_game == null || !_game.IsOver) return;
                if (_myPlayer != BoardGame.PlayerHost) return;
                ResetGame();
                SendGame(peerId, new GameMessage { Action = GameActions.Rematch, Game = GameKinds.ToWire(_kind) });
                RefreshStatus();
                UpdateGameUi();
                return;
            }

            if (action == GameActions.Rematch)
            {
                if (_game == null || !_game.IsOver) return;
                if (_myPlayer != BoardGame.PlayerGuest) return;
                ResetGame();
                RefreshStatus();
                UpdateGameUi();
            }
        }

        private async void SendGame(string peerId, GameMessage message, bool quiet = false)
        {
            if (string.IsNullOrWhiteSpace(peerId) || message == null) return;
            try
            {
                await _server.SendGameAsync(peerId, message.ToJson());
            }
            catch (Exception ex)
            {
                if (quiet)
                {
                    // Broadcast failures are handled by the peer-disconnected events.
                    Post(() => { _peerSignature = "?"; RefreshOpponents(); });
                    return;
                }
                string notice = ex.Message == Loc.GamePeerUnsupported
                    ? ex.Message
                    : Loc.GameSendFailed(ex.Message);
                string failedPeer = peerId;
                Post(() =>
                {
                    if (_pendingPeerId != null && string.Equals(_pendingPeerId, failedPeer, StringComparison.OrdinalIgnoreCase))
                    {
                        _pendingPeerId = null;
                        _pendingName = string.Empty;
                    }
                    _rematchPending = false;
                    _peerSignature = "?";
                    RefreshOpponents();
                    SetNotice(notice);
                    RefreshStatus();
                    UpdateGameUi();
                });
            }
        }

        // ---------------------------------------------------------------- actions

        private void StartActive(GameKind kind, string peerId, string peerName, int myPlayer)
        {
            _kind = kind;
            _activePeerId = peerId;
            _opponentName = string.IsNullOrWhiteSpace(peerName) ? "?" : peerName;
            _myPlayer = myPlayer;
            _rematchPending = false;
            _premoveText = null;
            _notice = null;
            _noticeUntil = DateTime.MinValue;

            if (kind == GameKind.Sabotage)
            {
                _game = null;
                _board.SetGame(null, BoardGame.PlayerHost);
                _sab = null;
                _sabSnap = null;
                _sabSelectedTarget = null;
                _sabLastEventSeq = -1;
                _sabLastBroadcastVersion = -1;
                _sabBoard.SetSnapshot(null);

                if (myPlayer == BoardGame.PlayerHost)
                {
                    _sab = new SabotageGame(_server.Nickname);
                    AddSabotageGuest(peerId, peerName);
                    _peerSignature = "?";
                    SyncSabotage(true);
                }
            }
            else
            {
                _sab = null;
                _sabSnap = null;
                _sabSelectedTarget = null;
                _sabLastEventSeq = -1;
                _sabLastBroadcastVersion = -1;
                _sabBoard.SetSnapshot(null);
                _game = GameKinds.Create(kind);
                _board.SetGame(_game, _myPlayer);
            }

            UpdateGameButtons();
            RefreshOpponents();
            RefreshStatus();
            UpdateGameUi();
            if (_layoutReady) LayoutControls();
        }

        private void ResetGame()
        {
            if (_game == null) return;
            _game = GameKinds.Create(_kind);
            _rematchPending = false;
            _premoveText = null;
            _notice = null;
            _noticeUntil = DateTime.MinValue;
            _board.SetGame(_game, _myPlayer);
            _board.Invalidate();
            RefreshStatus();
            UpdateGameUi();
        }

        private void Invite()
        {
            if (_pendingPeerId != null) return;

            bool sabotage = _kind == GameKind.Sabotage;
            bool sabHost = sabotage && _sab != null && _myPlayer == BoardGame.PlayerHost;
            if (sabotage)
            {
                if (sabHost && !_sab.IsLobby) return;
                if (_sab == null && _sabSnap != null) return; // guest in a lobby or match
                if (sabHost && _sab.Players.Count >= SabotageRules.MaxPlayers)
                {
                    SetNotice(Loc.SabNoticeLobbyFull);
                    return;
                }
            }
            else if (_game != null && !_game.IsOver)
            {
                return;
            }

            var item = _cboOpponent.SelectedItem as PeerItem;
            if (item == null)
            {
                SetNotice(Loc.GameSelectPeer);
                return;
            }
            PeerSession peer = FindPeer(item.PeerId);
            string requiredCap = sabotage ? Protocol.CapSabotage : Protocol.CapGames;
            if (peer == null || !peer.Supports(requiredCap))
            {
                _peerSignature = "?";
                RefreshOpponents();
                SetNotice(sabotage ? Loc.SabPeerUnsupported : Loc.GamePeerUnsupported);
                return;
            }
            if (sabotage && _sab != null && _sab.FindByPeer(peer.PeerId) != null) return;

            // Starting a fresh board-game table replaces any finished game from before.
            if (!sabotage && _game != null)
            {
                _game = null;
                _activePeerId = null;
                _rematchPending = false;
                _premoveText = null;
                _board.SetGame(null, BoardGame.PlayerHost);
            }

            _pendingPeerId = peer.PeerId;
            _pendingName = peer.Nickname;
            _pendingKind = _kind;
            _notice = null;
            _noticeUntil = DateTime.MinValue;

            SendGame(peer.PeerId, new GameMessage
            {
                Action = GameActions.Invite,
                Game = GameKinds.ToWire(_kind),
                From = _server.Nickname
            });
            RefreshStatus();
            UpdateGameUi();
            LayoutControls();
        }

        private void Resign()
        {
            if (_kind == GameKind.Sabotage)
            {
                SabotageLeaveOrEnd();
                return;
            }
            if (_game == null || _game.IsOver || _activePeerId == null) return;
            if (MessageBox.Show(this, Loc.GameResignConfirm, Loc.GameResignConfirmTitle,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            _game.EndEarly(3 - _myPlayer, "resign");
            ClearPreMoveState();
            _board.Invalidate();
            SendGame(_activePeerId, new GameMessage { Action = GameActions.Resign, Game = GameKinds.ToWire(_kind) });
            RefreshStatus();
            UpdateGameUi();
        }

        private void Rematch()
        {
            if (_kind == GameKind.Sabotage)
            {
                SabotageNewRound();
                return;
            }
            if (_game == null || !_game.IsOver || _activePeerId == null) return;
            if (FindPeer(_activePeerId) == null)
            {
                SetNotice(Loc.GameRematchNeedsPeer);
                return;
            }

            if (_myPlayer == BoardGame.PlayerHost)
            {
                ResetGame();
                SendGame(_activePeerId, new GameMessage { Action = GameActions.Rematch, Game = GameKinds.ToWire(_kind) });
            }
            else
            {
                _rematchPending = true;
                SendGame(_activePeerId, new GameMessage { Action = GameActions.RematchRequest, Game = GameKinds.ToWire(_kind) });
                SetNotice(Loc.GameRematchRequested(_opponentName));
            }
            RefreshStatus();
            UpdateGameUi();
        }

        // ---------------------------------------------------------------- sabotage

        private SabotagePlayer AddSabotageGuest(string peerId, string name)
        {
            if (_sab == null || string.IsNullOrWhiteSpace(peerId)) return null;
            if (string.Equals(peerId, ChatServer.DemoPeerId, StringComparison.OrdinalIgnoreCase))
            {
                string nick = string.IsNullOrWhiteSpace(name) ? Loc.DemoPeerName : name.Trim();
                if (_sab.AddDemoPeer(peerId, nick) <= 0) return null;
                return _sab.FindByPeer(peerId);
            }
            return _sab.AddGuest(peerId, string.IsNullOrWhiteSpace(name) ? "Player" : name.Trim());
        }

        /// <summary>Host only: refreshes the local snapshot and sends each guest their own hidden-information view.</summary>
        private void SyncSabotage(bool force = false)
        {
            if (_sab == null || _myPlayer != BoardGame.PlayerHost || IsDisposed) return;
            if (!force && _sabSnap != null && _sab.Version == _sabLastBroadcastVersion) return;
            _sabLastBroadcastVersion = _sab.Version;
            SetSabotageSnapshot(_sab.BuildSnapshot("p1"));

            string hostName = _server.Nickname;
            foreach (SabotagePlayer p in _sab.Players.ToList())
            {
                // Bots live inside the host process and never need a wire snapshot.
                if (p.IsHost || p.IsBot || string.IsNullOrEmpty(p.PeerId)) continue;
                PeerSession peer = FindPeer(p.PeerId);
                if (peer == null || peer.IsClosed || !peer.Supports(Protocol.CapSabotage)) continue;
                SabotageSnapshot snap = _sab.BuildSnapshot(p.Id);
                SendGame(p.PeerId, new GameMessage
                {
                    Action = GameActions.SabState,
                    Game = "sabotage",
                    Data = snap.ToJson(),
                    From = hostName
                }, true);
            }
        }

        private void BroadcastSabEnd(string note)
        {
            if (_sab == null) return;
            foreach (SabotagePlayer p in _sab.Players.ToList())
            {
                if (p.IsHost || p.IsBot || string.IsNullOrEmpty(p.PeerId)) continue;
                SendGame(p.PeerId, new GameMessage
                {
                    Action = GameActions.SabEnd,
                    Game = "sabotage",
                    Note = note,
                    From = _server.Nickname
                }, true);
            }
        }

        private void SendSabAction(string act, string arg = null)
        {
            if (_activePeerId == null) return;
            var payload = new SabotageAction { Do = act, Arg = arg };
            SendGame(_activePeerId, new GameMessage
            {
                Action = GameActions.SabAction,
                Game = "sabotage",
                Data = payload.ToJson(),
                From = _server.Nickname
            });
        }

        /// <summary>Host only: validates an action sent by a seated guest and applies it to the authoritative model.</summary>
        private void HandleSabotageAction(string peerId, GameMessage msg)
        {
            if (_sab == null || _myPlayer != BoardGame.PlayerHost) return;
            SabotagePlayer player = _sab.FindByPeer(peerId);
            if (player == null || player.IsHost) return;
            SabotageAction action = SabotageAction.TryParse(msg.Data);
            if (action == null) return;

            long now = Environment.TickCount64;
            bool changed = false;
            switch (action.Do)
            {
                case "move":
                {
                    int room;
                    if (int.TryParse(action.Arg, out room)) changed = _sab.TryMove(player.Id, room);
                    break;
                }
                case "task":
                {
                    int taskId;
                    if (int.TryParse(action.Arg, out taskId)) changed = _sab.TryDoTask(player.Id, taskId);
                    break;
                }
                case "kill":
                    changed = _sab.TryKill(player.Id, action.Arg);
                    break;
                case "report":
                    changed = _sab.TryReport(player.Id, action.Arg);
                    break;
                case "emergency":
                    changed = _sab.TryEmergency(player.Id);
                    break;
                case "vote":
                    changed = _sab.TryVote(player.Id, action.Arg);
                    break;
                case "leave":
                {
                    string leftName;
                    changed = _sab.PlayerLeft(player.Id, now, out leftName);
                    if (changed) _peerSignature = "?";
                    break;
                }
            }
            if (changed) SyncSabotage(true);
        }

        private void SetSabotageSnapshot(SabotageSnapshot snap)
        {
            SabotageSnapshot prev = _sabSnap;
            _sabSnap = snap;
            _sabSnapTick = Environment.TickCount64;

            if (snap == null)
            {
                _sabSelectedTarget = null;
                _sabLastEventSeq = -1;
            }
            else
            {
                SabPlayerView me = snap.Me;
                if (_sabSelectedTarget != null)
                {
                    SabPlayerView target = snap.FindPlayer(_sabSelectedTarget);
                    bool stillValid = target != null && target.Alive && me != null && me.Alive &&
                                      snap.IsPlay && snap.IsSaboteur &&
                                      !string.Equals(target.Id, me.Id, StringComparison.OrdinalIgnoreCase);
                    if (!stillValid) _sabSelectedTarget = null;
                }
                AnnounceSabotageSnapshot(prev, snap);
            }

            _sabBoard.SelectedTarget = _sabSelectedTarget;
            _sabBoard.SetSnapshot(snap);
            RefreshStatus();
            UpdateGameUi();
        }

        private void AnnounceSabotageSnapshot(SabotageSnapshot prev, SabotageSnapshot snap)
        {
            if (snap.Event != null && snap.Event.Seq > _sabLastEventSeq)
            {
                _sabLastEventSeq = snap.Event.Seq;
                ApplySabotageEventNotice(snap.Event);
                return;
            }
            if (prev != null && prev.IsLobby && snap.IsLobby && prev.Players != null && snap.Players != null)
            {
                string added = null, removed = null;
                foreach (SabPlayerView p in snap.Players)
                    if (!ContainsSabPlayer(prev.Players, p.Id)) { added = p.Name; break; }
                foreach (SabPlayerView p in prev.Players)
                    if (!ContainsSabPlayer(snap.Players, p.Id)) { removed = p.Name; break; }
                if (added != null) SetNotice(Loc.SabNoticeLobbyJoined(added));
                else if (removed != null) SetNotice(Loc.SabNoticeLobbyLeft(removed));
            }
        }

        private static bool ContainsSabPlayer(SabPlayerView[] players, string id)
        {
            if (players == null || string.IsNullOrEmpty(id)) return false;
            foreach (SabPlayerView p in players)
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private void ApplySabotageEventNotice(SabEventView ev)
        {
            if (ev == null) return;
            switch (ev.Kind)
            {
                case "start":
                    SetNotice(Loc.SabNoticeStarted);
                    break;
                case "report":
                    SetNotice(Loc.SabNoticeReported(ev.A, ev.B));
                    break;
                case "emergency":
                    SetNotice(Loc.SabNoticeEmergency(ev.A));
                    break;
                case "eject":
                    SetNotice(Loc.SabNoticeEjected(ev.A, string.Equals(ev.Role, "saboteur", StringComparison.OrdinalIgnoreCase)));
                    break;
                case "tie":
                    SetNotice(Loc.SabNoticeTie);
                    break;
                case "leave":
                    SetNotice(Loc.SabNoticeLeft(ev.A));
                    break;
            }
        }

        private long SabotageElapsedMs()
        {
            return Math.Max(0L, Environment.TickCount64 - _sabSnapTick);
        }

        private long EffectiveSabKillCooldownMs()
        {
            if (_sabSnap == null || !_sabSnap.IsPlay) return 0;
            return Math.Max(0L, _sabSnap.KillLeftMs - SabotageElapsedMs());
        }

        private long EffectiveSabMeetingCooldownMs()
        {
            if (_sabSnap == null || !_sabSnap.IsPlay) return 0;
            return Math.Max(0L, _sabSnap.MeetingCooldownMs - SabotageElapsedMs());
        }

        private long EffectiveSabMeetingLeftMs()
        {
            if (_sabSnap == null || !_sabSnap.IsMeeting) return 0;
            return Math.Max(0L, _sabSnap.MeetingLeftMs - SabotageElapsedMs());
        }

        private static SabBody BodyInRoom(SabotageSnapshot snap, int room)
        {
            if (snap == null || snap.Bodies == null) return null;
            foreach (SabBody b in snap.Bodies)
                if (b.Room == room) return b;
            return null;
        }

        private static int PendingSabotageTaskInRoom(SabotageSnapshot snap, SabPlayerView me, int room)
        {
            if (snap == null || me == null || snap.Tasks == null) return -1;
            foreach (int id in snap.Tasks)
            {
                if (snap.Done != null && snap.Done.Contains(id)) continue;
                SabTaskDef def = SabotageRules.Task(id);
                if (def != null && def.Room == room) return id;
            }
            return -1;
        }

        private static SabTaskDef NextSabotageTask(SabotageSnapshot snap, SabPlayerView me, out int taskId)
        {
            taskId = -1;
            if (snap == null || me == null || snap.Tasks == null) return null;
            SabTaskDef best = null;
            int bestDist = 999;
            foreach (int id in snap.Tasks)
            {
                if (snap.Done != null && snap.Done.Contains(id)) continue;
                SabTaskDef def = SabotageRules.Task(id);
                if (def == null) continue;
                int dist = SabotageRules.PathLength(me.Room, def.Room);
                if (dist < bestDist) { bestDist = dist; best = def; taskId = id; }
            }
            return best;
        }

        private void OnSabRoomClicked(int room)
        {
            if (_sabSnap == null || !_sabSnap.IsPlay || _activePeerId == null) return;
            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                if (_sab.TryMove("p1", room)) SyncSabotage(true);
            }
            else
            {
                SendSabAction("move", room.ToString());
            }
        }

        private void OnSabPlayerClicked(string playerId)
        {
            if (_sabSnap == null || !_sabSnap.IsPlay || string.IsNullOrWhiteSpace(playerId)) return;
            SabPlayerView me = _sabSnap.Me;
            if (me == null || !me.Alive || !_sabSnap.IsSaboteur) return;
            if (string.Equals(me.Id, playerId, StringComparison.OrdinalIgnoreCase)) return;
            SabPlayerView target = _sabSnap.FindPlayer(playerId);
            if (target == null || !target.Alive) return;
            _sabSelectedTarget = string.Equals(_sabSelectedTarget, playerId, StringComparison.OrdinalIgnoreCase)
                ? null : target.Id;
            _sabBoard.SelectedTarget = _sabSelectedTarget;
            RefreshStatus();
            UpdateGameUi();
        }

        private void OnSabVoteClicked(string targetId)
        {
            if (_sabSnap == null || !_sabSnap.IsMeeting || string.IsNullOrWhiteSpace(targetId)) return;
            SabPlayerView me = _sabSnap.Me;
            if (me == null || !me.Alive) return;
            string vote = targetId.Trim().ToLowerInvariant();
            if (vote != "skip")
            {
                SabPlayerView target = _sabSnap.FindPlayer(vote);
                if (target == null || !target.Alive || target.Id == me.Id) return;
                vote = target.Id;
            }
            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                if (_sab.TryVote("p1", vote)) SyncSabotage(true);
            }
            else
            {
                SendSabAction("vote", vote);
            }
        }

        private void OnSabTaskSolved(int taskId)
        {
            if (_sabSnap == null || !_sabSnap.IsPlay) return;
            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                if (_sab.TryDoTask("p1", taskId)) SyncSabotage(true);
            }
            else
            {
                SendSabAction("task", taskId.ToString());
            }
            UpdateGameUi();
        }

        private void StartOwnTask()
        {
            if (_sabSnap == null || !_sabSnap.IsPlay) return;
            SabPlayerView me = _sabSnap.Me;
            if (me == null) return;
            int taskId = PendingSabotageTaskInRoom(_sabSnap, me, me.Room);
            if (taskId < 0) return;
            _sabBoard.BeginTask(taskId);
            UpdateGameUi();
        }

        private void DoStrike()
        {
            if (_sabSnap == null || !_sabSnap.IsPlay || string.IsNullOrEmpty(_sabSelectedTarget)) return;
            SabPlayerView me = _sabSnap.Me;
            SabPlayerView target = _sabSnap.FindPlayer(_sabSelectedTarget);
            if (me == null || target == null || !me.Alive || !_sabSnap.IsSaboteur || !target.Alive) return;
            if (me.Room != target.Room) return;
            if (EffectiveSabKillCooldownMs() > 0) return;

            string targetId = target.Id;
            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                if (_sab.TryKill("p1", targetId))
                {
                    _sabSelectedTarget = null;
                    _sabBoard.SelectedTarget = null;
                    SyncSabotage(true);
                }
            }
            else
            {
                _sabSelectedTarget = null;
                _sabBoard.SelectedTarget = null;
                SendSabAction("kill", targetId);
                UpdateGameUi();
            }
        }

        private void DoReport()
        {
            if (_sabSnap == null || !_sabSnap.IsPlay) return;
            SabPlayerView me = _sabSnap.Me;
            if (me == null || !me.Alive) return;
            SabBody body = BodyInRoom(_sabSnap, me.Room);
            if (body == null) return;
            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                if (_sab.TryReport("p1", body.VictimId)) SyncSabotage(true);
            }
            else
            {
                SendSabAction("report", body.VictimId);
            }
        }

        private void DoEmergency()
        {
            if (_sabSnap == null || !_sabSnap.IsPlay) return;
            SabPlayerView me = _sabSnap.Me;
            if (me == null || !me.Alive || me.Room != SabotageRules.HubRoom) return;
            if (_sabSnap.EmergencyUsed || EffectiveSabMeetingCooldownMs() > 0) return;
            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                if (_sab.TryEmergency("p1")) SyncSabotage(true);
            }
            else
            {
                SendSabAction("emergency");
            }
        }

        private void StartSabotageGame()
        {
            if (_kind != GameKind.Sabotage || _sab == null || _myPlayer != BoardGame.PlayerHost || !_sab.IsLobby) return;
            if (!_sab.CanStart)
            {
                SetNotice(Loc.SabNoticeMorePlayers);
                return;
            }
            if (_sab.Start(Environment.TickCount64))
            {
                _sabSelectedTarget = null;
                SyncSabotage(true);
            }
        }

        private void ResetSabotageToLobby()
        {
            if (_sab == null || _myPlayer != BoardGame.PlayerHost || !_sab.IsEnded) return;
            _sab.ResetToLobby();
            _sabSelectedTarget = null;
            _sabLastEventSeq = _sab.EventSeq;
            _sabBoard.CancelTask();
            SyncSabotage(true);
            RefreshOpponents();
            RefreshStatus();
            UpdateGameUi();
        }

        private void SabotageNewRound()
        {
            if (_kind != GameKind.Sabotage || _sabSnap == null || !_sabSnap.IsEnded) return;
            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                ResetSabotageToLobby();
                return;
            }
            if (_rematchPending || _activePeerId == null) return;
            if (FindPeer(_activePeerId) == null)
            {
                SetNotice(Loc.GameRematchNeedsPeer);
                return;
            }
            _rematchPending = true;
            SendGame(_activePeerId, new GameMessage { Action = GameActions.RematchRequest, Game = "sabotage", From = _server.Nickname });
            SetNotice(Loc.SabRematchRequested);
            RefreshStatus();
            UpdateGameUi();
        }

        private void ClearHostSabotageSession()
        {
            if (_pendingPeerId != null && _pendingKind == GameKind.Sabotage)
            {
                SendGame(_pendingPeerId, new GameMessage { Action = GameActions.Cancel, Game = "sabotage" });
                _pendingPeerId = null;
                _pendingName = string.Empty;
            }
            _sab = null;
            _sabSnap = null;
            _sabSelectedTarget = null;
            _sabLastEventSeq = -1;
            _sabLastBroadcastVersion = -1;
            _sabBoard.SetSnapshot(null);
            _activePeerId = null;
            _rematchPending = false;
            _notice = null;
            _noticeUntil = DateTime.MinValue;
            _peerSignature = "?";
            RefreshOpponents();
            RefreshStatus();
            UpdateGameUi();
        }

        private void SabotageLeaveOrEnd()
        {
            if (_kind != GameKind.Sabotage) return;

            if (_sab != null && _myPlayer == BoardGame.PlayerHost)
            {
                if (_sab.IsLobby || _sab.IsEnded)
                {
                    // Closing the table: tell every seated guest before dropping the session.
                    BroadcastSabEnd("host-closed");
                    ClearHostSabotageSession();
                    return;
                }
                if (MessageBox.Show(this, Loc.SabEndMatchConfirm, Loc.SabLeaveConfirmTitle,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                _sab.ForceEnd("host-left", Environment.TickCount64);
                _sabSelectedTarget = null;
                SyncSabotage(true);
                RefreshStatus();
                UpdateGameUi();
                return;
            }

            if (_sabSnap != null)
            {
                bool live = !_sabSnap.IsLobby && !_sabSnap.IsEnded;
                if (live && MessageBox.Show(this, Loc.SabLeaveConfirm, Loc.SabLeaveConfirmTitle,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                SendSabAction("leave");
                _sabSnap = null;
                _sabSelectedTarget = null;
                _sabLastEventSeq = -1;
                _sabBoard.SetSnapshot(null);
                _activePeerId = null;
                _rematchPending = false;
                _notice = null;
                _noticeUntil = DateTime.MinValue;
                _peerSignature = "?";
                RefreshOpponents();
                RefreshStatus();
                UpdateGameUi();
                return;
            }

            if (SabotageAwaitingHost)
            {
                // Accepted an invite but the host has not seated us yet: tell them to drop the slot.
                SendSabAction("leave");
                _activePeerId = null;
                _rematchPending = false;
                _notice = null;
                _noticeUntil = DateTime.MinValue;
                _peerSignature = "?";
                RefreshOpponents();
                RefreshStatus();
                UpdateGameUi();
                return;
            }

            if (_pendingPeerId != null && _pendingKind == GameKind.Sabotage)
            {
                SendGame(_pendingPeerId, new GameMessage { Action = GameActions.Cancel, Game = "sabotage" });
                _pendingPeerId = null;
                _pendingName = string.Empty;
                _peerSignature = "?";
                RefreshOpponents();
                RefreshStatus();
                UpdateGameUi();
            }
        }

        private void OnBoardCellClicked(int row, int col)
        {
            if (_game == null || _game.IsOver || _activePeerId == null) return;

            if (_game.Kind == GameKind.Chess)
            {
                OnChessCellClicked(row, col);
                return;
            }

            if (_game.CurrentPlayer != _myPlayer) return;

            if (_game.Kind == GameKind.Caro)
            {
                string move = CaroGame.CellText(row, col);
                if (_game.TryApplyMove(move))
                {
                    _board.ClearSelection();
                    _board.Invalidate();
                    SendGame(_activePeerId, new GameMessage { Action = GameActions.Move, Move = move });
                    RefreshStatus();
                    UpdateGameUi();
                }
                return;
            }

            string tagMove = TagGame.CellText(row, col);
            if (_game.TryApplyMove(tagMove))
            {
                _board.ClearSelection();
                _board.Invalidate();
                SendGame(_activePeerId, new GameMessage { Action = GameActions.Move, Move = tagMove });
                RefreshStatus();
                UpdateGameUi();
            }
        }

        private void OnChessCellClicked(int row, int col)
        {
            var chess = (ChessGame)_game;

            if (_game.CurrentPlayer == _myPlayer)
            {
                if (_notice == Loc.GamePreMoveCancelled)
                {
                    _notice = null;
                    _noticeUntil = DateTime.MinValue;
                    RefreshStatus();
                }
                if (_premoveText != null)
                {
                    _premoveText = null;
                    _board.ClearPreMove();
                }

                int selRow = _board.SelectedRow, selCol = _board.SelectedCol;
                if (selRow == row && selCol == col)
                {
                    _board.ClearSelection();
                    _board.Invalidate();
                    return;
                }

                if (selRow >= 0)
                {
                    ChessMove? move = chess.FindLegalMove(selRow, selCol, row, col);
                    if (move != null)
                    {
                        string text = move.Value.Text;
                        if (chess.TryApplyMove(text))
                        {
                            _board.ClearSelection();
                            _board.Invalidate();
                            SendGame(_activePeerId, new GameMessage { Action = GameActions.Move, Move = text });
                            RefreshStatus();
                            UpdateGameUi();
                        }
                        return;
                    }
                }

                int piece = chess.PieceAt(row, col);
                if (piece != 0 && ChessGame.SideOf(piece) == _myPlayer)
                {
                    List<GameCell> targets = chess.LegalTargetsFrom(row, col);
                    if (targets.Count > 0) _board.SetSelection(row, col, targets);
                    else _board.ClearSelection();
                    _board.Invalidate();
                }
                else if (selRow >= 0)
                {
                    _board.ClearSelection();
                    _board.Invalidate();
                }
                return;
            }

            // Opponent's turn: queue, replace or cancel a premove. Any board click while a
            // premove is queued clears it first; clicking one of our pieces then starts a new one.
            bool hadPreMove = _premoveText != null;
            if (hadPreMove)
            {
                _premoveText = null;
                _board.ClearPreMove();
                _board.ClearSelection();
            }

            int preSelRow = _board.SelectedRow, preSelCol = _board.SelectedCol;
            if (preSelRow == row && preSelCol == col)
            {
                _board.ClearSelection();
                _board.Invalidate();
                RefreshStatus();
                return;
            }

            if (preSelRow >= 0)
            {
                ChessMove? move = chess.FindPreMove(preSelRow, preSelCol, row, col, _myPlayer);
                if (move != null)
                {
                    string text = move.Value.Text;
                    _premoveText = text;
                    ChessMove parsed;
                    if (ChessMove.TryParse(text, out parsed))
                        _board.SetPreMove(parsed.FromRow, parsed.FromCol, parsed.ToRow, parsed.ToCol);
                    _board.ClearSelection();
                    _board.Invalidate();
                    RefreshStatus();
                    return;
                }
            }

            int prePiece = chess.PieceAt(row, col);
            if (prePiece != 0 && ChessGame.SideOf(prePiece) == _myPlayer)
            {
                List<GameCell> targets = chess.PreMoveTargetsFrom(row, col, _myPlayer);
                if (targets.Count > 0) _board.SetSelection(row, col, targets);
                else _board.ClearSelection();
                _board.Invalidate();
                RefreshStatus();
            }
            else if (preSelRow >= 0 || hadPreMove)
            {
                _board.ClearSelection();
                _board.Invalidate();
                RefreshStatus();
            }
        }

        private void ClearPreMoveState()
        {
            _premoveText = null;
            _board.ClearPreMove();
            _board.ClearSelection();
        }

        private void CancelChessPreMove()
        {
            if (_game == null || _game.Kind != GameKind.Chess || _game.IsOver) return;
            if (_premoveText == null && _board.SelectedRow < 0) return;
            ClearPreMoveState();
            _board.Invalidate();
            RefreshStatus();
        }

        private void TryExecutePreMove()
        {
            if (string.IsNullOrEmpty(_premoveText)) return;
            string text = _premoveText;
            _premoveText = null;
            _board.ClearPreMove();
            _board.ClearSelection();

            if (_game == null || _game.Kind != GameKind.Chess || _game.IsOver || _game.CurrentPlayer != _myPlayer)
            {
                _board.Invalidate();
                return;
            }

            if (_game.TryApplyMove(text))
            {
                _board.Invalidate();
                SendGame(_activePeerId, new GameMessage { Action = GameActions.Move, Move = text });
                return;
            }

            _board.Invalidate();
            if (!_game.IsOver) SetNotice(Loc.GamePreMoveCancelled, 3);
        }

        private static string FormatChessMove(string text)
        {
            ChessMove move;
            if (!ChessMove.TryParse(text, out move)) return text;
            string formatted = ((char)('a' + move.FromCol)).ToString() + (8 - move.FromRow) +
                               "→" + (char)('a' + move.ToCol) + (8 - move.ToRow);
            if (move.Promotion != '\0') formatted += "=" + char.ToUpperInvariant(move.Promotion);
            return formatted;
        }

        // ---------------------------------------------------------------- state -> UI

        private void UpdateGameUi()
        {
            if (IsDisposed || _btnInvite == null) return;

            bool sabotage = _kind == GameKind.Sabotage;
            _board.Visible = !sabotage;
            _sabBoard.Visible = sabotage;
            bool pending = _pendingPeerId != null;

            if (sabotage)
            {
                bool host = _sab != null && _myPlayer == BoardGame.PlayerHost;
                bool hasSession = host || _sabSnap != null;
                bool lobby = host ? _sab.IsLobby : (_sabSnap != null && _sabSnap.IsLobby);
                bool ended = host ? _sab.IsEnded : (_sabSnap != null && _sabSnap.IsEnded);
                bool playPhase = host ? _sab.Phase == "play" : (_sabSnap != null && _sabSnap.IsPlay);
                bool canAddGuest = host && lobby && _sab.Players.Count < SabotageRules.MaxPlayers;
                bool awaitingHost = SabotageAwaitingHost;

                bool locked = pending || hasSession || awaitingHost;
                _btnChess.Enabled = !locked;
                _btnCaro.Enabled = !locked;
                _btnTag.Enabled = !locked;
                // The active tab keeps its selected look even while the strip is locked.
                _btnSabotage.Enabled = true;

                bool canInvite = !pending && canAddGuest;
                bool canOpenLobby = !pending && !hasSession;
                _inviteRowVisible = pending || canInvite || canOpenLobby;
                _cboOpponent.Enabled = (canInvite || canOpenLobby) && _cboOpponent.Items.Count > 0;
                _btnInvite.Text = pending
                    ? Loc.GameWaitingButton
                    : (canAddGuest ? Loc.SabInvitePlayerButton : Loc.GameInviteButton);
                _btnInvite.Enabled = (canInvite || canOpenLobby) && _cboOpponent.SelectedItem != null;

                bool sabPeerAlive = _activePeerId != null && FindPeer(_activePeerId) != null;
                _btnResign.Enabled = hasSession || awaitingHost || (pending && _pendingKind == GameKind.Sabotage);
                _btnRematch.Enabled = ended && !_rematchPending && !pending && (host || sabPeerAlive);

                SabPlayerView me = _sabSnap != null ? _sabSnap.Me : null;
                bool playVisible = playPhase && _sabSnap != null && me != null;
                bool canPlayAction = playVisible && _activePeerId != null;

                _btnSabStart.Visible = host && lobby;
                _btnSabStart.Text = Loc.SabStartButton;
                _btnSabStart.Enabled = host && lobby && !pending && _sab.CanStart;

                _btnSabTask.Visible = playVisible;
                _btnSabStrike.Visible = playVisible && me != null && _sabSnap.IsSaboteur && me.Alive;
                _btnSabReport.Visible = playVisible && me != null && me.Alive;
                _btnSabEmergency.Visible = playVisible && me != null && me.Alive;

                _btnSabTask.Text = Loc.SabDoTaskButton;
                int pendingHere = me != null ? PendingSabotageTaskInRoom(_sabSnap, me, me.Room) : -1;
                bool ghostSaboteur = me != null && !me.Alive && _sabSnap.IsSaboteur;
                _btnSabTask.Enabled = canPlayAction && !ghostSaboteur && pendingHere >= 0 && !_sabBoard.TaskActive;

                SabPlayerView selected = me != null && playVisible && _sabSnap.IsSaboteur && me.Alive && _sabSelectedTarget != null
                    ? _sabSnap.FindPlayer(_sabSelectedTarget) : null;
                _btnSabStrike.Text = selected != null ? Loc.SabStrikeTargetButton(selected.Name) : Loc.SabStrikeButton;
                bool targetHere = selected != null && selected.Alive && me != null && selected.Room == me.Room;
                _btnSabStrike.Enabled = canPlayAction && me != null && me.Alive && _sabSnap.IsSaboteur &&
                                        targetHere && EffectiveSabKillCooldownMs() <= 0;

                _btnSabReport.Text = Loc.SabReportButton;
                _btnSabReport.Enabled = canPlayAction && me != null && me.Alive && BodyInRoom(_sabSnap, me.Room) != null;

                _btnSabEmergency.Text = Loc.SabEmergencyButton;
                _btnSabEmergency.Enabled = canPlayAction && me != null && me.Alive &&
                                           me.Room == SabotageRules.HubRoom &&
                                           !_sabSnap.EmergencyUsed && EffectiveSabMeetingCooldownMs() <= 0;

                if (_layoutReady) LayoutControls();
                return;
            }

            // Board games (Chess, Caro, Tag).
            _btnSabStart.Visible = false;
            _btnSabTask.Visible = false;
            _btnSabStrike.Visible = false;
            _btnSabReport.Visible = false;
            _btnSabEmergency.Visible = false;

            bool live = _game != null && !_game.IsOver && _activePeerId != null;
            bool lockedBoard = live || pending;
            _inviteRowVisible = true;
            _btnChess.Enabled = !lockedBoard || _kind == GameKind.Chess;
            _btnCaro.Enabled = !lockedBoard || _kind == GameKind.Caro;
            _btnTag.Enabled = !lockedBoard || _kind == GameKind.Tag;
            _btnSabotage.Enabled = !lockedBoard;
            _cboOpponent.Enabled = !lockedBoard && _cboOpponent.Items.Count > 0;
            _btnInvite.Text = pending ? Loc.GameWaitingButton : Loc.GameInviteButton;
            _btnInvite.Enabled = !lockedBoard && _cboOpponent.SelectedItem != null;
            _btnResign.Enabled = live;
            bool peerAlive = _activePeerId != null && FindPeer(_activePeerId) != null;
            _btnRematch.Enabled = _game != null && _game.IsOver && !_rematchPending && peerAlive && !pending;

            bool waitingLayout = _btnInvite.Width != Math.Max(S(124), Measure(_btnInvite, _btnInvite.Text) + S(30));
            if (waitingLayout && _layoutReady) LayoutControls();
        }

        private void RefreshStatus()
        {
            if (IsDisposed || _lblStatus == null) return;

            string text;
            Color color = Theme.TextMuted;

            if (!string.IsNullOrEmpty(_notice) && DateTime.UtcNow < _noticeUntil)
            {
                text = _notice;
                color = Theme.Amber;
            }
            else if (_pendingPeerId != null)
            {
                text = Loc.GameInvitedStatus(_pendingName);
            }
            else if (_kind == GameKind.Sabotage)
            {
                bool host = _sab != null && _myPlayer == BoardGame.PlayerHost;
                if (host)
                {
                    text = _sab.IsLobby ? Loc.SabStatusLobbyHost(_sab.Players.Count) : DescribeSabotageStatus(out color);
                }
                else if (_sabSnap != null)
                {
                    text = _sabSnap.IsLobby ? Loc.SabStatusLobbyGuest : DescribeSabotageStatus(out color);
                }
                else if (_activePeerId != null && _myPlayer == BoardGame.PlayerGuest)
                {
                    text = Loc.SabStatusJoining;
                }
                else if (_cboOpponent.Items.Count == 0)
                {
                    text = Loc.SabNoCompatiblePeers;
                }
                else
                {
                    text = Loc.GameLobbyHint(GameKind.Sabotage);
                }
            }
            else if (_game != null && _activePeerId != null)
            {
                if (_game.IsOver)
                {
                    text = DescribeResult();
                    color = Theme.Text;
                }
                else
                {
                    text = DescribeTurn();
                    if (_game.Kind == GameKind.Chess && _game.CurrentPlayer != _myPlayer)
                    {
                        if (_premoveText != null)
                        {
                            text = Loc.GamePreMoveQueued(FormatChessMove(_premoveText), OpponentDisplayName());
                            color = Theme.Text;
                        }
                        else if (_board.SelectedRow >= 0)
                        {
                            text = Loc.GamePreMovePicking;
                            color = Theme.Text;
                        }
                        else
                        {
                            text += Loc.GamePreMoveHint;
                        }
                    }
                }
            }
            else if (_cboOpponent.Items.Count == 0)
            {
                text = Loc.GameNoCompatiblePeers;
            }
            else
            {
                text = Loc.GameLobbyHint(_kind);
            }

            if (!string.Equals(_lblStatus.Text, text, StringComparison.Ordinal)) _lblStatus.Text = text;
            _lblStatus.ForeColor = color;
        }

        private string DescribeSabotageStatus(out Color color)
        {
            color = Theme.TextMuted;
            SabotageSnapshot snap = _sabSnap;
            if (snap == null) return string.Empty;

            if (snap.IsEnded)
            {
                color = Theme.Text;
                return Loc.SabEndReason(snap.Reason);
            }

            if (snap.IsMeeting)
            {
                int seconds = Math.Max(0, (int)Math.Ceiling(EffectiveSabMeetingLeftMs() / 1000.0));
                SabPlayerView voter = snap.Me;
                if (voter == null || !voter.Alive) return Loc.SabStatusMeetingGhost(seconds);
                return Loc.SabStatusMeeting(seconds);
            }

            if (!snap.IsPlay) return string.Empty;
            SabPlayerView player = snap.Me;
            if (player == null) return string.Empty;

            if (!player.Alive)
                return snap.IsSaboteur ? Loc.SabStatusSaboteurGhost : Loc.SabStatusGhost;

            if (BodyInRoom(snap, player.Room) != null)
            {
                color = Theme.Amber;
                return Loc.SabStatusBody;
            }

            if (snap.IsSaboteur)
            {
                long cooldown = EffectiveSabKillCooldownMs();
                color = Theme.Red;
                if (cooldown > 0)
                {
                    int seconds = Math.Max(0, (int)Math.Ceiling(cooldown / 1000.0));
                    return Loc.SabStatusSaboteurWait(seconds);
                }
                SabPlayerView target = _sabSelectedTarget != null ? snap.FindPlayer(_sabSelectedTarget) : null;
                if (target != null && target.Alive && target.Room == player.Room)
                    return Loc.SabStatusSaboteurTarget(target.Name);
                return Loc.SabStatusSaboteurReady;
            }

            int hereTask = PendingSabotageTaskInRoom(snap, player, player.Room);
            if (hereTask >= 0)
            {
                color = Theme.Green;
                return Loc.SabStatusCrewHere(Loc.SabTaskName(hereTask));
            }
            int nextId;
            SabTaskDef next = NextSabotageTask(snap, player, out nextId);
            if (next != null)
                return Loc.SabStatusCrew(Loc.SabTaskName(next.Id), Loc.SabRoomName(next.Room));
            return Loc.SabStatusCrewDone;
        }

        private string OpponentDisplayName()
        {
            return string.IsNullOrWhiteSpace(_opponentName) ? "?" : _opponentName;
        }

        private string DescribeTurn()
        {
            string opp = OpponentDisplayName();
            bool mine = _game.CurrentPlayer == _myPlayer;

            if (_game.Kind == GameKind.Chess)
            {
                var chess = (ChessGame)_game;
                string text = mine ? Loc.GameYourTurnChess : Loc.GameOtherTurnChess(opp);
                if (chess.InCheck(chess.CurrentPlayer)) text += Loc.GameCheckSuffix;
                return text;
            }
            if (_game.Kind == GameKind.Caro)
                return mine ? Loc.GameYourTurnCaro : Loc.GameOtherTurnCaro(opp);

            var tag = (TagGame)_game;
            if (mine)
                return tag.CurrentPlayer == BoardGame.PlayerHost
                    ? Loc.GameYourTurnTagIt
                    : Loc.GameYourTurnTagRunner(tag.RunnerMovesLeft);
            return Loc.GameOtherTurnTag(opp, tag.CurrentPlayer == BoardGame.PlayerHost ? Loc.GameRoleIt : Loc.GameRoleRunner);
        }

        private string DescribeResult()
        {
            string opp = OpponentDisplayName();
            bool won = _game.Winner == _myPlayer;

            if (_game.EndReason == "resign")
                return won ? Loc.GameResultOpponentResigned(opp) : Loc.GameResultYouResigned;
            if (_game.EndReason == "disconnect")
                return Loc.GameResultOpponentLeft(opp);

            switch (_game.Kind)
            {
                case GameKind.Chess:
                    if (_game.EndReason == "checkmate") return Loc.GameResultCheckmate(won, opp);
                    if (_game.EndReason == "stalemate") return Loc.GameResultStalemate;
                    return Loc.GameResultInsufficient;

                case GameKind.Caro:
                    if (_game.EndReason == "full") return Loc.GameResultCaroDraw;
                    return Loc.GameResultCaro(won, opp);

                default:
                    if (_game.EndReason == "escaped") return Loc.GameResultTagEscaped(won, opp);
                    return Loc.GameResultTagCaught(won, opp);
            }
        }

        // ---------------------------------------------------------------- closing

        private void GamesForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_closingHandled) return;
            _closingHandled = true;

            if (_kind == GameKind.Sabotage)
            {
                if (_sab != null && _myPlayer == BoardGame.PlayerHost)
                {
                    try { BroadcastSabEnd("host-closed"); } catch { }
                }
                else if ((_sabSnap != null || SabotageAwaitingHost) && _activePeerId != null)
                {
                    try
                    {
                        SendGame(_activePeerId, new GameMessage
                        {
                            Action = GameActions.SabAction,
                            Game = "sabotage",
                            Data = new SabotageAction { Do = "leave" }.ToJson()
                        });
                    }
                    catch { }
                }
            }
            else if (_game != null && !_game.IsOver && _activePeerId != null)
            {
                try { SendGame(_activePeerId, new GameMessage { Action = GameActions.Resign, Game = GameKinds.ToWire(_kind) }); } catch { }
            }
            if (_pendingPeerId != null)
            {
                try { SendGame(_pendingPeerId, new GameMessage { Action = GameActions.Cancel, Game = GameKinds.ToWire(_pendingKind) }); } catch { }
            }

            try { _server.GameDataReceived -= Server_GameDataReceived; } catch { }
            try { _server.PeerConnected -= Server_PeerUpdated; } catch { }
            try { _server.PeerUpdated -= Server_PeerUpdated; } catch { }
            try { _server.PeerDisconnected -= Server_PeerDisconnected; } catch { }
            try { _server.PeerDropped -= Server_PeerDropped; } catch { }
            try { _timer.Stop(); _timer.Dispose(); } catch { }
        }
    }
}
