using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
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
        private readonly Label _lblTitle = new Label();
        private readonly Label _lblSubtitle = new Label();
        private readonly Label _lblOpponent = new Label();
        private readonly Label _lblStatus = new Label();
        private readonly ModernButton _btnChess;
        private readonly ModernButton _btnCaro;
        private readonly ModernButton _btnTag;
        private readonly ModernButton _btnInvite;
        private readonly ModernButton _btnResign;
        private readonly ModernButton _btnRematch;
        private readonly ComboBox _cboOpponent = new ComboBox();
        private readonly GameBoard _board = new GameBoard();
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 700 };

        private GameKind _kind = GameKind.Chess;
        private BoardGame _game;
        private int _myPlayer = BoardGame.PlayerHost;
        private string _activePeerId;
        private string _opponentName = string.Empty;
        private bool _rematchPending;

        private string _pendingPeerId;
        private string _pendingName = string.Empty;
        private GameKind _pendingKind;

        private string _notice;
        private DateTime _noticeUntil = DateTime.MinValue;
        private string _peerSignature = "?";
        private bool _layoutReady;
        private bool _closingHandled;

        public GamesForm(ChatServer server)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));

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
            _lblTitle.Font = Theme.Ui(14f, FontStyle.Bold);
            _lblTitle.ForeColor = Theme.Text;
            _lblTitle.BackColor = Color.Transparent;
            _lblTitle.TextAlign = ContentAlignment.MiddleLeft;

            _lblSubtitle.AutoSize = false;
            _lblSubtitle.Font = Theme.Ui(9.25f);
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

            _btnChess = MakeButton(ModernButtonStyle.Secondary);
            _btnCaro = MakeButton(ModernButtonStyle.Secondary);
            _btnTag = MakeButton(ModernButtonStyle.Secondary);
            _btnInvite = MakeButton(ModernButtonStyle.Primary);
            _btnResign = MakeButton(ModernButtonStyle.Danger);
            _btnRematch = MakeButton(ModernButtonStyle.Primary);

            _cboOpponent.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboOpponent.FlatStyle = FlatStyle.Flat;
            _cboOpponent.DrawMode = DrawMode.OwnerDrawFixed;
            _cboOpponent.BackColor = Theme.InputBg;
            _cboOpponent.ForeColor = Theme.Text;
            _cboOpponent.Font = Theme.Ui(9.5f);
            _cboOpponent.IntegralHeight = false;
            _cboOpponent.DrawItem += CboOpponent_DrawItem;

            _board.BackColor = Theme.Bg;
            _board.Placeholder = Loc.GameBoardPlaceholder;

            Controls.AddRange(new Control[]
            {
                _lblTitle, _lblSubtitle, _lblOpponent, _lblStatus, _cboOpponent,
                _btnChess, _btnCaro, _btnTag, _btnInvite, _btnResign, _btnRematch, _board
            });

            _btnChess.Click += (s, e) => SelectGame(GameKind.Chess);
            _btnCaro.Click += (s, e) => SelectGame(GameKind.Caro);
            _btnTag.Click += (s, e) => SelectGame(GameKind.Tag);
            _btnInvite.Click += (s, e) => Invite();
            _btnResign.Click += (s, e) => Resign();
            _btnRematch.Click += (s, e) => Rematch();
            _cboOpponent.SelectedIndexChanged += (s, e) => { RefreshStatus(); UpdateGameUi(); };
            _board.CellClicked += OnBoardCellClicked;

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
                CornerRadius = 9,
                Font = Theme.Ui(9.5f, FontStyle.Bold),
                TabStop = true
            };
        }

        private void CboOpponent_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _cboOpponent.Items.Count) return;
            bool enabled = _cboOpponent.Enabled;
            bool highlight = enabled && (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color back = highlight ? Theme.Selection : (enabled ? Theme.InputBg : Theme.Surface);
            using (var brush = new SolidBrush(back))
                e.Graphics.FillRectangle(brush, e.Bounds);

            string text = _cboOpponent.Items[e.Index].ToString();
            Color fore = enabled ? Theme.Text : Theme.TextFaint;
            var rect = new Rectangle(e.Bounds.X + S(8), e.Bounds.Y,
                Math.Max(0, e.Bounds.Width - S(10)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, _cboOpponent.Font, rect, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
            try
            {
                int enabled = 1;
                if (DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int)) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref enabled, sizeof(int));
            }
            catch
            {
                // Cosmetic only.
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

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
            foreach (ModernButton b in new[] { _btnChess, _btnCaro, _btnTag })
            {
                b.Location = new Point(x, rowY);
                b.Height = rowH;
                x += b.Width + S(8);
            }

            _btnInvite.Text = _pendingPeerId != null ? Loc.GameWaitingButton : Loc.GameInviteButton;
            int inviteW = Math.Max(S(124), Measure(_btnInvite, _btnInvite.Text) + S(30));
            int inviteX = w - pad - inviteW;
            _btnInvite.Location = new Point(inviteX, rowY);
            _btnInvite.Size = new Size(inviteW, rowH);

            _lblOpponent.Text = Loc.GameOpponentLabel;
            int oppLabelW = Math.Max(S(64), Measure(_lblOpponent, _lblOpponent.Text) + S(16));
            int comboRight = inviteX - S(10);
            _cboOpponent.ItemHeight = S(24);
            int comboW = Math.Min(S(280), Math.Max(S(120), comboRight - x - S(12) - S(8) - oppLabelW));
            int comboX = comboRight - comboW;
            int oppLabelX = comboX - S(8) - oppLabelW;
            if (oppLabelX < x) oppLabelX = x;
            _lblOpponent.Location = new Point(oppLabelX, rowY);
            _lblOpponent.Size = new Size(oppLabelW, rowH);
            _cboOpponent.Location = new Point(comboX, rowY + (rowH - _cboOpponent.Height) / 2);
            _cboOpponent.Size = new Size(comboW, _cboOpponent.Height);
            _cboOpponent.DropDownHeight = S(240);

            int statusY = rowY + rowH + S(10);
            _lblStatus.Location = new Point(pad, statusY);
            _lblStatus.Size = new Size(Math.Max(0, w - pad * 2), S(26));

            int bottomH = S(36);
            int bottomY = h - pad - bottomH;
            _btnRematch.Text = Loc.GameRematchButton;
            _btnResign.Text = Loc.GameResignButton;
            int rematchW = Math.Max(S(112), Measure(_btnRematch, _btnRematch.Text) + S(30));
            int resignW = Math.Max(S(104), Measure(_btnResign, _btnResign.Text) + S(30));
            _btnRematch.Location = new Point(w - pad - rematchW, bottomY);
            _btnRematch.Size = new Size(rematchW, bottomH);
            _btnResign.Location = new Point(_btnRematch.Left - S(8) - resignW, bottomY);
            _btnResign.Size = new Size(resignW, bottomH);

            int boardTop = statusY + S(26) + S(8);
            int boardBottom = bottomY - S(10);
            int availH = Math.Max(S(260), boardBottom - boardTop);
            int availW = Math.Max(S(260), w - pad * 2 - S(16));
            int side = Math.Max(S(260), Math.Min(availW, availH));
            int bx = (w - side) / 2;
            int by = boardTop + Math.Max(0, (availH - side) / 2);
            _board.Location = new Point(bx, by);
            _board.Size = new Size(side, side);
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
            _btnChess.Text = Loc.GameName(GameKind.Chess);
            _btnCaro.Text = Loc.GameName(GameKind.Caro);
            _btnTag.Text = Loc.GameName(GameKind.Tag);
            _btnResign.Text = Loc.GameResignButton;
            _btnRematch.Text = Loc.GameRematchButton;
            _board.Placeholder = Loc.GameBoardPlaceholder;
            UpdateGameButtons();
            _board.Invalidate();
            RefreshStatus();
            UpdateGameUi();
            LayoutControls();
        }

        private void UpdateGameButtons()
        {
            SetTabStyle(_btnChess, _kind == GameKind.Chess);
            SetTabStyle(_btnCaro, _kind == GameKind.Caro);
            SetTabStyle(_btnTag, _kind == GameKind.Tag);
        }

        private static void SetTabStyle(ModernButton button, bool selected)
        {
            ModernButtonStyle style = selected ? ModernButtonStyle.Primary : ModernButtonStyle.Secondary;
            if (button.ButtonStyle != style) button.ButtonStyle = style;
            button.Invalidate();
        }

        private void SelectGame(GameKind kind)
        {
            if (_kind == kind) return;
            _kind = kind;
            // Switching tabs after a finished match returns to the lobby for the new game.
            if (_game != null && _game.IsOver)
            {
                _game = null;
                _activePeerId = null;
                _rematchPending = false;
                _board.SetGame(null, BoardGame.PlayerHost);
            }
            UpdateGameButtons();
            RefreshStatus();
            UpdateGameUi();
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

        private void RefreshOpponents()
        {
            if (IsDisposed || _cboOpponent == null) return;

            var peers = new List<PeerSession>();
            foreach (PeerSession peer in _server.Peers)
            {
                if (peer.IsClosed) continue;
                if (!peer.Supports(Protocol.CapGames)) continue;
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
        }

        private void SetNotice(string text)
        {
            _notice = text;
            _noticeUntil = string.IsNullOrEmpty(text) ? DateTime.MinValue : DateTime.UtcNow.AddSeconds(6);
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
                    _board.Invalidate();
                    RefreshStatus();
                    UpdateGameUi();
                }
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

            if (_activePeerId != null && string.Equals(_activePeerId, peerId, StringComparison.OrdinalIgnoreCase))
            {
                if (_game != null && !_game.IsOver)
                {
                    _game.EndEarly(_myPlayer, "disconnect");
                    _board.ClearSelection();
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

                if ((_game != null && !_game.IsOver) || _pendingPeerId != null)
                {
                    SendGame(peerId, new GameMessage { Action = GameActions.Decline, Game = GameKinds.ToWire(kind), Note = "busy" });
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

            // Everything below must come from the opponent in the active match.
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
                    RefreshStatus();
                    UpdateGameUi();
                }
                return;
            }

            if (action == GameActions.Resign)
            {
                if (_game == null || _game.IsOver) return;
                _game.EndEarly(_myPlayer, "resign");
                _board.ClearSelection();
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

        private async void SendGame(string peerId, GameMessage message)
        {
            if (string.IsNullOrWhiteSpace(peerId) || message == null) return;
            try
            {
                await _server.SendGameAsync(peerId, message.ToJson());
            }
            catch (Exception ex)
            {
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
            _game = GameKinds.Create(kind);
            _rematchPending = false;
            _notice = null;
            _noticeUntil = DateTime.MinValue;
            UpdateGameButtons();
            _board.SetGame(_game, _myPlayer);
            RefreshStatus();
            UpdateGameUi();
        }

        private void ResetGame()
        {
            if (_game == null) return;
            _game = GameKinds.Create(_kind);
            _rematchPending = false;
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
            if (_game != null && !_game.IsOver) return;

            var item = _cboOpponent.SelectedItem as PeerItem;
            if (item == null)
            {
                SetNotice(Loc.GameSelectPeer);
                return;
            }
            PeerSession peer = FindPeer(item.PeerId);
            if (peer == null || !peer.Supports(Protocol.CapGames))
            {
                _peerSignature = "?";
                RefreshOpponents();
                SetNotice(Loc.GamePeerUnsupported);
                return;
            }

            // Starting a fresh table replaces any finished game from before.
            if (_game != null)
            {
                _game = null;
                _activePeerId = null;
                _rematchPending = false;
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
            if (_game == null || _game.IsOver || _activePeerId == null) return;
            if (MessageBox.Show(this, Loc.GameResignConfirm, Loc.GameResignConfirmTitle,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            _game.EndEarly(3 - _myPlayer, "resign");
            _board.ClearSelection();
            _board.Invalidate();
            SendGame(_activePeerId, new GameMessage { Action = GameActions.Resign, Game = GameKinds.ToWire(_kind) });
            RefreshStatus();
            UpdateGameUi();
        }

        private void Rematch()
        {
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

        private void OnBoardCellClicked(int row, int col)
        {
            if (_game == null || _game.IsOver || _activePeerId == null) return;
            if (_game.CurrentPlayer != _myPlayer) return;

            if (_game.Kind == GameKind.Chess)
            {
                var chess = (ChessGame)_game;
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

        // ---------------------------------------------------------------- state -> UI

        private void UpdateGameUi()
        {
            if (IsDisposed || _btnInvite == null) return;

            bool live = _game != null && !_game.IsOver && _activePeerId != null;
            bool pending = _pendingPeerId != null;
            bool locked = live || pending;

            _btnChess.Enabled = !locked;
            _btnCaro.Enabled = !locked;
            _btnTag.Enabled = !locked;
            _cboOpponent.Enabled = !locked && _cboOpponent.Items.Count > 0;
            _btnInvite.Text = pending ? Loc.GameWaitingButton : Loc.GameInviteButton;
            _btnInvite.Enabled = !locked && _cboOpponent.SelectedItem != null;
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

            if (_game != null && !_game.IsOver && _activePeerId != null)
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
