using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BluetoothChat.Controls;
using InTheHand.Net;
using InTheHand.Net.Bluetooth;

namespace BluetoothChat.Forms
{
    public partial class MainForm : Form
    {
        private sealed class Channel
        {
            public string Key;
            public string Title;
            public string Address;
            public bool IsPublic;
            public bool IsOnline;
            public int Unread;
            public ChatView View;
        }

        private const string PublicKey = "PUBLIC";

        private readonly ChatServer _server;
        private readonly BluetoothDiscovery _discovery = new BluetoothDiscovery();
        private readonly UserPreferences _prefs;
        private readonly Font _listBoldFont;
        private readonly System.Windows.Forms.Timer _uiTimer;
        private readonly Dictionary<string, Channel> _channels =
            new Dictionary<string, Channel>(StringComparer.OrdinalIgnoreCase);

        // channelKey -> (sender nickname -> expiry UTC)
        private readonly Dictionary<string, Dictionary<string, DateTime>> _typing =
            new Dictionary<string, Dictionary<string, DateTime>>(StringComparer.OrdinalIgnoreCase);

        // peerId -> pending automatic reconnect
        private readonly Dictionary<string, CancellationTokenSource> _reconnectCts =
            new Dictionary<string, CancellationTokenSource>(StringComparer.OrdinalIgnoreCase);

        private readonly HashSet<string> _manualDisconnects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private GamesForm _gamesForm;
        private string _activeKey = PublicKey;
        private string _selectedFilePath;
        private bool _scanning;
        private bool _transferring;
        private bool _autoJoining;
        private bool _pairing;
        private bool _listenStoppedByUser;
        private bool _suppressSelection;
        private bool _shuttingDown;
        private bool _firstShownHandled;
        private bool _adapterAvailable;
        private string _adapterDetail;
        private DateTime _lastHealthProbeUtc = DateTime.MinValue;

        // local typing state
        private bool _localTyping;
        private DateTime _localTypingLastSentUtc;
        private DateTime _localTypingLastActivityUtc;

        // auto-update state
        private readonly CancellationTokenSource _updateCts = new CancellationTokenSource();
        private UpdateInfo _updateInfo;
        private string _updateReadyPath;
        private bool _updatesAllowed = true;
        private bool _updateChecking;
        private bool _showChecking;
        private bool _updateDownloading;
        private bool _updateUpToDate;
        private bool _updatePromptOpen;
        private int _updatePercent;
        private DateTime _lastUpdateCheckUtc = DateTime.MinValue;

        public MainForm()
        {
            InitializeComponent();

            _prefs = UserPreferences.Load();
            GameBot.ChessDifficulty = _prefs.ChessDifficulty;
            Loc.SetLanguage(Loc.ResolveLanguage(_prefs.Language));
            _updatesAllowed = !UpdateDisabledByArgs();
            _listBoldFont = new Font(lvChannels.Font, FontStyle.Bold);
            _server = new ChatServer();

            if (!string.IsNullOrWhiteSpace(_prefs.Nickname))
                _server.Nickname = MessageRouter.SanitizeNickname(_prefs.Nickname);

            txtNickname.Text = _server.Nickname;

            _server.PeerConnected += peer => Post(() => HandlePeerConnected(peer));
            _server.PeerUpdated += peer => Post(() => HandlePeerUpdated(peer));
            _server.PeerDisconnected += (peerId, reason) => Post(() => HandlePeerDisconnected(peerId, reason));
            _server.PeerDropped += (peer, reason) => Post(() => HandlePeerDropped(peer, reason));
            _server.MessageReceived += message => Post(() => HandleMessage(message));
            _server.TransferProgressReceived += progress => Post(() => HandleTransferProgress(progress));
            _server.TypingReceived += (channelKey, peer, isTyping) =>
                Post(() => HandleTyping(channelKey, peer, isTyping));
            _server.GameDataReceived += (peer, data) => Post(() => HandleGameData(peer, data));
            _server.Status += text => Post(() => SetStatus(text));

            Channel publicRoom = GetOrCreateChannel(PublicKey, Loc.PublicRoomName, string.Empty, true);
            EnsureChannelItem(publicRoom);
            ActivateChannel(publicRoom.Key);

            // Extra wiring that is not in the designer.
            btnSound.Click += (s, e) => ToggleSound();
            btnLanguage.Click += (s, e) => ToggleLanguage();
            btnHelp.Click += (s, e) => ShowHelp();
            lblVersion.Cursor = Cursors.Hand;
            lblVersion.Click += (s, e) => OnVersionLabelClick();
            btnEmoji.Click += (s, e) => EmojiPicker.Show(btnEmoji, InsertEmoji);
            btnJumpLatest.Click += (s, e) => JumpToLatest();
            txtInput.TextChanged += (s, e) => OnComposerTextChanged();
            transcriptPanel.Controls.Add(btnJumpLatest);
            btnJumpLatest.BringToFront();

            // Sidebar buttons are laid out explicitly so they fit at every DPI and font.
            btnConnect.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            btnPair.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            btnDisconnect.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            devButtonsPanel.Resize += (s, e) => LayoutSidebarButtons();
            chButtonsPanel.Resize += (s, e) => LayoutSidebarButtons();
            lvDevices.ClientSizeChanged += (s, e) => LayoutSidebarColumns();
            lvChannels.ClientSizeChanged += (s, e) => LayoutSidebarColumns();

            this.Shown += (s, e) => OnFirstShown();
            this.Resize += (s, e) => LayoutChrome();
            topPanel.Resize += (s, e) => LayoutTopBar();
            macBar.Resize += (s, e) => LayoutMacBar();
            chatHeaderPanel.Resize += (s, e) => LayoutChatHeader();
            transcriptPanel.Resize += (s, e) => PositionJumpButton();
            inputShell.Resize += (s, e) => LayoutComposer();
            filePanel.Resize += (s, e) => LayoutFileRow();

            EnableFileDrop(this);
            SetupTooltips();
            ApplyLanguage();
            UpdateSoundButton();
            UpdateDemoButton();
            UpdateAdapterState();
            UpdateChatHeader();
            UpdateComposerState();

            _uiTimer = new System.Windows.Forms.Timer { Interval = 400 };
            _uiTimer.Tick += (s, e) => OnUiTick();
            _uiTimer.Start();
        }

        // ------------------------------------------------------------- lifecycle

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }

        private void ApplySavedWindowSize()
        {
            if (_prefs.WindowWidth <= 0 || _prefs.WindowHeight <= 0) return;
            Rectangle area = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, 1280, 800);

            int maxW = Math.Max(MinimumSize.Width, area.Width);
            int maxH = Math.Max(MinimumSize.Height, area.Height);
            int w = Math.Max(MinimumSize.Width, Math.Min(_prefs.WindowWidth, maxW));
            int h = Math.Max(MinimumSize.Height, Math.Min(_prefs.WindowHeight, maxH));
            Size = new Size(w, h);
        }

        private void OnFirstShown()
        {
            if (_firstShownHandled) return;
            _firstShownHandled = true;

            // Keep the 1040x680 design minimum in physical pixels at the current DPI.
            Size floor = new Size(Px(1040), Px(680));
            if (MinimumSize != floor) MinimumSize = floor;
            if (Width < floor.Width || Height < floor.Height)
                Size = new Size(Math.Max(Width, floor.Width), Math.Max(Height, floor.Height));

            // High-DPI auto-scaling has finished by now, so restore the saved pixel size once.
            ApplySavedWindowSize();
            LayoutChrome();
            UpdateAdapterState();

            if (_prefs.AutoListen && !_server.IsListening)
            {
                TryStartAutoListen();
                UpdateAdapterState();
                UpdateChatHeader();
                UpdateComposerState();
                LayoutChrome();
            }

            bool justUpdated = false;
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, "--updated", StringComparison.OrdinalIgnoreCase)) justUpdated = true;
            }
            if (justUpdated) SetStatus(Loc.UpdatedStatus(UpdateService.CurrentVersionText));

            // Silent background update check shortly after startup; failures are never announced.
            if (_updatesAllowed)
            {
                _lastUpdateCheckUtc = DateTime.UtcNow;
                ScheduleUpdateCheck(2000);
            }
        }

        private void OnUiTick()
        {
            if (_shuttingDown || IsDisposed) return;

            DateTime now = DateTime.UtcNow;

            UpdateTypingLabel();

            if (_localTyping && (now - _localTypingLastActivityUtc).TotalMilliseconds >= AppSettings.TypingIdleMs)
                StopLocalTyping();

            // Re-check for a newer release every 6 hours while the app stays open.
            if (_updatesAllowed && !_updateChecking && !_updateDownloading && _updateInfo == null &&
                _lastUpdateCheckUtc != DateTime.MinValue && (now - _lastUpdateCheckUtc).TotalHours >= 6)
            {
                StartUpdateCheck(false);
            }

            // Watch the radio roughly every 3 seconds and refresh the health pill.
            if ((now - _lastHealthProbeUtc).TotalSeconds >= 3)
            {
                bool nowAvailable;
                try { nowAvailable = ChatServer.IsAdapterAvailable(); }
                catch { nowAvailable = false; }

                if (nowAvailable != _adapterAvailable)
                {
                    UpdateAdapterState();
                    // If the app started before the Bluetooth radio was ready, open the
                    // auto-listen socket now instead of waiting for a manual Listen click.
                    if (nowAvailable && _prefs.AutoListen && !_server.IsListening && !_listenStoppedByUser)
                    {
                        TryStartAutoListen();
                    }
                    UpdateChatHeader();
                    UpdateComposerState();
                }
                else
                {
                    _lastHealthProbeUtc = now;
                    UpdateHealthPill();
                }
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _shuttingDown = true;

            try { _updateCts.Cancel(); } catch { }

            // Close the game room first so resign / cancel messages can still go out over live sockets.
            try { if (_gamesForm != null && !_gamesForm.IsDisposed) _gamesForm.Close(); } catch { }
            _gamesForm = null;

            try { _uiTimer.Stop(); _uiTimer.Dispose(); } catch { }

            foreach (CancellationTokenSource cts in _reconnectCts.Values)
            {
                try { cts.Cancel(); } catch { }
            }
            _reconnectCts.Clear();

            try
            {
                string pendingNick = MessageRouter.SanitizeNickname(txtNickname.Text);
                if (!string.IsNullOrWhiteSpace(pendingNick)) _prefs.Nickname = pendingNick;

                Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                if (bounds.Width >= MinimumSize.Width && bounds.Height >= MinimumSize.Height)
                {
                    _prefs.WindowWidth = bounds.Width;
                    _prefs.WindowHeight = bounds.Height;
                }
                _prefs.Save();
            }
            catch
            {
                // Closing must never fail because of preferences.
            }

            try { _server.Shutdown(); } catch { }
            try { _server.Dispose(); } catch { }
            try { _listBoldFont.Dispose(); } catch { }
            try { _updateCts.Dispose(); } catch { }
        }

        // ------------------------------------------------------------- layout

        private void LayoutChrome()
        {
            LayoutTopBar();
            LayoutMacBar();
            LayoutChatHeader();
            LayoutComposer();
            LayoutFileRow();
            LayoutSidebarButtons();
            LayoutSidebarColumns();
            PositionJumpButton();
        }

        private static int MeasureTextWidth(Control control, string text)
        {
            if (control == null || string.IsNullOrEmpty(text)) return 0;
            Size size = TextRenderer.MeasureText(text, control.Font, new Size(4000, 400),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            return size.Width;
        }

        private void ApplyButtonText(ModernButton button, string text, int minDesignWidth)
        {
            if (button == null) return;
            if (!string.Equals(button.Text, text, StringComparison.Ordinal)) button.Text = text;
            int width = Math.Max(Px(minDesignWidth), MeasureTextWidth(button, text) + Px(24));
            if (button.Width != width)
            {
                button.Width = width;
                button.Invalidate();
            }
        }

        /// <summary>Re-applies every localized string and re-measures the layout.</summary>
        public void ApplyLanguage()
        {
            if (IsDisposed) return;

            brandPanel.Invalidate();

            lblNickname.Text = Loc.NicknameLabel;
            btnSound.AccessibleName = Loc.ToggleSoundsAccessible;
            btnLanguage.Text = Loc.LanguageButton;
            btnLanguage.AccessibleName = Loc.LanguageButtonAccessible;
            btnHelp.Text = Loc.HelpButton;
            btnHelp.AccessibleName = Loc.HelpButton;
            UpdateUpdateLabel();

            btnScan.Text = Loc.ScanDevices;
            btnListen.Text = _server != null && _server.IsListening ? Loc.StopListening : Loc.Listen;
            btnAutoJoin.Text = _autoJoining ? Loc.StopAutoJoin : Loc.AutoJoin;
            btnJoinMac.Text = Loc.JoinByMac;
            btnDemo.Text = _server != null && _server.HasDemoPeer ? Loc.RemoveDemoPeer : Loc.AddDemoPeer;
            btnGames.Text = Loc.GamesButton;
            btnGames.AccessibleName = Loc.GamesButton;

            grpDevices.Title = Loc.DevicesTitle;
            grpDevices.Subtitle = Loc.DevicesSubtitle;
            colDevName.Text = Loc.ColDevice;
            colDevAddress.Text = Loc.ColAddress;
            btnConnect.Text = Loc.ConnectButton;
            btnPair.Text = Loc.PairButton;

            grpChannels.Title = Loc.RoomsTitle;
            grpChannels.Subtitle = Loc.OnlineCount(_server != null ? _server.Peers.Count : 0);
            colChName.Text = Loc.ColChannel;
            colChAddress.Text = Loc.ColAddress;
            colChStatus.Text = Loc.ColStatus;
            btnDisconnect.Text = Loc.DisconnectButton;

            btnSelectFile.Text = Loc.AttachFileButton;
            btnSendFile.Text = Loc.SendFileButton;
            btnSend.Text = Loc.SendButton;
            btnJumpLatest.Text = Loc.JumpLatest;
            btnEmoji.AccessibleName = Loc.InsertEmojiAccessible;
            txtInput.PlaceholderText = Loc.InputPlaceholder;
            btnCopyMac.Text = Loc.CopyButton;
            lblMacHint.Text = Loc.MacHint;

            if (_selectedFilePath != null && File.Exists(_selectedFilePath))
            {
                try
                {
                    var info = new FileInfo(_selectedFilePath);
                    lblFile.Text = info.Name + " (" + FileNames.FormatSize(info.Length) + ")";
                }
                catch
                {
                    lblFile.Text = Loc.NoFileHint;
                }
            }
            else
            {
                lblFile.Text = Loc.NoFileHint;
            }

            foreach (ListViewItem item in lvDevices.Items)
            {
                var device = item.Tag as DiscoveredDevice;
                if (device != null)
                    item.Text = device.Name + (device.Remembered ? Loc.PairedTag : string.Empty);
            }

            foreach (Channel channel in _channels.Values)
            {
                if (channel.IsPublic)
                {
                    channel.Title = Loc.PublicRoomName;
                    channel.View.SetEmptyState(Loc.EmptyPublicTitle, Loc.EmptyPublicSubtitle);
                }
                else
                {
                    if (string.Equals(channel.Key, ChatServer.DemoPeerId, StringComparison.OrdinalIgnoreCase))
                        channel.Address = Loc.LocalDemoAddress;
                    channel.View.SetEmptyState(Loc.EmptyPrivateTitle(channel.Title), Loc.EmptyPrivateSubtitle);
                }
                channel.View.RefreshLanguage();
                UpdateChannelItem(channel);
            }

            UpdateSoundButton();
            UpdateMacBar();
            UpdateHealthPill();
            UpdateTypingLabel();
            UpdateChatHeader();
            UpdateComposerState();

            if (_adapterAvailable)
                SetStatus(Loc.ReadyStatus(LocalAddressText(), string.Join("/", BtTransport.ChannelCandidates)), idle: true);
            else
                SetStatus(Loc.AdapterOffStatus(_adapterDetail), idle: true);

            SetupTooltips();
            LayoutChrome();
            if (_gamesForm != null && !_gamesForm.IsDisposed) _gamesForm.ApplyLanguage();
        }

        private void ToggleLanguage()
        {
            string next = Loc.IsVietnamese ? "en" : "vi";
            Loc.SetLanguage(next);
            _prefs.Language = next;
            _prefs.Save();
            ApplyLanguage();
            SetStatus(Loc.LanguageSwitched);
        }

        private void ShowHelp()
        {
            using (var form = new HelpForm())
            {
                form.ShowDialog(this);
            }
        }

        // ------------------------------------------------------------- auto-update

        private static bool UpdateDisabledByArgs()
        {
            if (string.Equals(Environment.GetEnvironmentVariable("BLUETOOTHCHAT_NO_UPDATE"), "1", StringComparison.Ordinal))
                return true;
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, "--no-update", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private void ScheduleUpdateCheck(int delayMs)
        {
            if (!_updatesAllowed || _shuttingDown) return;
            CancellationToken token = _updateCts.Token;
            Task.Run(async () =>
            {
                try { await Task.Delay(delayMs, token).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
                Post(() => { if (!_shuttingDown) StartUpdateCheck(false); });
            });
        }

        private void StartUpdateCheck(bool manual)
        {
            if (_shuttingDown || IsDisposed) return;
            if (!manual && !_updatesAllowed) return;
            if (_updateChecking || _updateDownloading) return;
            if (!manual && _updateInfo != null) return;

            _updateChecking = true;
            _showChecking = manual;
            _updateUpToDate = false;
            _lastUpdateCheckUtc = DateTime.UtcNow;
            if (manual)
            {
                UpdateUpdateLabel();
                SetStatus(Loc.CheckingUpdatesStatus);
            }

            CancellationToken token = _updateCts.Token;
            Version current = UpdateService.CurrentVersion;
            Task.Run(async () =>
            {
                UpdateInfo found = null;
                string error = null;
                try { found = await UpdateService.CheckAsync(token, current).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
                catch (Exception ex) { error = ex.Message; }
                Post(() => OnUpdateCheckCompleted(found, error, manual));
            });
        }

        private void OnUpdateCheckCompleted(UpdateInfo found, string error, bool manual)
        {
            _updateChecking = false;
            _showChecking = false;
            if (_shuttingDown || IsDisposed) return;

            if (error != null || found == null)
            {
                if (!manual) return; // background checks stay silent
                if (error != null)
                {
                    UpdateUpdateLabel();
                    SetStatus(Loc.UpdateCheckFailed(error));
                }
                else
                {
                    _updateUpToDate = true;
                    UpdateUpdateLabel();
                    SetStatus(Loc.UpToDateStatus(UpdateService.CurrentVersionText));
                }
                return;
            }

            if (_updateInfo != null &&
                string.Equals(_updateInfo.VersionText, found.VersionText, StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(_updateReadyPath) && File.Exists(_updateReadyPath))
            {
                UpdateUpdateLabel();
                if (manual) SetStatus(Loc.UpdateReadyStatus(_updateInfo.VersionText));
                return;
            }

            _updateInfo = found;
            _updateReadyPath = null;
            _updateUpToDate = false;
            SetStatus(Loc.UpdateAvailableStatus(found.VersionText));
            StartUpdateDownload(found);
        }

        private void StartUpdateDownload(UpdateInfo info)
        {
            if (_shuttingDown || info == null || _updateDownloading) return;

            _updateDownloading = true;
            _updateReadyPath = null;
            _updatePercent = 0;
            _updateUpToDate = false;
            UpdateUpdateLabel();

            CancellationToken token = _updateCts.Token;
            int lastPercent = -1;
            var progress = new Progress<int>(percent =>
            {
                if (_shuttingDown || !_updateDownloading) return;
                int clamped = Math.Max(0, Math.Min(100, percent));
                if (clamped == lastPercent) return;
                lastPercent = clamped;
                _updatePercent = clamped;
                UpdateUpdateLabel();
            });

            Task.Run(async () =>
            {
                string path = null;
                string error = null;
                try { path = await UpdateService.DownloadAsync(info, progress, token).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
                catch (Exception ex) { error = ex.Message; }
                Post(() => OnUpdateDownloadCompleted(info, path, error));
            });
        }

        private void OnUpdateDownloadCompleted(UpdateInfo info, string path, string error)
        {
            _updateDownloading = false;
            _updatePercent = 0;
            if (_shuttingDown || IsDisposed) return;

            if (error != null || string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                _updateReadyPath = null;
                UpdateUpdateLabel();
                SetStatus(Loc.UpdateDownloadFailed(error ?? "the downloaded file is missing"));
                return;
            }

            _updateReadyPath = path;
            _updateInfo = info;
            UpdateUpdateLabel();
            SetStatus(Loc.UpdateReadyStatus(info.VersionText));
        }

        private void OnVersionLabelClick()
        {
            if (_shuttingDown || IsDisposed) return;
            if (_updateDownloading || _updatePromptOpen) return;

            if (_updateInfo != null && !string.IsNullOrEmpty(_updateReadyPath) && File.Exists(_updateReadyPath))
            {
                PromptInstallUpdate();
                return;
            }
            if (_updateChecking) return;
            if (_updateInfo != null)
            {
                StartUpdateDownload(_updateInfo);
                return;
            }
            StartUpdateCheck(true);
        }

        private void PromptInstallUpdate()
        {
            if (_updatePromptOpen || _updateInfo == null || string.IsNullOrEmpty(_updateReadyPath)) return;
            _updatePromptOpen = true;
            try
            {
                DialogResult answer = MessageBox.Show(this,
                    Loc.UpdateConfirmBody(_updateInfo.VersionText), Loc.UpdateConfirmTitle,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
                if (answer != DialogResult.Yes) return;

                string error;
                string target = UpdateService.ResolveInstallTarget(out error);
                if (target == null)
                {
                    SetStatus(Loc.UpdateInstallFailed(error ?? "unknown error"));
                    return;
                }
                if (!UpdateService.StartInstaller(_updateReadyPath, target, _updateInfo, out error))
                {
                    SetStatus(Loc.UpdateInstallFailed(error ?? "unknown error"));
                    return;
                }
                SetStatus(Loc.UpdateInstallStarted);
                BeginInvoke(new Action(() => { if (!IsDisposed) Close(); }));
            }
            finally
            {
                _updatePromptOpen = false;
            }
        }

        private void UpdateUpdateLabel()
        {
            if (lblVersion == null) return;

            string text = Loc.VersionText;
            Color color = Theme.TextFaint;
            string tip = Loc.TtCheckUpdates;

            if (_updateDownloading)
            {
                text = Loc.UpdateDownloadingLabel(_updatePercent);
                color = Theme.AccentLight;
                tip = Loc.TtUpdateDownloading(_updateInfo != null ? _updateInfo.VersionText : string.Empty);
            }
            else if (_updateInfo != null)
            {
                text = Loc.UpdateReadyLabel(_updateInfo.VersionText);
                color = Theme.AccentLight;
                tip = string.IsNullOrEmpty(_updateReadyPath)
                    ? Loc.TtUpdateRetry(_updateInfo.VersionText)
                    : Loc.TtUpdateReady(_updateInfo.VersionText);
            }
            else if (_updateChecking && _showChecking)
            {
                text = Loc.UpdateCheckingLabel;
                tip = Loc.TtCheckingUpdates;
            }
            else if (_updateUpToDate && !_updateChecking)
            {
                text = Loc.UpdateUpToDateLabel(UpdateService.CurrentVersionText);
                color = Theme.Green;
            }

            if (!string.Equals(lblVersion.Text, text, StringComparison.Ordinal)) lblVersion.Text = text;
            if (lblVersion.ForeColor != color) lblVersion.ForeColor = color;
            lblVersion.AccessibleName = tip;
            if (toolTip != null) toolTip.SetToolTip(lblVersion, tip);
            LayoutTopBar();
        }

        private void OpenGames()
        {
            if (_gamesForm == null || _gamesForm.IsDisposed)
            {
                _gamesForm = new GamesForm(_server, _prefs);
                GamesForm form = _gamesForm;
                _gamesForm.FormClosed += (s, e) =>
                {
                    if (ReferenceEquals(_gamesForm, form)) _gamesForm = null;
                };
                if (WindowState == FormWindowState.Minimized)
                    _gamesForm.Show();
                else
                    _gamesForm.Show(this);
            }
            else
            {
                if (_gamesForm.WindowState == FormWindowState.Minimized)
                    _gamesForm.WindowState = FormWindowState.Normal;
                _gamesForm.Activate();
            }
        }

        private void btnGames_Click(object sender, EventArgs e)
        {
            OpenGames();
        }

        /// <summary>
        /// Every incoming GAME frame lands here on the UI thread. If the game room is not open yet
        /// the first invite opens it, and the frame is forwarded explicitly because the new form's
        /// own GameDataReceived subscription misses the event that is currently being dispatched.
        /// </summary>
        private void HandleGameData(PeerSession peer, string data)
        {
            if (_shuttingDown || peer == null || string.IsNullOrWhiteSpace(data)) return;

            bool alreadyOpen = _gamesForm != null && !_gamesForm.IsDisposed;
            if (!alreadyOpen) OpenGames();
            if (!alreadyOpen && _gamesForm != null && !_gamesForm.IsDisposed)
                _gamesForm.HandleIncomingGame(peer, data);
            else if (_gamesForm != null && !_gamesForm.IsDisposed && _gamesForm.WindowState == FormWindowState.Minimized)
                _gamesForm.WindowState = FormWindowState.Normal;
        }

        private void LayoutSidebarButtons()
        {
            int devW = devButtonsPanel.ClientSize.Width;
            int devH = devButtonsPanel.ClientSize.Height;
            if (devW > 0 && devH > 0)
            {
                int y = Px(8);
                int height = Math.Max(Px(22), devH - y - Px(2));
                int pairW = Math.Max(Px(96), MeasureTextWidth(btnPair, btnPair.Text) + Px(22));
                pairW = Math.Min(pairW, Math.Max(Px(72), devW - Px(60) - Px(8)));
                btnPair.Size = new Size(pairW, height);
                btnPair.Location = new Point(Math.Max(0, devW - pairW), y);

                int gap = Px(8);
                int connectW = Math.Max(Px(60), btnPair.Left - gap);
                btnConnect.Location = new Point(0, y);
                btnConnect.Size = new Size(connectW, height);
            }

            int chW = chButtonsPanel.ClientSize.Width;
            int chH = chButtonsPanel.ClientSize.Height;
            if (chW > 0 && chH > 0)
            {
                int y = Px(8);
                int height = Math.Max(Px(22), chH - y - Px(2));
                btnDisconnect.Location = new Point(0, y);
                btnDisconnect.Size = new Size(chW, height);
            }
        }

        private bool _layingOutSidebarColumns;

        private void LayoutSidebarColumns()
        {
            if (!IsHandleCreated || lvChannels == null || lvDevices == null) return;
            if (_layingOutSidebarColumns) return;
            _layingOutSidebarColumns = true;
            try { LayoutSidebarColumnsCore(); }
            finally { _layingOutSidebarColumns = false; }
        }

        private void LayoutSidebarColumnsCore()
        {
            int chTotal = lvChannels.ClientSize.Width;
            if (chTotal > Px(160))
            {
                // Room names and status are read at a glance, so they get their full width first;
                // the address column absorbs any squeeze (long MACs simply ellipsize there).
                int statusW = Math.Max(
                    MeasureTextWidth(lvChannels, Loc.StatusOffline),
                    MeasureTextWidth(lvChannels, Loc.StatusOnline)) + Px(22);
                int nameNeed = Math.Max(
                    Math.Max(MeasureTextWidth(lvChannels, Loc.PublicRoomName + " (9)"), MeasureTextWidth(lvChannels, Loc.DemoPeerName + " (9)")),
                    Math.Max(MeasureTextWidth(lvChannels, Loc.PublicRoomName + " (99)"), MeasureTextWidth(lvChannels, Loc.DemoPeerName + " (99)"))) + Px(22);
                int addrNeed = Math.Max(
                    MeasureTextWidth(lvChannels, "88:88:88:88:88:88"),
                    MeasureTextWidth(lvChannels, Loc.LocalDemoAddress)) + Px(20);

                int remaining = Math.Max(Px(100), chTotal - statusW);
                int nameW, addrW;
                if (remaining - addrNeed >= nameNeed)
                {
                    nameW = remaining - addrNeed;
                    addrW = addrNeed;
                }
                else
                {
                    int addrMin = Math.Min(addrNeed, Px(64));
                    nameW = Math.Min(nameNeed, Math.Max(Px(84), remaining - addrMin));
                    addrW = Math.Max(0, remaining - nameW);
                }

                colChName.Width = nameW;
                colChAddress.Width = addrW;
                colChStatus.Width = Math.Max(Px(44), chTotal - nameW - addrW);
                lvChannels.RefreshColumns();
            }

            int devTotal = lvDevices.ClientSize.Width;
            if (devTotal > Px(160))
            {
                int addrW = Math.Max(Px(96), MeasureTextWidth(lvDevices, "88:88:88:88:88:88") + Px(12));
                addrW = Math.Min(addrW, Math.Max(Px(80), devTotal - Px(110)));
                colDevAddress.Width = addrW;
                colDevName.Width = Math.Max(Px(90), devTotal - addrW);
                lvDevices.RefreshColumns();
            }
        }

        private float UiScale
        {
            get { return DeviceDpi > 0 ? DeviceDpi / 96f : 1f; }
        }

        private int Px(float designPixels)
        {
            return (int)Math.Round(designPixels * UiScale);
        }

        private int PlaceTopAction(ModernButton button, string text, int minDesignWidth, int x, int y)
        {
            ApplyButtonText(button, text, minDesignWidth);
            button.Location = new Point(x, y);
            return x + button.Width + Px(6);
        }

        private void LayoutTopBar()
        {
            int w = topPanel.ClientSize.Width;
            if (w <= 0) return;

            // Right-hand cluster of row 1: sound -> language -> help -> health pill -> nickname.
            int right = Px(16);
            int soundX = w - right - btnSound.Width;
            btnSound.Location = new Point(soundX, Px(15));

            ApplyButtonText(btnLanguage, Loc.LanguageButton, 44);
            ApplyButtonText(btnHelp, Loc.HelpButton, 58);

            int langX = soundX - Px(4) - btnLanguage.Width;
            btnLanguage.Location = new Point(langX, Px(15));

            int helpX = langX - Px(2) - btnHelp.Width;
            btnHelp.Location = new Point(helpX, Px(15));

            int pillX = helpX - Px(10) - healthPill.Width;
            healthPill.Location = new Point(pillX, Px(18));

            int nickX = pillX - Px(8) - nickShell.Width;
            nickShell.Location = new Point(nickX, Px(14));

            int labelW = Math.Max(Px(64), MeasureTextWidth(lblNickname, Loc.NicknameLabel) + Px(6));
            lblNickname.Location = new Point(nickX - Px(8) - labelW, Px(15));
            lblNickname.Size = new Size(labelW, Px(36));

            // Row 2: version right aligned, action buttons sized to their text and left aligned.
            int x = Px(16);
            int y = Px(66);
            x = PlaceTopAction(btnScan, Loc.ScanDevices, 122, x, y);
            x = PlaceTopAction(btnListen, _server != null && _server.IsListening ? Loc.StopListening : Loc.Listen, 116, x, y);
            x = PlaceTopAction(btnAutoJoin, _autoJoining ? Loc.StopAutoJoin : Loc.AutoJoin, 106, x, y);
            x = PlaceTopAction(btnJoinMac, Loc.JoinByMac, 130, x, y);
            x = PlaceTopAction(btnDemo, _server != null && _server.HasDemoPeer ? Loc.RemoveDemoPeer : Loc.AddDemoPeer, 136, x, y);
            x = PlaceTopAction(btnGames, Loc.GamesButton, 92, x, y);

            int versionW = Math.Max(Px(142), MeasureTextWidth(lblVersion, lblVersion.Text) + Px(8));
            if (lblVersion.Width != versionW) lblVersion.Width = versionW;
            lblVersion.Location = new Point(Math.Max(x + Px(8), w - right - versionW), y);
        }

        private void LayoutMacBar()
        {
            // The MAC bar spans the header with equal side margins at every DPI and window size.
            int barW = Math.Max(0, topPanel.ClientSize.Width - Px(32));
            Point barLoc = new Point(Px(16), Px(108));
            if (macBar.Width != barW) macBar.Width = barW;
            if (macBar.Location != barLoc) macBar.Location = barLoc;

            int w = macBar.ClientSize.Width;
            if (w <= 0) return;

            int padLeft = Px(12);
            int labelW = Math.Max(Px(96), MeasureTextWidth(lblMac, lblMac.Text) + Px(4));
            lblMac.Location = new Point(padLeft, Px(3));
            lblMac.Size = new Size(labelW, Px(22));

            int macW = Math.Max(Px(146), Math.Max(
                MeasureTextWidth(txtMac, "88:88:88:88:88:88"),
                Math.Max(
                    MeasureTextWidth(txtMac, "(Bluetooth off)"),
                    MeasureTextWidth(txtMac, Loc.BluetoothOffMac))) + Px(8));
            txtMac.Location = new Point(lblMac.Right + Px(4), Px(3));
            txtMac.Size = new Size(macW, Px(22));

            int copyW = Math.Max(Px(58), MeasureTextWidth(btnCopyMac, Loc.CopyButton) + Px(20));
            btnCopyMac.Location = new Point(txtMac.Right + Px(8), Px(2));
            btnCopyMac.Size = new Size(copyW, Px(24));

            int hintX = btnCopyMac.Right + Px(14);
            lblMacHint.Location = new Point(hintX, Px(3));
            lblMacHint.Size = new Size(Math.Max(0, w - hintX - Px(12)), Px(22));
        }

        private void LayoutChatHeader()
        {
            int w = chatHeaderPanel.ClientSize.Width;
            if (w <= 0) return;

            int x = Px(20);
            int typingW = Math.Min(Px(300), Math.Max(Px(130), w / 3));
            lblTyping.Location = new Point(Math.Max(0, w - x - typingW), Px(21));
            lblTyping.Size = new Size(typingW, Px(26));

            int titleW = Math.Max(Px(120), lblTyping.Left - x - Px(12));
            lblChatTitle.Location = new Point(x, Px(10));
            lblChatTitle.Size = new Size(titleW, Px(28));

            lblChatSubtitle.Location = new Point(x, Px(39));
            lblChatSubtitle.Size = new Size(Math.Max(Px(120), w - x * 2), Px(18));
            lblChatSubtitle.AutoEllipsis = true;
        }

        private void LayoutComposer()
        {
            int w = inputShell.ClientSize.Width;
            int h = inputShell.ClientSize.Height;
            if (w <= 0 || h <= 0) return;

            int pad = Px(12);
            int gap = Px(6);
            ApplyButtonText(btnSend, Loc.SendButton, 88);
            int sendW = btnSend.Width, sendH = btnSend.Height;
            int emojiW = btnEmoji.Width, emojiH = btnEmoji.Height;

            btnSend.Location = new Point(w - pad - sendW, Math.Max(0, (h - sendH) / 2));
            btnEmoji.Location = new Point(btnSend.Left - gap - emojiW, Math.Max(0, (h - emojiH) / 2));

            int inputLeft = pad;
            int inputRight = btnEmoji.Left - gap;
            int inputH = txtInput.Height;
            if (inputH > h - Px(10)) inputH = Math.Max(Px(20), h - Px(10));
            txtInput.Location = new Point(inputLeft, Math.Max(0, (h - inputH) / 2));
            txtInput.Size = new Size(Math.Max(Px(80), inputRight - inputLeft), inputH);
        }

        private void LayoutFileRow()
        {
            int w = filePanel.ClientSize.Width;
            int h = filePanel.ClientSize.Height;
            if (w <= 0 || h <= 0) return;

            int y = Px(7);
            ApplyButtonText(btnSelectFile, Loc.AttachFileButton, 112);
            ApplyButtonText(btnSendFile, Loc.SendFileButton, 94);
            btnSelectFile.Location = new Point(Px(7), y);
            btnSendFile.Location = new Point(btnSelectFile.Right + Px(6), y);

            int fileLeft = btnSendFile.Right + Px(12);
            int right = Px(16);
            int gap = Px(12);
            int minLabel = Px(80);
            int barMax = Px(110);
            int barMin = Px(44);

            // Always keep enough room for the (longest) localized hint; the progress bar yields space first.
            int hintNeed = Math.Max(
                MeasureTextWidth(lblFile, Loc.NoFileHint),
                MeasureTextWidth(lblFile, lblFile.Text)) + Px(4);
            int barW = barMax;
            int roomForBar = w - right - gap - fileLeft - Math.Max(minLabel, hintNeed);
            if (roomForBar < barW) barW = Math.Max(barMin, roomForBar);
            int barX = Math.Max(0, w - right - barW);
            int labelW = Math.Max(0, barX - gap - fileLeft);

            lblFile.Location = new Point(fileLeft, y);
            lblFile.Height = btnSelectFile.Height;
            lblFile.Size = new Size(labelW, lblFile.Height);
            progressBar.Location = new Point(barX, Math.Max(0, (h - progressBar.Height) / 2));
            if (progressBar.Width != barW) progressBar.Width = barW;
        }

        private void PositionJumpButton()
        {
            int jumpW = Math.Max(Px(140), MeasureTextWidth(btnJumpLatest, btnJumpLatest.Text) + Px(28));
            if (btnJumpLatest.Width != jumpW) btnJumpLatest.Width = jumpW;
            int x = Math.Max(Px(12), transcriptPanel.ClientSize.Width - btnJumpLatest.Width - Px(18));
            int y = Math.Max(Px(12), transcriptPanel.ClientSize.Height - btnJumpLatest.Height - Px(16));
            btnJumpLatest.Location = new Point(x, y);
        }

        private void SetupTooltips()
        {
            toolTip.SetToolTip(btnScan, Loc.TtScan);
            toolTip.SetToolTip(btnListen, Loc.TtListen);
            toolTip.SetToolTip(btnAutoJoin, Loc.TtAutoJoin);
            toolTip.SetToolTip(btnJoinMac, Loc.TtJoinMac);
            toolTip.SetToolTip(btnDemo, Loc.TtDemo);
            toolTip.SetToolTip(btnGames, Loc.TtGames);
            toolTip.SetToolTip(btnCopyMac, Loc.TtCopyMac);
            toolTip.SetToolTip(btnEmoji, Loc.TtEmoji);
            toolTip.SetToolTip(btnSend, Loc.TtSend);
            toolTip.SetToolTip(btnSendFile, Loc.TtSendFile);
            toolTip.SetToolTip(btnSelectFile, Loc.TtSelectFile);
            toolTip.SetToolTip(lblTyping, Loc.TtTyping);
            toolTip.SetToolTip(btnConnect, Loc.TtConnect);
            toolTip.SetToolTip(btnPair, Loc.TtPair);
            toolTip.SetToolTip(btnDisconnect, Loc.TtDisconnect);
            toolTip.SetToolTip(btnLanguage, Loc.TtLanguage);
            toolTip.SetToolTip(btnHelp, Loc.TtHelp);
            toolTip.SetToolTip(btnSound, _prefs != null && _prefs.SoundEnabled ? Loc.TtSoundOn : Loc.TtSoundOff);
        }

        // ------------------------------------------------------------- channels

        private Channel PublicChannel
        {
            get { return GetOrCreateChannel(PublicKey, Loc.PublicRoomName, string.Empty, true); }
        }

        private void UpdateRoomsSubtitle()
        {
            if (grpChannels == null || _server == null) return;
            grpChannels.Subtitle = Loc.OnlineCount(_server.Peers.Count);
        }

        private static bool IsPublicKey(string key)
        {
            return string.Equals(key, PublicKey, StringComparison.OrdinalIgnoreCase);
        }

        private Channel GetChannel(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            Channel channel;
            return _channels.TryGetValue(key, out channel) ? channel : null;
        }

        private Channel GetOrCreateChannel(string key, string title, string address, bool isPublic)
        {
            if (string.IsNullOrEmpty(key)) key = PublicKey;

            Channel existing;
            if (_channels.TryGetValue(key, out existing))
            {
                if (!string.IsNullOrEmpty(title)) existing.Title = title;
                if (!string.IsNullOrEmpty(address)) existing.Address = address;
                return existing;
            }

            string displayTitle = string.IsNullOrEmpty(title) ? key : title;
            var view = new ChatView
            {
                Dock = DockStyle.Fill,
                Visible = false
            };

            if (isPublic)
                view.SetEmptyState(Loc.EmptyPublicTitle, Loc.EmptyPublicSubtitle);
            else
                view.SetEmptyState(Loc.EmptyPrivateTitle(displayTitle), Loc.EmptyPrivateSubtitle);

            string channelKey = key;
            view.UnseenChanged += hasUnseen =>
            {
                if (string.Equals(_activeKey, channelKey, StringComparison.OrdinalIgnoreCase))
                    btnJumpLatest.Visible = hasUnseen;
            };
            view.Notice += text => SetStatus(text);
            view.RetryRequested += message => RetryFileFromCard(message);

            transcriptPanel.Controls.Add(view);
            EnableFileDrop(view);
            if (btnJumpLatest.Parent != null) btnJumpLatest.BringToFront();

            var channel = new Channel
            {
                Key = key,
                Title = displayTitle,
                Address = address ?? string.Empty,
                IsPublic = isPublic,
                IsOnline = true,
                View = view
            };

            _channels[key] = channel;
            EnsureChannelItem(channel);
            return channel;
        }

        private ListViewItem FindItem(string key)
        {
            foreach (ListViewItem item in lvChannels.Items)
            {
                string tag = item.Tag as string;
                if (string.Equals(tag, key, StringComparison.OrdinalIgnoreCase)) return item;
            }
            return null;
        }

        private void EnsureChannelItem(Channel channel)
        {
            if (channel == null || FindItem(channel.Key) != null) return;

            var item = new ListViewItem(new[]
            {
                channel.Title,
                channel.Address ?? string.Empty,
                (channel.IsPublic || channel.IsOnline) ? Loc.StatusOnline : Loc.StatusOffline
            });
            item.Tag = channel.Key;
            _suppressSelection = true;
            lvChannels.Items.Add(item);
            _suppressSelection = false;
            UpdateChannelItem(channel);
        }

        private void UpdateChannelItem(Channel channel)
        {
            ListViewItem item = FindItem(channel.Key);
            if (item == null) return;

            item.Text = channel.Unread > 0 ? channel.Title + " (" + channel.Unread + ")" : channel.Title;
            item.SubItems[1].Text = channel.Address ?? string.Empty;
            item.SubItems[2].Text = (channel.IsPublic || channel.IsOnline) ? Loc.StatusOnline : Loc.StatusOffline;
            item.Font = channel.Unread > 0 ? _listBoldFont : lvChannels.Font;
            item.ForeColor = channel.Unread > 0
                ? Theme.AccentLight
                : (channel.IsPublic || channel.IsOnline ? Theme.Text : Theme.TextMuted);
            lvChannels.Invalidate();
        }

        private void ActivateChannel(string key)
        {
            Channel channel = GetChannel(key);
            if (channel == null) return;

            if (!string.Equals(_activeKey, channel.Key, StringComparison.OrdinalIgnoreCase))
                StopLocalTyping();

            _activeKey = channel.Key;

            foreach (Channel other in _channels.Values)
                other.View.Visible = ReferenceEquals(other, channel);

            channel.View.BringToFront();
            btnJumpLatest.BringToFront();
            channel.View.ClearUnseen();
            btnJumpLatest.Visible = channel.View.HasUnseen;

            channel.Unread = 0;
            UpdateChannelItem(channel);

            ListViewItem item = FindItem(channel.Key);
            if (item != null)
            {
                _suppressSelection = true;
                item.Selected = true;
                item.Focused = true;
                _suppressSelection = false;
            }

            UpdateChatHeader();
            UpdateComposerState();
            UpdateTypingLabel();
        }

        private void UpdateChatHeader()
        {
            Channel channel = GetChannel(_activeKey);
            if (channel == null) return;

            if (channel.IsPublic)
            {
                lblChatTitle.Text = Loc.PublicRoomTitle;
                int peers = _server.Peers.Count;
                lblChatSubtitle.Text = peers == 0
                    ? Loc.PublicSubtitleNoPeers
                    : Loc.PublicSubtitlePeers(peers);
                Text = Loc.WindowTitlePublic;
            }
            else
            {
                bool online = FindPeer(channel.Key) != null;
                lblChatTitle.Text = channel.Title;
                lblChatSubtitle.Text = (string.IsNullOrEmpty(channel.Address) ? channel.Key : channel.Address) +
                                       (online ? Loc.OnlineSuffix : Loc.OfflineSuffix);
                Text = Loc.WindowTitlePrivate(channel.Title);
            }

            UpdateRoomsSubtitle();
        }

        private void JumpToLatest()
        {
            Channel channel = GetChannel(_activeKey);
            if (channel == null) return;
            channel.View.ScrollToLatest();
            btnJumpLatest.Visible = false;
        }

        private void UpdateComposerState()
        {
            bool isPublic = IsPublicKey(_activeKey);
            bool online = isPublic || FindPeer(_activeKey) != null;

            txtInput.Enabled = online;
            btnSend.Enabled = online;
            btnEmoji.Enabled = online;
            btnSelectFile.Enabled = !_transferring;
            btnSendFile.Enabled = online && _selectedFilePath != null && !_transferring;
            btnDisconnect.Enabled = !isPublic && FindPeer(_activeKey) != null;

            if (!online && _localTyping) StopLocalTyping();
        }

        private PeerSession FindPeer(string peerId)
        {
            return _server.Peers.FirstOrDefault(
                p => string.Equals(p.PeerId, peerId, StringComparison.OrdinalIgnoreCase));
        }

        private static string ChannelAddress(PeerSession peer)
        {
            return string.Equals(peer.PeerId, ChatServer.DemoPeerId, StringComparison.OrdinalIgnoreCase)
                ? Loc.LocalDemoAddress
                : peer.AddressText;
        }

        private string LocalAddressText()
        {
            string id = _server.MyId;
            return id != null && id.Length == 12 ? BluetoothAddressUtil.Format(id) : id;
        }

        // ------------------------------------------------------------- typing indicator

        private void OnComposerTextChanged()
        {
            if (_shuttingDown) return;

            if (!txtInput.Enabled || string.IsNullOrWhiteSpace(txtInput.Text))
            {
                StopLocalTyping();
                return;
            }

            DateTime now = DateTime.UtcNow;
            _localTypingLastActivityUtc = now;

            if (!_localTyping)
            {
                _localTyping = true;
                _localTypingLastSentUtc = now;
                SendTypingSignal(true);
            }
            else if ((now - _localTypingLastSentUtc).TotalMilliseconds >= AppSettings.TypingRepeatMs)
            {
                _localTypingLastSentUtc = now;
                SendTypingSignal(true);
            }
        }

        private void StopLocalTyping()
        {
            if (!_localTyping) return;
            _localTyping = false;
            SendTypingSignal(false);
        }

        private void SendTypingSignal(bool isTyping)
        {
            try
            {
                bool isPublic = IsPublicKey(_activeKey);
                string scope = isPublic ? Protocol.PublicScope : Protocol.PrivateScope;
                string target = isPublic ? Protocol.TargetPublic : _activeKey;
                _ = _server.SendTypingAsync(scope, target, isTyping);
            }
            catch
            {
                // Typing is best effort and must never break composing.
            }
        }

        private void HandleTyping(string channelKey, PeerSession peer, bool isTyping)
        {
            if (peer == null) return;
            if (string.IsNullOrEmpty(channelKey)) return;

            if (!_typing.TryGetValue(channelKey, out Dictionary<string, DateTime> map))
            {
                map = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
                _typing[channelKey] = map;
            }

            string name = string.IsNullOrWhiteSpace(peer.Nickname) ? Loc.TypingSomeone : peer.Nickname;
            if (isTyping) map[name] = DateTime.UtcNow.AddMilliseconds(AppSettings.TypingExpiryMs);
            else map.Remove(name);

            if (string.Equals(channelKey, _activeKey, StringComparison.OrdinalIgnoreCase))
                UpdateTypingLabel();
        }

        private void ClearTyping(string channelKey, string sender)
        {
            if (string.IsNullOrEmpty(channelKey) || string.IsNullOrEmpty(sender)) return;
            Dictionary<string, DateTime> map;
            if (!_typing.TryGetValue(channelKey, out map)) return;
            if (map.Remove(sender) && string.Equals(channelKey, _activeKey, StringComparison.OrdinalIgnoreCase))
                UpdateTypingLabel();
        }

        private void ClearAllTyping(string channelKey)
        {
            if (string.IsNullOrEmpty(channelKey)) return;
            Dictionary<string, DateTime> map;
            if (!_typing.TryGetValue(channelKey, out map)) return;
            map.Clear();
            if (string.Equals(channelKey, _activeKey, StringComparison.OrdinalIgnoreCase))
                UpdateTypingLabel();
        }

        private void UpdateTypingLabel()
        {
            string text = string.Empty;
            Dictionary<string, DateTime> map;
            if (_typing.TryGetValue(_activeKey, out map) && map.Count > 0)
            {
                DateTime now = DateTime.UtcNow;
                List<string> expired = null;
                foreach (KeyValuePair<string, DateTime> pair in map)
                {
                    if (pair.Value <= now)
                    {
                        if (expired == null) expired = new List<string>();
                        expired.Add(pair.Key);
                    }
                }
                if (expired != null) foreach (string name in expired) map.Remove(name);

                if (map.Count == 1) text = Loc.TypingOne(map.Keys.First());
                else if (map.Count == 2)
                {
                    List<string> names = map.Keys.Take(2).ToList();
                    text = Loc.TypingTwo(names[0], names[1]);
                }
                else if (map.Count > 2) text = Loc.TypingMany(map.Count);
            }

            if (lblTyping.Text != text) lblTyping.Text = text;
        }

        // ------------------------------------------------------------- server events

        private void HandlePeerConnected(PeerSession peer)
        {
            DiagLog.Write("peer", "connected " + peer.Nickname + " (" + peer.PeerId + ") inbound=" + peer.IsInbound);
            string address = ChannelAddress(peer);
            Channel channel = GetOrCreateChannel(peer.PeerId, peer.Nickname, address, false);
            channel.IsOnline = true;
            channel.Title = peer.Nickname;
            channel.Address = address;
            channel.View.SetEmptyState(Loc.EmptyPrivateTitle(channel.Title), Loc.EmptyPrivateSubtitle);

            EnsureChannelItem(channel);
            UpdateChannelItem(channel);
            CancelReconnect(peer.PeerId);

            AppendSystem(channel, Loc.ConnectedTo(peer.Nickname, address));
            AppendSystem(PublicChannel, Loc.JoinedRoom(peer.Nickname, address));

            UpdateChatHeader();
            UpdateComposerState();
            UpdateDemoButton();
            UpdateHealthPill();
        }

        private void HandlePeerUpdated(PeerSession peer)
        {
            Channel channel = GetChannel(peer.PeerId);
            if (channel == null) return;

            channel.Title = peer.Nickname;
            channel.Address = ChannelAddress(peer);
            channel.View.SetEmptyState(Loc.EmptyPrivateTitle(channel.Title), Loc.EmptyPrivateSubtitle);
            UpdateChannelItem(channel);

            if (string.Equals(_activeKey, peer.PeerId, StringComparison.OrdinalIgnoreCase))
                UpdateChatHeader();
        }

        private void HandlePeerDisconnected(string peerId, string reason)
        {
            DiagLog.Write("peer", "disconnected " + peerId + ": " + reason);
            Channel channel = GetChannel(peerId);
            string name = channel != null ? channel.Title : peerId;

            if (channel != null)
            {
                channel.IsOnline = false;
                channel.Unread = 0;
                AppendSystem(channel, Loc.DisconnectedNotice(reason));
                ClearAllTyping(channel.Key);
            }

            ListViewItem item = FindItem(peerId);
            if (item != null)
            {
                _suppressSelection = true;
                lvChannels.Items.Remove(item);
                _suppressSelection = false;
            }

            AppendSystem(PublicChannel, Loc.LeftRoom(name, reason));

            if (string.Equals(_activeKey, peerId, StringComparison.OrdinalIgnoreCase))
                ActivateChannel(PublicKey);
            else
            {
                UpdateComposerState();
                UpdateChatHeader();
            }

            UpdateDemoButton();
            UpdateHealthPill();
        }

        private void HandlePeerDropped(PeerSession peer, string reason)
        {
            if (_shuttingDown || peer == null || peer.IsInbound || peer.Address == null) return;
            if (string.Equals(peer.PeerId, ChatServer.DemoPeerId, StringComparison.OrdinalIgnoreCase)) return;
            if (_manualDisconnects.Remove(peer.PeerId)) return;

            // A replaced session already has its successor registered under the same id;
            // a live peer therefore means this drop is not a lost connection.
            if (FindPeer(peer.PeerId) != null) return;

            StartReconnect(peer.PeerId, peer.Address, peer.Nickname);
        }

        private void HandleMessage(ChatMessage message)
        {
            if (message == null) return;

            bool isPublic = IsPublicKey(message.ChannelKey);
            Channel channel = GetOrCreateChannel(
                message.ChannelKey,
                isPublic ? Loc.PublicRoomName : message.Sender,
                string.Empty,
                isPublic);

            bool active = string.Equals(_activeKey, channel.Key, StringComparison.OrdinalIgnoreCase);
            channel.View.AddMessage(message);

            if (!message.IsOutgoing)
                ClearTyping(channel.Key, message.Sender);

            bool countsAsUnread = message.Kind == ChatMessageKind.Text || message.Kind == ChatMessageKind.File;
            if (countsAsUnread && !message.IsOutgoing && !active)
            {
                channel.Unread++;
                UpdateChannelItem(channel);
            }

            if (!message.IsOutgoing && (message.Kind == ChatMessageKind.Text || message.Kind == ChatMessageKind.File))
                NotifyIncoming(channel, active);

            if (message.MessageId != null || !message.IsOutgoing) UpdateHealthPill();
        }

        private void AppendSystem(Channel channel, string text)
        {
            if (channel == null) return;
            channel.View.AddMessage(new ChatMessage
            {
                ChannelKey = channel.Key,
                Sender = "System",
                Text = text,
                Kind = ChatMessageKind.System,
                TimestampLocal = DateTime.Now
            });
        }

        private void HandleTransferProgress(TransferProgress progress)
        {
            if (progress == null) return;

            int value = (int)Math.Round(progress.Percent * 10.0);
            progressBar.Value = Math.Max(progressBar.Minimum, Math.Min(progressBar.Maximum, value));
            bool active = progress.Percent > 0 && progress.Percent < 100;
            if (progressBar.Visible != active) progressBar.Visible = active;

            lblFile.Text = progress.Incoming
                ? Loc.ReceivingProgress(progress.FileName, FileNames.FormatSize(progress.BytesDone),
                    FileNames.FormatSize(progress.BytesTotal), (int)progress.Percent)
                : Loc.SendingProgress(progress.FileName, FileNames.FormatSize(progress.BytesDone),
                    FileNames.FormatSize(progress.BytesTotal), (int)progress.Percent);
        }

        private bool _statusIdle = true;

        private void SetStatus(string text, bool idle = false)
        {
            _statusIdle = idle;
            statusLabel.Text = text ?? string.Empty;
        }

        // ------------------------------------------------------------- notifications

        private void ToggleSound()
        {
            _prefs.SoundEnabled = !_prefs.SoundEnabled;
            UpdateSoundButton();
            _prefs.Save();
            SetStatus(_prefs.SoundEnabled ? Loc.SoundOnStatus : Loc.SoundOffStatus);
        }

        private void UpdateSoundButton()
        {
            btnSound.IconKind = _prefs.SoundEnabled ? ButtonIcon.Bell : ButtonIcon.BellMuted;
            if (toolTip != null)
            {
                toolTip.SetToolTip(btnSound, _prefs.SoundEnabled ? Loc.TtSoundOn : Loc.TtSoundOff);
            }
        }

        private void NotifyIncoming(Channel channel, bool activeChannel)
        {
            bool foreground = Form.ActiveForm == this && ContainsFocus && WindowState != FormWindowState.Minimized;
            if (!foreground)
            {
                if (_prefs.SoundEnabled) SafeBeep(0x00000040);
                FlashTaskbar();
            }
            else if (!activeChannel)
            {
                if (_prefs.SoundEnabled) SafeBeep(0x00000040);
            }
        }

        private static void SafeBeep(uint type)
        {
            try { MessageBeep(type); } catch { }
        }

        private void FlashTaskbar()
        {
            if (!IsHandleCreated) return;
            try
            {
                var info = new FLASHWINFO
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO)),
                    hwnd = Handle,
                    dwFlags = 0x00000003,   // FLASHW_ALL (caption + taskbar button)
                    uCount = 3,
                    dwTimeout = 0
                };
                FlashWindowEx(ref info);
            }
            catch
            {
                // Taskbar flash is cosmetic.
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MessageBeep(uint uType);

        // ------------------------------------------------------------- adapter / MAC bar

        private bool IsIdleStatus(string text)
        {
            return _statusIdle || string.IsNullOrEmpty(text);
        }

        private void UpdateAdapterState()
        {
            string adapterDetail = null;
            bool available;
            try { available = ChatServer.TryGetAdapterStatus(out adapterDetail); }
            catch (Exception ex) { available = false; adapterDetail = ex.Message; }

            _adapterAvailable = available;
            _adapterDetail = adapterDetail;
            _lastHealthProbeUtc = DateTime.UtcNow;

            // Never disable the actions: the adapter may be switched on after startup,
            // and every action reports a precise error if it still cannot run.
            btnScan.Enabled = !_scanning;
            btnListen.Enabled = true;
            btnListen.Text = _server.IsListening ? Loc.StopListening : Loc.Listen;
            btnConnect.Enabled = !_pairing;
            btnPair.Enabled = !_pairing;
            btnJoinMac.Enabled = true;
            btnAutoJoin.Enabled = !_autoJoining;

            if (!available)
            {
                SetStatus(Loc.AdapterOffStatus(adapterDetail), idle: true);
            }
            else if (IsIdleStatus(statusLabel.Text))
            {
                SetStatus(Loc.ReadyStatus(LocalAddressText(), string.Join("/", BtTransport.ChannelCandidates)), idle: true);
            }

            UpdateHealthPill();
            UpdateMacBar();
            LayoutTopBar();
        }

        private void UpdateHealthPill()
        {
            if (healthPill == null) return;

            int peers = _server.Peers.Count;
            if (!_adapterAvailable)
            {
                healthPill.Text = Loc.PillBluetoothOff;
                healthPill.DotColor = Theme.TextFaint;
                healthPill.FillColor = Theme.Surface2;
                healthPill.PillBorder = Theme.Border;
            }
            else if (_server.IsListening && peers > 0)
            {
                healthPill.Text = Loc.PillHealthy(peers);
                ApplyHealthyPill();
            }
            else if (_server.IsListening)
            {
                healthPill.Text = Loc.PillListening(_server.ListeningChannel);
                ApplyHealthyPill();
            }
            else if (peers > 0)
            {
                healthPill.Text = Loc.PillConnected(peers);
                ApplyHealthyPill();
            }
            else
            {
                healthPill.Text = Loc.PillIdle;
                healthPill.DotColor = Theme.Amber;
                healthPill.FillColor = Theme.Surface2;
                healthPill.PillBorder = Theme.Border;
            }

            int desiredW = Math.Max(Px(128), healthPill.MeasureDesiredWidth());
            if (healthPill.Width != desiredW) healthPill.Width = desiredW;
            LayoutTopBar();
        }

        private void ApplyHealthyPill()
        {
            // Active state is the one bright white capsule in the header; text turns black.
            healthPill.DotColor = Theme.TextOnAccent;
            healthPill.FillColor = Theme.Accent;
            healthPill.PillBorder = Theme.Accent;
        }

        private void UpdateMacBar()
        {
            DiscoveredDevice selected = SelectedDevice();
            if (selected != null && selected.Address != null)
            {
                lblMac.Text = Loc.SelectedMacLabel;
                txtMac.Text = selected.AddressText;
            }
            else
            {
                lblMac.Text = Loc.ThisPcMacLabel;
                string id = _server.MyId;
                txtMac.Text = _adapterAvailable && id != null && id.Length == 12
                    ? BluetoothAddressUtil.Format(id)
                    : Loc.BluetoothOffMac;
            }

            LayoutMacBar();
        }

        private void btnCopyMac_Click(object sender, EventArgs e)
        {
            string value = txtMac.Text;
            if (string.IsNullOrWhiteSpace(value) || BluetoothAddressUtil.Normalize(value) == null)
            {
                SetStatus(Loc.NoMacToCopy);
                return;
            }

            try
            {
                Clipboard.SetText(value);
                SetStatus(Loc.CopiedMac(value));
            }
            catch (Exception ex)
            {
                SetStatus(Loc.CopyMacFailed(ex.Message));
            }
        }

        private void lvDevices_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateMacBar();
        }

        private void UpdateDemoButton()
        {
            btnDemo.Text = _server != null && _server.HasDemoPeer ? Loc.RemoveDemoPeer : Loc.AddDemoPeer;
            if (IsHandleCreated) LayoutTopBar();
        }

        /// <summary>Marshals a callback from any thread onto the UI thread.</summary>
        private void Post(Action action)
        {
            if (IsDisposed || Disposing) return;

            try
            {
                if (IsHandleCreated && InvokeRequired) BeginInvoke(action);
                else action();
            }
            catch (InvalidOperationException) { }
        }

        // ------------------------------------------------------------- UI handlers: devices & listen

        private void btnScan_Click(object sender, EventArgs e)
        {
            ScanAsync();
        }

        private async void ScanAsync()
        {
            if (_scanning) return;

            _scanning = true;
            btnScan.Enabled = false;
            SetStatus(Loc.ReadingDevices);

            try
            {
                List<DiscoveredDevice> devices = await _discovery.ScanAsync(CancellationToken.None);

                lvDevices.BeginUpdate();
                lvDevices.Items.Clear();
                foreach (DiscoveredDevice device in devices)
                {
                    string name = device.Name + (device.Remembered ? Loc.PairedTag : string.Empty);
                    var item = new ListViewItem(new[] { name, device.AddressText });
                    item.Tag = device;
                    lvDevices.Items.Add(item);
                }
                lvDevices.EndUpdate();

                DiagLog.Write("scan", "complete: " + devices.Count + " device(s)");
                SetStatus(devices.Count == 0 ? Loc.NoKnownDevices : Loc.ScanComplete(devices.Count));
            }
            catch (Exception ex)
            {
                DiagLog.Write("scan", "failed: " + ex.Message);
                SetStatus(Loc.ScanFailed(ex.Message));
            }
            finally
            {
                _scanning = false;
                btnScan.Enabled = true;
                UpdateMacBar();
                UpdateAdapterState();
            }
        }

        private async void btnConnect_Click(object sender, EventArgs e)
        {
            await ConnectSelectedDeviceAsync();
        }

        private async void lvDevices_DoubleClick(object sender, EventArgs e)
        {
            await ConnectSelectedDeviceAsync();
        }

        private async Task ConnectSelectedDeviceAsync()
        {
            DiscoveredDevice device = SelectedDevice();
            if (device == null || device.Address == null)
            {
                SetStatus(Loc.SelectDeviceFirst);
                return;
            }

            btnConnect.Enabled = false;
            SetStatus(Loc.ConnectingTo(device.Name, device.AddressText));

            try
            {
                await _server.ConnectAsync(device.Address);
                DiagLog.Write("connect", "ok " + device.Name + " " + device.AddressText);
                SetStatus(Loc.ConnectedToShort(device.Name));
            }
            catch (Exception ex)
            {
                DiagLog.Write("connect", "failed " + device.Name + " " + device.AddressText + ": " + ex.Message);
                string message = ex.Message;
                if (message.IndexOf("authenticat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    message.IndexOf("pair", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    message += Loc.PairFromAppHint;
                }
                SetStatus(Loc.ConnectFailed(message));
            }
            finally
            {
                btnConnect.Enabled = true;
                UpdateComposerState();
                UpdateChatHeader();
            }
        }

        private async void btnPair_Click(object sender, EventArgs e)
        {
            if (_pairing) return;

            DiscoveredDevice device = SelectedDevice();
            if (device == null || device.Address == null)
            {
                SetStatus(Loc.SelectDeviceThenPair);
                return;
            }

            _pairing = true;
            btnPair.Enabled = false;
            btnConnect.Enabled = false;
            SetStatus(Loc.PairingWith(device.Name));

            try
            {
                PairingOutcome outcome = await BluetoothPairing.PairAsync(Handle, device.Address, device.Name);
                DiagLog.Write("pair", device.Name + " " + device.AddressText + ": success=" + outcome.Success + " " + outcome.Message);
                SetStatus(outcome.Message);

                if (outcome.Success)
                {
                    // Give the stack a moment to finish storing the link key before RFCOMM connect.
                    try { await Task.Delay(800); } catch { }
                    await ConnectSelectedDeviceAsync();
                }
            }
            catch (Exception ex)
            {
                DiagLog.Write("pair", device.Name + " " + device.AddressText + ": exception " + ex.Message);
                SetStatus(Loc.PairingFailed(ex.Message));
            }
            finally
            {
                _pairing = false;
                btnPair.Enabled = true;
                btnConnect.Enabled = true;
            }
        }

        private DiscoveredDevice SelectedDevice()
        {
            if (lvDevices.SelectedItems.Count == 0) return null;
            return lvDevices.SelectedItems[0].Tag as DiscoveredDevice;
        }

        private void TryStartAutoListen()
        {
            if (_prefs == null || !_prefs.AutoListen || _listenStoppedByUser || _server.IsListening) return;

            try
            {
                _server.StartListening();
                btnListen.Text = Loc.StopListening;
                SetStatus(Loc.ListeningAuto(_server.ListeningChannel));
            }
            catch (Exception ex)
            {
                DiagLog.Write("listen", "auto-listen failed: " + ex.Message);
                SetStatus(Loc.AutoListenFailed(ex.Message));
            }
        }

        private void btnListen_Click(object sender, EventArgs e)
        {
            try
            {
                if (_server.IsListening)
                {
                    _listenStoppedByUser = true;
                    _server.StopListening();
                    DiagLog.Write("listen", "stopped by user");
                    btnListen.Text = Loc.Listen;
                }
                else
                {
                    _listenStoppedByUser = false;
                    _server.StartListening();
                    DiagLog.Write("listen", "started on channel " + _server.ListeningChannel);
                    btnListen.Text = Loc.StopListening;
                }
            }
            catch (Exception ex)
            {
                DiagLog.Write("listen", "failed: " + ex.Message);
                SetStatus(Loc.BluetoothError(ex.Message));
                btnListen.Text = _server.IsListening ? Loc.StopListening : Loc.Listen;
            }
            finally
            {
                // The radio may have been switched on since startup: refresh the MAC bar,
                // the health pill and the status text from the live adapter probe.
                UpdateAdapterState();
                UpdateChatHeader();
                UpdateComposerState();
            }
        }

        private void btnDisconnect_Click(object sender, EventArgs e)
        {
            if (IsPublicKey(_activeKey)) return;
            DisconnectPeerManually(_activeKey, Loc.ReasonDisconnectedByYou);
        }

        private void DisconnectPeerManually(string peerId, string reason)
        {
            _manualDisconnects.Add(peerId);
            try { _server.DisconnectPeer(peerId, reason); }
            finally
            {
                if (FindPeer(peerId) != null || _manualDisconnects.Count > 64) _manualDisconnects.Remove(peerId);
            }
        }

        private void btnDemo_Click(object sender, EventArgs e)
        {
            try
            {
                if (_server.HasDemoPeer)
                    _server.DisconnectPeer(ChatServer.DemoPeerId, Loc.DemoPeerRemovedReason);
                else
                    _server.AddDemoPeer();
            }
            catch (Exception ex)
            {
                SetStatus(Loc.DemoPeerError(ex.Message));
            }

            UpdateDemoButton();
            UpdateComposerState();
            UpdateChatHeader();
            UpdateHealthPill();
        }

        private async void btnJoinMac_Click(object sender, EventArgs e)
        {
            using (var dialog = new MacPromptForm())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                string normalized = BluetoothAddressUtil.Normalize(dialog.MacText);
                if (normalized == null)
                {
                    MessageBox.Show(this, Loc.InvalidMacMessage, Loc.InvalidMacTitle,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string formatted = BluetoothAddressUtil.Format(normalized);
                btnJoinMac.Enabled = false;
                SetStatus(Loc.Joining(formatted));

                try
                {
                    BluetoothAddress address = BluetoothAddress.Parse(formatted);
                    await _server.ConnectAsync(address);
                    DiagLog.Write("connect", "join-by-mac ok " + formatted);
                    SetStatus(Loc.ConnectedToShort(formatted));
                }
                catch (Exception ex)
                {
                    DiagLog.Write("connect", "join-by-mac failed " + formatted + ": " + ex.Message);
                    SetStatus(Loc.JoinFailed(ex.Message));
                }
                finally
                {
                    btnJoinMac.Enabled = true;
                    UpdateComposerState();
                    UpdateChatHeader();
                }
            }
        }

        private async void btnAutoJoin_Click(object sender, EventArgs e)
        {
            if (_autoJoining)
            {
                _autoJoining = false;
                SetStatus(Loc.AutoJoinStopPending);
                return;
            }

            if (_server.Peers.Count > 0)
            {
                SetStatus(Loc.AlreadyConnected);
                return;
            }

            _autoJoining = true;
            btnAutoJoin.Text = Loc.StopAutoJoin;
            LayoutTopBar();

            try
            {
                SetStatus(Loc.AutoJoinScanning);
                List<DiscoveredDevice> devices = await _discovery.ScanAsync(CancellationToken.None);

                List<DiscoveredDevice> candidates = devices
                    .Where(d => d.Address != null)
                    .Where(d => !string.Equals(BluetoothAddressUtil.Normalize(d.Address), _server.MyId,
                                               StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(d => d.Remembered)
                    .Take(5)
                    .ToList();

                if (candidates.Count == 0)
                {
                    SetStatus(Loc.AutoJoinNoCandidates);
                    return;
                }

                foreach (DiscoveredDevice device in candidates)
                {
                    if (!_autoJoining || _server.Peers.Count > 0) break;

                    SetStatus(Loc.AutoJoinTrying(device.Name, device.AddressText));
                    try
                    {
                        await _server.ConnectAsync(device.Address, 10000);
                    }
                    catch
                    {
                        // Not a chat peer, busy, or out of range: try the next candidate.
                    }
                }

                SetStatus(_server.Peers.Count > 0 ? Loc.AutoJoinConnected : Loc.AutoJoinNoAnswer);
            }
            catch (Exception ex)
            {
                SetStatus(Loc.AutoJoinFailed(ex.Message));
            }
            finally
            {
                _autoJoining = false;
                btnAutoJoin.Text = Loc.AutoJoin;
                LayoutTopBar();
                UpdateComposerState();
                UpdateChatHeader();
            }
        }

        // ------------------------------------------------------------- automatic reconnect

        private void StartReconnect(string peerId, BluetoothAddress address, string nickname)
        {
            if (string.IsNullOrEmpty(peerId) || address == null) return;
            CancelReconnect(peerId);

            var cts = new CancellationTokenSource();
            _reconnectCts[peerId] = cts;
            _ = ReconnectLoopAsync(peerId, address, nickname ?? Loc.PeerMetaFallback, cts);
        }

        private void CancelReconnect(string peerId)
        {
            if (string.IsNullOrEmpty(peerId)) return;
            CancellationTokenSource cts;
            if (_reconnectCts.TryGetValue(peerId, out cts))
            {
                _reconnectCts.Remove(peerId);
                try { cts.Cancel(); } catch { }
            }
        }

        private async Task ReconnectLoopAsync(string peerId, BluetoothAddress address, string nickname,
                                              CancellationTokenSource cts)
        {
            string label = nickname + " (" + BluetoothAddressUtil.Format(address) + ")";
            int[] delays = AppSettings.ReconnectDelaysMs;

            try
            {
                SetStatus(Loc.ConnectionLost(label));

                for (int i = 0; i < delays.Length && !cts.IsCancellationRequested && !_shuttingDown; i++)
                {
                    await Task.Delay(delays[i], cts.Token);

                    if (cts.IsCancellationRequested || _shuttingDown) return;
                    if (FindPeer(peerId) != null) return;
                    if (_server.Peers.Count >= AppSettings.MaxPeers)
                    {
                        SetStatus(Loc.ReconnectPeerLimit(label, AppSettings.MaxPeers));
                        return;
                    }

                    SetStatus(Loc.Reconnecting(label, i + 1, delays.Length));
                    try
                    {
                        await _server.ConnectAsync(address, AppSettings.ReconnectAttemptTimeoutMs);
                        SetStatus(Loc.Reconnected(label));
                        return;
                    }
                    catch (Exception ex)
                    {
                        if (i == delays.Length - 1)
                        {
                            SetStatus(Loc.ReconnectFailed(label, ex.Message));
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Manual disconnect, connection restored, or app closing.
            }
            catch (Exception ex)
            {
                SetStatus(Loc.ReconnectStopped(nickname, ex.Message));
            }
            finally
            {
                CancellationTokenSource current;
                if (_reconnectCts.TryGetValue(peerId, out current) && ReferenceEquals(current, cts))
                    _reconnectCts.Remove(peerId);
                cts.Dispose();
            }
        }

        // ------------------------------------------------------------- channel list & nickname

        private void lvChannels_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressSelection) return;
            if (lvChannels.SelectedItems.Count == 0) return;

            string key = lvChannels.SelectedItems[0].Tag as string;
            if (string.IsNullOrEmpty(key)) return;
            if (string.Equals(key, _activeKey, StringComparison.OrdinalIgnoreCase)) return;

            ActivateChannel(key);
        }

        private void txtNickname_Leave(object sender, EventArgs e)
        {
            ApplyNickname();
        }

        private void txtNickname_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ApplyNickname();
                txtNickname.SelectAll();
            }
        }

        private void ApplyNickname()
        {
            string clean = MessageRouter.SanitizeNickname(txtNickname.Text);
            txtNickname.Text = clean;
            _server.Nickname = clean;

            if (!string.Equals(_prefs.Nickname, clean, StringComparison.Ordinal))
            {
                _prefs.Nickname = clean;
                _prefs.Save();
            }
            SetStatus(Loc.NicknameSet(clean));
        }

        // ------------------------------------------------------------- composing

        private void btnSend_Click(object sender, EventArgs e)
        {
            SendCurrentMessageAsync();
        }

        private void txtInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                SendCurrentMessageAsync();
            }
        }

        private void InsertEmoji(string emoji)
        {
            if (string.IsNullOrEmpty(emoji) || !txtInput.Enabled) return;

            int start = txtInput.SelectionStart;
            int len = txtInput.SelectionLength;
            string text = txtInput.Text ?? string.Empty;
            if (start < 0) start = 0;
            if (start > text.Length) start = text.Length;
            if (len < 0) len = 0;
            if (start + len > text.Length) len = text.Length - start;

            string before = text.Substring(0, start);
            string after = text.Substring(start + len);
            txtInput.Text = before + emoji + after;
            txtInput.SelectionStart = txtInput.SelectionLength = (before + emoji).Length;
            txtInput.Focus();
        }

        private async void SendCurrentMessageAsync()
        {
            string text = txtInput.Text;
            if (string.IsNullOrWhiteSpace(text)) return;

            string channelKey = _activeKey;
            StopLocalTyping();

            try
            {
                if (IsPublicKey(channelKey))
                    await _server.SendTextAsync(Protocol.PublicScope, Protocol.TargetPublic, text);
                else
                    await _server.SendTextAsync(Protocol.PrivateScope, channelKey, text);

                if (string.Equals(_activeKey, channelKey, StringComparison.OrdinalIgnoreCase))
                {
                    txtInput.Clear();
                    txtInput.Focus();
                }
            }
            catch (Exception ex)
            {
                HandleMessage(new ChatMessage
                {
                    ChannelKey = channelKey,
                    Sender = "System",
                    Text = Loc.SendFailed(ex.Message),
                    Kind = ChatMessageKind.Error,
                    TimestampLocal = DateTime.Now
                });
            }
        }

        // ------------------------------------------------------------- files

        private void EnableFileDrop(Control control)
        {
            if (control == null) return;
            control.AllowDrop = true;
            control.DragEnter += FileDrop_DragEnter;
            control.DragOver += FileDrop_DragEnter;
            control.DragDrop += FileDrop_DragDrop;
            foreach (Control child in control.Controls) EnableFileDrop(child);
        }

        private void FileDrop_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                e.Effect = files != null && files.Length == 1 ? DragDropEffects.Copy : DragDropEffects.None;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void FileDrop_DragDrop(object sender, DragEventArgs e)
        {
            if (e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

            if (files.Length > 1)
            {
                SetStatus(Loc.DropOneFileAtATime((int)(AppSettings.MaxFileBytes / (1024 * 1024))));
                return;
            }

            AttachFile(files[0], true);
        }

        private bool AttachFile(string path, bool showErrors)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;

            if (Directory.Exists(path))
            {
                return RejectAttachment(Loc.FoldersNotAllowed, showErrors);
            }

            FileInfo info;
            try { info = new FileInfo(path); }
            catch (Exception ex) { return RejectAttachment(Loc.FileUnreadable(ex.Message), showErrors); }

            if (!info.Exists) return RejectAttachment(Loc.SelectedFileMissing, showErrors);
            if (info.Length <= 0) return RejectAttachment(Loc.EmptyFilesNotAllowed, showErrors);
            if (info.Length > AppSettings.MaxFileBytes)
            {
                return RejectAttachment(Loc.FileTooLargeForAttach((int)(AppSettings.MaxFileBytes / (1024 * 1024))), showErrors);
            }

            _selectedFilePath = info.FullName;
            lblFile.Text = info.Name + " (" + FileNames.FormatSize(info.Length) + ")";
            progressBar.Value = 0;
            progressBar.Visible = false;
            UpdateComposerState();
            SetStatus(Loc.AttachedFile(info.Name, FileNames.FormatSize(info.Length)));
            return true;
        }

        private bool RejectAttachment(string message, bool showErrors)
        {
            SetStatus(message);
            if (showErrors)
            {
                MessageBox.Show(this, message, Loc.CannotAttachFileTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return false;
        }

        /// <summary>Clears the transfer readout when no file is attached (for example after a card Retry).</summary>
        private void ResetIdleFileProgress()
        {
            if (_selectedFilePath != null) return;
            lblFile.Text = Loc.NoFileHint;
            progressBar.Value = 0;
            progressBar.Visible = false;
        }

        private void ClearAttachment()
        {
            _selectedFilePath = null;
            lblFile.Text = Loc.NoFileHint;
            progressBar.Value = 0;
            progressBar.Visible = false;
            UpdateComposerState();
        }

        private void btnSelectFile_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = Loc.SelectFileDialogTitle;
                dialog.Filter = Loc.AllFilesFilter;
                dialog.CheckFileExists = true;
                dialog.Multiselect = false;

                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                AttachFile(dialog.FileName, true);
            }
        }

        private async void btnSendFile_Click(object sender, EventArgs e)
        {
            if (_selectedFilePath == null || _transferring) return;
            await SendFileToChannelAsync(_selectedFilePath, _activeKey, clearOnSuccess: true);
        }

        private void RetryFileFromCard(ChatMessage message)
        {
            if (message == null) return;
            string path = message.FilePath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                SetStatus(Loc.RetryOriginalMissing);
                return;
            }
            string channelKey = string.IsNullOrEmpty(message.ChannelKey) ? _activeKey : message.ChannelKey;
            _ = SendFileToChannelAsync(path, channelKey, clearOnSuccess: false);
        }

        private async Task SendFileToChannelAsync(string path, string channelKey, bool clearOnSuccess)
        {
            if (_transferring)
            {
                SetStatus(Loc.TransferInProgress);
                return;
            }
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                SetStatus(Loc.AttachedFileMissing);
                return;
            }

            bool isPublic = IsPublicKey(channelKey);
            if (!isPublic && FindPeer(channelKey) == null)
            {
                SetStatus(Loc.PeerNoLongerConnected);
                return;
            }

            string scope = isPublic ? Protocol.PublicScope : Protocol.PrivateScope;
            string target = isPublic ? Protocol.TargetPublic : channelKey;
            string fileName = Path.GetFileName(path);

            _transferring = true;
            btnSelectFile.Enabled = false;
            UpdateComposerState();
            SetStatus(Loc.Transferring(fileName));

            try
            {
                var progress = new Progress<TransferProgress>(HandleTransferProgress);
                await _server.SendFileAsync(scope, target, path, progress);

                SetStatus(Loc.TransferFinished(fileName));
                if (clearOnSuccess && string.Equals(path, _selectedFilePath, StringComparison.OrdinalIgnoreCase))
                    ClearAttachment();
                else
                    ResetIdleFileProgress();
            }
            catch (Exception ex)
            {
                ResetIdleFileProgress();
                SetStatus(Loc.TransferFailed(ex.Message));
            }
            finally
            {
                _transferring = false;
                btnSelectFile.Enabled = true;
                UpdateComposerState();
            }
        }
    }
}
