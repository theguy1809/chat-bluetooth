using System;
using System.Globalization;

namespace BluetoothChat
{
    /// <summary>
    /// Central dictionary of every user-facing string in English and Vietnamese.
    /// Storage and wire protocol stay language-neutral: only what the user sees is localized.
    /// </summary>
    public static class Loc
    {
        private static volatile bool _vietnamese;

        public static bool IsVietnamese { get { return _vietnamese; } }
        public static string Language { get { return _vietnamese ? "vi" : "en"; } }

        public static string Normalize(string language)
        {
            if (string.IsNullOrWhiteSpace(language)) return string.Empty;
            string value = language.Trim().ToLowerInvariant();
            if (value.StartsWith("vi", StringComparison.Ordinal)) return "vi";
            if (value.StartsWith("en", StringComparison.Ordinal)) return "en";
            return string.Empty;
        }

        /// <summary>
        /// Empty saved value means "auto": follow the Windows display language.
        /// </summary>
        public static string ResolveLanguage(string saved)
        {
            string explicitLanguage = Normalize(saved);
            if (explicitLanguage.Length > 0) return explicitLanguage;

            try
            {
                CultureInfo ui = CultureInfo.CurrentUICulture;
                if (ui != null && string.Equals(ui.TwoLetterISOLanguageName, "vi", StringComparison.OrdinalIgnoreCase))
                    return "vi";
            }
            catch
            {
                // Culture info is best effort; fall back to English.
            }
            return "en";
        }

        public static void SetLanguage(string language)
        {
            string normalized = Normalize(language);
            _vietnamese = normalized == "vi";
        }

        public static string P(string en, string vi) { return _vietnamese ? vi : en; }
        public static string F(string en, string vi, params object[] args)
        {
            return string.Format(_vietnamese ? vi : en, args);
        }

        // ---------------------------------------------------------------- application
        public static string Tagline { get { return P("Bluetooth chat for Windows", "Trò chuyện Bluetooth cho Windows"); } }
        public static string UnexpectedErrorTitle { get { return P("Unexpected error", "Lỗi không mong muốn"); } }
        public static string UnknownFatalError { get { return P("Unknown fatal error", "Lỗi nghiêm trọng không xác định"); } }
        public static string FatalErrorTitle { get { return P("Fatal error", "Lỗi nghiêm trọng"); } }
        public static string Ready { get { return P("Ready.", "Sẵn sàng."); } }

        // ---------------------------------------------------------------- top bar
        public static string NicknameLabel { get { return P("Nickname", "Biệt danh"); } }
        public static string ToggleSoundsAccessible { get { return P("Toggle message sounds", "Bật/tắt âm thanh tin nhắn"); } }
        public static string ScanDevices { get { return P("Scan Devices", "Quét thiết bị"); } }
        public static string Listen { get { return P("Listen", "Lắng nghe"); } }
        public static string StopListening { get { return P("Stop Listening", "Dừng lắng nghe"); } }
        public static string AutoJoin { get { return P("Auto-Join", "Tự kết nối"); } }
        public static string StopAutoJoin { get { return P("Stop Auto-Join", "Dừng tự kết nối"); } }
        public static string JoinByMac { get { return P("Join by MAC…", "Kết nối bằng MAC…"); } }
        public static string AddDemoPeer { get { return P("Add Demo Peer", "Thêm máy Demo"); } }
        public static string RemoveDemoPeer { get { return P("Remove Demo Peer", "Xoá máy Demo"); } }
        public static string LanguageButton { get { return _vietnamese ? "VI" : "EN"; } }
        public static string HelpButton { get { return P("Help", "Trợ giúp"); } }
        public static string GamesButton { get { return P("Games", "Trò chơi"); } }
        public static string VersionText { get { return "v" + UpdateService.CurrentVersionText + "  ·  .NET 8"; } }

        // ---------------------------------------------------------------- auto-update
        public static string TtCheckUpdates { get { return P("Updates: click to check now (checked automatically on startup)", "Cập nhật: nhấn để kiểm tra ngay (tự động kiểm tra khi khởi động)"); } }
        public static string TtCheckingUpdates { get { return P("Checking for a newer version…", "Đang tìm phiên bản mới hơn…"); } }
        public static string TtUpdateDownloading(string version) { return F("Downloading v{0} in the background…", "Đang tải v{0} ở nền…", version); }
        public static string TtUpdateReady(string version) { return F("v{0} is downloaded and verified. Click to restart and install.", "Đã tải và kiểm tra v{0}. Nhấn để khởi động lại và cài đặt.", version); }
        public static string TtUpdateRetry(string version) { return F("The download of v{0} failed. Click to try again.", "Tải v{0} thất bại. Nhấn để thử lại.", version); }
        public static string UpdateCheckingLabel { get { return P("Checking…", "Đang kiểm tra…"); } }
        public static string UpdateDownloadingLabel(int percent) { return F("Updating… {0}%", "Đang cập nhật… {0}%", percent); }
        public static string UpdateReadyLabel(string version) { return F("Update v{0}", "Cập nhật v{0}", version); }
        public static string UpdateUpToDateLabel(string version) { return F("v{0}  ·  Up to date", "v{0}  ·  Mới nhất", version); }
        public static string CheckingUpdatesStatus { get { return P("Checking for updates…", "Đang kiểm tra bản cập nhật…"); } }
        public static string UpdateAvailableStatus(string version) { return F("Version {0} is available - downloading it in the background…", "Đã có phiên bản {0} - đang tải xuống ở nền…", version); }
        public static string UpdateReadyStatus(string version) { return F("Version {0} is downloaded and verified. Click \"Update v{0}\" to restart and install.", "Đã tải và kiểm tra phiên bản {0}. Nhấn \"Cập nhật v{0}\" để khởi động lại và cài đặt.", version); }
        public static string UpdateDownloadFailed(string error) { return F("Update download failed: {0}", "Tải bản cập nhật thất bại: {0}", error); }
        public static string UpdateCheckFailed(string error) { return F("Update check failed: {0}", "Kiểm tra bản cập nhật thất bại: {0}", error); }
        public static string UpToDateStatus(string version) { return F("You have the latest version (v{0}).", "Bạn đang dùng phiên bản mới nhất (v{0}).", version); }
        public static string UpdateConfirmTitle { get { return P("Install update", "Cài đặt cập nhật"); } }
        public static string UpdateConfirmBody(string version) { return F("Bluetooth Chat v{0} is ready to install.\n\nThe app will restart now to finish the update.", "Bluetooth Chat v{0} đã sẵn sàng để cài đặt.\n\nỨng dụng sẽ khởi động lại để hoàn tất cập nhật.", version); }
        public static string UpdateInstallFailed(string error) { return F("Could not start the update: {0}", "Không thể bắt đầu cập nhật: {0}", error); }
        public static string UpdateInstallStarted { get { return P("Restarting to finish the update…", "Đang khởi động lại để hoàn tất cập nhật…"); } }
        public static string UpdatedStatus(string version) { return F("Updated to v{0}.", "Đã cập nhật lên v{0}.", version); }

        // ---------------------------------------------------------------- MAC bar
        public static string ThisPcMacLabel { get { return P("This PC MAC:", "MAC máy này:"); } }
        public static string SelectedMacLabel { get { return P("Selected MAC:", "MAC đã chọn:"); } }
        public static string BluetoothOffMac { get { return P("(Bluetooth off)", "(Bluetooth tắt)"); } }
        public static string CopyButton { get { return P("Copy", "Sao chép"); } }
        public static string MacHint
        {
            get
            {
                return P("Select a device to see its address  ·  share this MAC so your partner can Join by MAC",
                         "Chọn một thiết bị để xem địa chỉ  ·  chia sẻ MAC này để máy kia kết nối bằng MAC");
            }
        }

        // ---------------------------------------------------------------- tooltips
        public static string TtScan { get { return P("Find paired and nearby discoverable Bluetooth devices", "Tìm thiết bị Bluetooth đã ghép đôi và ở gần"); } }
        public static string TtListen { get { return P("Open or close the RFCOMM listener so the other PC can connect", "Mở hoặc đóng kênh lắng nghe RFCOMM để máy kia có thể kết nối"); } }
        public static string TtAutoJoin { get { return P("Try known devices in order until one answers as a chat peer", "Thử kết nối lần lượt các thiết bị đã biết cho tới khi gặp máy đang mở ứng dụng"); } }
        public static string TtJoinMac { get { return P("Connect directly to a peer by its Bluetooth MAC address", "Kết nối trực tiếp tới máy kia bằng địa chỉ MAC Bluetooth"); } }
        public static string TtDemo { get { return P("Add or remove the built-in loopback Demo Peer (no Bluetooth needed)", "Thêm hoặc xoá máy Demo ảo có sẵn (không cần Bluetooth)"); } }
        public static string TtCopyMac { get { return P("Copy the MAC address shown in the bar", "Sao chép địa chỉ MAC đang hiển thị trên thanh"); } }
        public static string TtEmoji { get { return P("Insert an emoji", "Chèn biểu cảm"); } }
        public static string TtSend { get { return P("Send message (Enter). Shift+Enter adds a new line.", "Gửi tin nhắn (Enter). Shift+Enter để xuống dòng."); } }
        public static string TtSendFile { get { return P("Transfer the attached file (10 MB limit)", "Gửi tệp đã đính kèm (tối đa 10 MB)"); } }
        public static string TtSelectFile { get { return P("Choose a file, or drag and drop one onto the window", "Chọn một tệp, hoặc kéo thả tệp vào cửa sổ"); } }
        public static string TtTyping { get { return P("Shown while another peer is typing", "Hiện khi máy khác đang nhập"); } }
        public static string TtConnect { get { return P("Connect to the selected device", "Kết nối tới thiết bị đã chọn"); } }
        public static string TtPair { get { return P("Pair the selected device with Windows", "Ghép đôi thiết bị đã chọn với Windows"); } }
        public static string TtDisconnect { get { return P("Disconnect the selected peer", "Ngắt kết nối máy đang chọn"); } }
        public static string TtLanguage { get { return P("Language: English (click to switch to Tiếng Việt)", "Ngôn ngữ: Tiếng Việt (nhấn để chuyển sang English)"); } }
        public static string LanguageButtonAccessible { get { return P("Switch language to Tiếng Việt", "Chuyển ngôn ngữ sang English"); } }
        public static string LanguageSwitched { get { return P("Language switched to English.", "Đã chuyển sang Tiếng Việt."); } }
        public static string TtHelp { get { return P("How to connect two PCs", "Hướng dẫn kết nối hai máy"); } }
        public static string TtGames { get { return P("Play games with a connected peer or the Demo Peer", "Chơi trò chơi với máy đang kết nối hoặc máy Demo"); } }
        public static string TtSoundOn { get { return P("Message sounds: on (click to mute)", "Âm thanh tin nhắn: đang bật (nhấn để tắt)"); } }
        public static string TtSoundOff { get { return P("Message sounds: muted (click to turn on)", "Âm thanh tin nhắn: đang tắt (nhấn để bật)"); } }

        // ---------------------------------------------------------------- sidebar
        public static string DevicesTitle { get { return P("Bluetooth devices", "Thiết bị Bluetooth"); } }
        public static string DevicesSubtitle { get { return P("Paired & nearby", "Đã ghép & ở gần"); } }
        public static string RoomsTitle { get { return P("Rooms & peers", "Phòng & máy"); } }
        public static string ColDevice { get { return P("Device", "Thiết bị"); } }
        public static string ColAddress { get { return P("Address", "Địa chỉ"); } }
        public static string ColChannel { get { return P("Channel", "Kênh"); } }
        public static string ColStatus { get { return P("Status", "Trạng thái"); } }
        public static string ConnectButton { get { return P("Connect", "Kết nối"); } }
        public static string PairButton { get { return P("Pair Selected", "Ghép đôi"); } }
        public static string DisconnectButton { get { return P("Disconnect Selected Peer", "Ngắt kết nối máy đã chọn"); } }
        public static string StatusOnline { get { return P("Online", "Trực tuyến"); } }
        public static string StatusOffline { get { return P("Offline", "Ngoại tuyến"); } }
        public static string PairedTag { get { return P("  [paired]", "  [đã ghép]"); } }
        public static string LocalDemoAddress { get { return P("local demo", "demo nội bộ"); } }
        public static string OnlineCount(int online)
        {
            return _vietnamese ? online + " trực tuyến" : online + " online";
        }

        // ---------------------------------------------------------------- chat header / empty state
        public static string PublicRoomTitle { get { return P("#  Public Room", "#  Phòng chung"); } }
        public static string PublicRoomName { get { return P("Public Room", "Phòng chung"); } }
        public static string PublicSubtitleNoPeers
        {
            get
            {
                return P("No peers connected yet - click Add Demo Peer to try the room offline",
                         "Chưa có máy nào kết nối - nhấn Thêm máy Demo để thử phòng khi chỉ có một máy");
            }
        }
        public static string PublicSubtitlePeers(int peers)
        {
            if (_vietnamese)
                return peers + " máy trực tuyến  ·  tin nhắn được chuyển tiếp tới mọi máy đang kết nối";
            return peers + (peers == 1 ? " peer online" : " peers online") +
                   "  ·  messages are relayed to everyone connected";
        }
        public static string WindowTitlePublic { get { return "Bluetooth Chat - " + PublicRoomName; } }
        public static string WindowTitlePrivate(string title) { return "Bluetooth Chat - " + title; }
        public static string OnlineSuffix { get { return P("  ·  Online", "  ·  Trực tuyến"); } }
        public static string OfflineSuffix { get { return P("  ·  Offline", "  ·  Ngoại tuyến"); } }
        public static string EmptyPublicTitle { get { return P("No messages yet", "Chưa có tin nhắn"); } }
        public static string EmptyPublicSubtitle
        {
            get
            {
                return P("Say hello, or click Add Demo Peer to try the room without a second PC.",
                         "Hãy gửi lời chào, hoặc nhấn Thêm máy Demo để thử phòng khi chỉ có một máy.");
            }
        }
        public static string EmptyPrivateTitle(string title) { return P("Chat with " + title, "Trò chuyện với " + title); }
        public static string EmptyPrivateSubtitle
        {
            get
            {
                return P("Private messages and file cards with this peer appear here.",
                         "Tin nhắn riêng và thẻ tệp với máy này sẽ hiện ở đây.");
            }
        }
        public static string JumpLatest { get { return P("↓  New messages", "↓  Tin nhắn mới"); } }

        // ---------------------------------------------------------------- typing indicator
        public static string TypingSomeone { get { return P("Someone", "Ai đó"); } }
        public static string TypingOne(string name) { return P(name + " is typing…", name + " đang nhập…"); }
        public static string TypingTwo(string first, string second)
        {
            return P(first + " and " + second + " are typing…", first + " và " + second + " đang nhập…");
        }
        public static string TypingMany(int count) { return P(count + " people are typing…", count + " người đang nhập…"); }

        // ---------------------------------------------------------------- composer
        public static string AttachFileButton { get { return P("Attach File…", "Đính kèm tệp…"); } }
        public static string SendFileButton { get { return P("Send File", "Gửi tệp"); } }
        public static string NoFileHint { get { return P("Drop a file here or click Attach File…", "Kéo thả tệp vào đây hoặc nhấn Đính kèm tệp…"); } }
        public static string InputPlaceholder { get { return P("Type a message…", "Nhập tin nhắn…"); } }
        public static string InsertEmojiAccessible { get { return P("Insert emoji", "Chèn biểu cảm"); } }
        public static string SendButton { get { return P("Send", "Gửi"); } }

        // ---------------------------------------------------------------- transcript (ChatView)
        public static string YouLabel { get { return P("You", "Bạn"); } }
        public static string PeerMetaFallback { get { return P("peer", "máy kia"); } }
        public static string HistoryTag { get { return P("history", "lịch sử"); } }
        public static string SomethingWentWrong { get { return P("Something went wrong.", "Đã xảy ra lỗi."); } }
        public static string FileActionRetry { get { return P("Retry", "Thử lại"); } }
        public static string FileActionOpen { get { return P("Open", "Mở"); } }
        public static string FileActionShow { get { return P("Show in folder", "Mở thư mục"); } }
        public static string LoadingPreview { get { return P("Loading preview…", "Đang tải xem trước…"); } }
        public static string FileStateSending { get { return P(" · Sending…", " · Đang gửi…"); } }
        public static string FileStateSent { get { return P(" · Sent", " · Đã gửi"); } }
        public static string FileStateFailed { get { return P(" · Failed", " · Gửi lỗi"); } }
        public static string FileStateSaved { get { return P(" · Saved", " · Đã lưu"); } }
        public static string FileStateMissing { get { return P(" · file missing", " · thiếu tệp"); } }
        public static string FileDefaultName { get { return P("file", "tệp"); } }
        public static string FileBadgeFallback { get { return P("FILE", "TỆP"); } }
        public static string FileNoLongerOnDisk(string path)
        {
            return P("That file is no longer on disk: " + path, "Tệp này không còn trên ổ đĩa: " + path);
        }
        public static string CouldNotOpen(string message) { return P("Could not open it: " + message, "Không thể mở: " + message); }
        public static string FormatTimestamp(DateTime local)
        {
            if (local.Date == DateTime.Today) return local.ToString("HH:mm");
            return _vietnamese ? local.ToString("dd/MM, HH:mm") : local.ToString("MMM d, HH:mm");
        }

        // ---------------------------------------------------------------- system notices & statuses
        public static string ConnectedTo(string name, string address)
        {
            return P("Connected to " + name + " (" + address + ").", "Đã kết nối tới " + name + " (" + address + ").");
        }
        public static string JoinedRoom(string name, string address)
        {
            return P(name + " (" + address + ") joined.", name + " (" + address + ") đã tham gia.");
        }
        public static string DisconnectedNotice(string reason) { return P("Disconnected: " + reason, "Đã ngắt kết nối: " + reason); }
        public static string LeftRoom(string name, string reason) { return P(name + " left (" + reason + ")", name + " đã rời phòng (" + reason + ")"); }
        public static string ReceivingProgress(string name, string done, string total, int percent)
        {
            return P("Receiving \"" + name + "\"  " + done + " / " + total + "  (" + percent + "%)",
                     "Đang nhận \"" + name + "\"  " + done + " / " + total + "  (" + percent + "%)");
        }
        public static string SendingProgress(string name, string done, string total, int percent)
        {
            return P("Sending \"" + name + "\"  " + done + " / " + total + "  (" + percent + "%)",
                     "Đang gửi \"" + name + "\"  " + done + " / " + total + "  (" + percent + "%)");
        }
        public static string SendFailed(string message) { return P("Send failed: " + message, "Gửi thất bại: " + message); }
        public static string SoundOnStatus { get { return P("Message sounds are on.", "Đã bật âm thanh tin nhắn."); } }
        public static string SoundOffStatus { get { return P("Message sounds are muted.", "Đã tắt âm thanh tin nhắn."); } }

        // ---------------------------------------------------------------- adapter, MAC bar, health pill
        public static string AdapterOffStatus(string detail)
        {
            string suffix = string.IsNullOrWhiteSpace(detail) ? string.Empty : P(" Windows said: " + detail, " Windows báo: " + detail);
            return P("Bluetooth is off or unavailable. Turn it on, then click Listen to retry.",
                     "Bluetooth đang tắt hoặc không khả dụng. Hãy bật Bluetooth rồi nhấn Lắng nghe để thử lại.") + suffix;
        }
        public static string ReadyStatus(string mac, string channels)
        {
            return P("Ready. This PC is " + mac + ". Listening uses RFCOMM channels " + channels + ".",
                     "Sẵn sàng. Máy này có địa chỉ " + mac + ". Kênh lắng nghe dùng RFCOMM " + channels + ".");
        }
        public static string PillBluetoothOff { get { return P("Bluetooth off", "Bluetooth tắt"); } }
        public static string PillHealthy(int peers) { return P("Healthy · " + peers + (peers == 1 ? " peer" : " peers"), "Ổn định · " + peers + " máy"); }
        public static string PillListening(int channel) { return P("Listening · ch " + channel, "Đang nghe · kênh " + channel); }
        public static string PillConnected(int peers) { return P("Connected · " + peers + (peers == 1 ? " peer" : " peers"), "Đã kết nối · " + peers + " máy"); }
        public static string PillIdle { get { return P("Idle · not listening", "Rảnh · chưa lắng nghe"); } }
        public static string NoMacToCopy
        {
            get { return P("No MAC address to copy yet. Turn Bluetooth on, then click Listen.", "Chưa có địa chỉ MAC để sao chép. Hãy bật Bluetooth rồi nhấn Lắng nghe."); }
        }
        public static string CopiedMac(string value) { return P("Copied " + value + " to the clipboard.", "Đã sao chép " + value + " vào bộ nhớ tạm."); }
        public static string CopyMacFailed(string message) { return P("Could not copy the MAC address: " + message, "Không thể sao chép địa chỉ MAC: " + message); }

        // ---------------------------------------------------------------- listen / scan / connect / pair
        public static string ListeningAuto(int channel)
        {
            return P("Listening on RFCOMM channel " + channel + ". Auto-listen is on - the other PC can connect now.",
                     "Đang lắng nghe trên kênh RFCOMM " + channel + ". Tự động lắng nghe đang bật - máy kia có thể kết nối ngay.");
        }
        public static string AutoListenFailed(string message)
        {
            return P("Auto-listen failed: " + message + " Turn Bluetooth on, then click Listen.",
                     "Tự động lắng nghe thất bại: " + message + " Hãy bật Bluetooth rồi nhấn Lắng nghe.");
        }
        public static string BluetoothError(string message) { return P("Bluetooth error: " + message, "Lỗi Bluetooth: " + message); }
        public static string ReadingDevices { get { return P("Scanning for Bluetooth devices...", "Đang quét thiết bị Bluetooth..."); } }
        public static string NoKnownDevices
        {
            get { return P("No Bluetooth devices found. Turn Bluetooth on, make the other PC discoverable, then scan again.", "Không tìm thấy thiết bị Bluetooth nào. Hãy bật Bluetooth, bật cho phép tìm thấy trên máy kia rồi quét lại."); }
        }
        public static string ScanComplete(int count) { return P("Scan complete: " + count + " device(s) found.", "Quét xong: tìm thấy " + count + " thiết bị."); }
        public static string ScanFailed(string message) { return P("Scan failed: " + message, "Quét thất bại: " + message); }
        public static string SelectDeviceFirst { get { return P("Select a Bluetooth device first.", "Hãy chọn một thiết bị Bluetooth trước."); } }
        public static string ConnectingTo(string name, string address) { return P("Connecting to " + name + " (" + address + ")...", "Đang kết nối tới " + name + " (" + address + ")..."); }
        public static string ConnectedToShort(string name) { return P("Connected to " + name + ".", "Đã kết nối tới " + name + "."); }
        public static string PairFromAppHint
        {
            get { return P(" Use \"Pair Selected\" to pair without leaving the app.", " Hãy dùng nút \"Ghép đôi\" để ghép đôi ngay trong ứng dụng."); }
        }
        public static string ConnectFailed(string message) { return P("Connect failed: " + message, "Kết nối thất bại: " + message); }
        public static string SelectDeviceThenPair { get { return P("Select a Bluetooth device first, then press Pair.", "Hãy chọn một thiết bị Bluetooth trước rồi nhấn Ghép đôi."); } }
        public static string PairingWith(string name) { return P("Pairing with " + name + ". Confirm the code on both PCs if asked...", "Đang ghép đôi với " + name + ". Hãy xác nhận mã trên cả hai máy nếu được hỏi..."); }
        public static string PairingFailed(string message) { return P("Pairing failed: " + message, "Ghép đôi thất bại: " + message); }
        public static string PairingSuccess(string address)
        {
            return P("Paired with " + address + ". Windows may also show a confirmation code on the other PC.",
                     "Đã ghép đôi với " + address + ". Windows có thể cũng hiển thị mã xác nhận trên máy kia.");
        }
        public static string PairingCancelled { get { return P("Pairing was cancelled.", "Đã huỷ ghép đôi."); } }
        public static string PairingFailedDetail(string detail)
        {
            return P("Pairing failed (" + detail + "). Make sure the other PC has Bluetooth on, is nearby and is discoverable, then try again.",
                     "Ghép đôi thất bại (" + detail + "). Hãy kiểm tra máy kia đã bật Bluetooth, ở gần và đang cho phép tìm thấy, rồi thử lại.");
        }
        public static string ErrorDetail(string code) { return P("error " + code, "mã lỗi " + code); }

        // ---------------------------------------------------------------- demo peer
        public static string DemoPeerName { get { return P("Demo Peer", "Máy Demo"); } }
        public static string DemoPeerAddedStatus
        {
            get { return P("Demo peer added. It runs inside this window; no Bluetooth hardware is used.", "Đã thêm máy Demo. Máy này chạy ngay trong cửa sổ, không cần phần cứng Bluetooth."); }
        }
        public static string DemoPeerRemovedReason { get { return P("Demo peer removed.", "Đã xoá máy Demo."); } }
        public static string DemoPeerError(string message) { return P("Demo peer error: " + message, "Lỗi máy Demo: " + message); }
        public static string DemoEcho(string text) { return P("Demo echo: " + text, "Demo nhại lại: " + text); }
        public static string DemoReply(string text) { return P("Demo reply: " + text, "Demo trả lời: " + text); }
        public static string DemoFileAck(string fileName, string size)
        {
            return P("Demo peer received file \"" + fileName + "\" (" + size + ").",
                     "Máy Demo đã nhận tệp \"" + fileName + "\" (" + size + ").");
        }

        // ---------------------------------------------------------------- join by MAC / auto-join
        public static string JoinRoomTitle { get { return P("Join room by MAC", "Kết nối bằng địa chỉ MAC"); } }
        public static string JoinRoomPrompt { get { return P("Peer Bluetooth MAC address (e.g. AA:BB:CC:DD:EE:FF):", "Địa chỉ MAC Bluetooth của máy kia (ví dụ AA:BB:CC:DD:EE:FF):"); } }
        public static string MacPlaceholder { get { return "AA:BB:CC:DD:EE:FF"; } }
        public static string CancelButton { get { return P("Cancel", "Hủy"); } }
        public static string InvalidMacMessage
        {
            get { return P("That is not a valid Bluetooth MAC address. Use 12 hex digits, for example AA:BB:CC:DD:EE:FF.", "Địa chỉ MAC Bluetooth không hợp lệ. Hãy nhập 12 chữ số hex, ví dụ AA:BB:CC:DD:EE:FF."); }
        }
        public static string InvalidMacTitle { get { return P("Invalid MAC", "MAC không hợp lệ"); } }
        public static string Joining(string address) { return P("Joining " + address + "...", "Đang kết nối tới " + address + "..."); }
        public static string JoinFailed(string message) { return P("Join failed: " + message, "Kết nối thất bại: " + message); }
        public static string AutoJoinStopPending { get { return P("Auto-join will stop after the current step.", "Tự kết nối sẽ dừng sau bước hiện tại."); } }
        public static string AlreadyConnected { get { return P("Already connected to a peer.", "Đã kết nối với một máy khác."); } }
        public static string AutoJoinScanning { get { return P("Auto-join: scanning for devices...", "Tự kết nối: đang quét thiết bị..."); } }
        public static string AutoJoinNoCandidates { get { return P("Auto-join: no candidate devices found.", "Tự kết nối: không tìm thấy thiết bị phù hợp."); } }
        public static string AutoJoinTrying(string name, string address) { return P("Auto-join: trying " + name + " (" + address + ")...", "Tự kết nối: đang thử " + name + " (" + address + ")..."); }
        public static string AutoJoinConnected { get { return P("Auto-join connected.", "Tự kết nối đã thành công."); } }
        public static string AutoJoinNoAnswer { get { return P("Auto-join finished: no chat peer answered.", "Tự kết nối xong: không có máy nào phản hồi."); } }
        public static string AutoJoinFailed(string message) { return P("Auto-join failed: " + message, "Tự kết nối thất bại: " + message); }

        // ---------------------------------------------------------------- reconnect
        public static string ConnectionLost(string label) { return P("Connection lost to " + label + ". Reconnecting automatically...", "Mất kết nối với " + label + ". Đang tự động kết nối lại..."); }
        public static string ReconnectPeerLimit(string label, int limit) { return P("Cannot reconnect to " + label + ": peer limit (" + limit + ") reached.", "Không thể kết nối lại tới " + label + ": đã đạt giới hạn " + limit + " máy."); }
        public static string Reconnecting(string label, int attempt, int total) { return P("Reconnecting to " + label + " - attempt " + attempt + "/" + total + "...", "Đang kết nối lại tới " + label + " - lần thử " + attempt + "/" + total + "..."); }
        public static string Reconnected(string label) { return P("Reconnected to " + label + ".", "Đã kết nối lại tới " + label + "."); }
        public static string ReconnectFailed(string label, string message)
        {
            return P("Could not reconnect to " + label + ": " + message + " Use Connect or Join by MAC to try again.",
                     "Không thể kết nối lại tới " + label + ": " + message + " Hãy dùng Kết nối hoặc Kết nối bằng MAC để thử lại.");
        }
        public static string ReconnectStopped(string name, string message) { return P("Auto-reconnect stopped for " + name + ": " + message, "Đã dừng tự động kết nối lại cho " + name + ": " + message); }

        // ---------------------------------------------------------------- nickname & files
        public static string NicknameSet(string clean) { return P("Nickname set to \"" + clean + "\".", "Đã đặt biệt danh thành \"" + clean + "\"."); }
        public static string DropOneFileAtATime(int megabytes) { return P("Drop one file at a time (the limit is " + megabytes + " MB).", "Mỗi lần chỉ kéo thả một tệp (giới hạn " + megabytes + " MB)."); }
        public static string FoldersNotAllowed { get { return P("Folders cannot be sent. Drop a single file instead.", "Không thể gửi thư mục. Hãy kéo thả một tệp."); } }
        public static string FileUnreadable(string message) { return P("That file cannot be read: " + message, "Không thể đọc tệp này: " + message); }
        public static string SelectedFileMissing { get { return P("The selected file no longer exists.", "Tệp đã chọn không còn tồn tại."); } }
        public static string EmptyFilesNotAllowed { get { return P("Empty files cannot be sent.", "Không thể gửi tệp rỗng."); } }
        public static string FileTooLargeForAttach(int megabytes) { return P("The file is larger than the " + megabytes + " MB limit.", "Tệp lớn hơn giới hạn " + megabytes + " MB."); }
        public static string AttachedFile(string name, string size) { return P("Attached \"" + name + "\" (" + size + "). Click Send File to transfer it.", "Đã đính kèm \"" + name + "\" (" + size + "). Nhấn Gửi tệp để chuyển."); }
        public static string CannotAttachFileTitle { get { return P("Cannot attach file", "Không thể đính kèm tệp"); } }
        public static string SelectFileDialogTitle { get { return P("Select a small file to send", "Chọn tệp nhỏ để gửi"); } }
        public static string AllFilesFilter { get { return P("All files (*.*)|*.*", "Tất cả tệp (*.*)|*.*"); } }
        public static string RetryOriginalMissing
        {
            get { return P("The original file is no longer on disk, so it cannot be retried. Attach it again.", "Tệp gốc không còn trên ổ đĩa nên không thể thử lại. Hãy đính kèm lại."); }
        }
        public static string TransferInProgress { get { return P("A file transfer is already in progress. Wait for it to finish.", "Đang có một tệp được truyền. Hãy đợi hoàn tất."); } }
        public static string AttachedFileMissing { get { return P("The attached file no longer exists on disk.", "Tệp đã đính kèm không còn trên ổ đĩa."); } }
        public static string PeerNoLongerConnected { get { return P("That peer is no longer connected.", "Máy kia không còn kết nối."); } }
        public static string Transferring(string name) { return P("Transferring \"" + name + "\"...", "Đang truyền \"" + name + "\"..."); }
        public static string TransferFinished(string name) { return P("File transfer finished: " + name + ".", "Đã truyền xong tệp: " + name + "."); }
        public static string TransferFailed(string message)
        {
            return P("File transfer failed: " + message + " You can click Retry on the file card or Send File again.",
                     "Truyền tệp thất bại: " + message + " Bạn có thể nhấn Thử lại trên thẻ tệp hoặc nhấn Gửi tệp lần nữa.");
        }

        // ---------------------------------------------------------------- chat server
        public static string PeerLimitReached(int limit) { return P("Peer limit (" + limit + ") reached.", "Đã đạt giới hạn " + limit + " máy."); }
        public static string ListenerOpenFailed(string channels, string error)
        {
            return P("Could not open an RFCOMM listener on channels " + channels + ". Make sure Bluetooth is turned on. Last error: " + error,
                     "Không thể mở kênh lắng nghe RFCOMM " + channels + ". Hãy kiểm tra Bluetooth đã bật. Lỗi cuối: " + error);
        }
        public static string ListeningStatus(int channel)
        {
            return P("Listening on RFCOMM channel " + channel + ". Ask the other PC to connect now.",
                     "Đang lắng nghe trên kênh RFCOMM " + channel + ". Máy kia có thể kết nối ngay.");
        }
        public static string StoppedListening { get { return P("Stopped listening.", "Đã dừng lắng nghe."); } }
        public static string AcceptFailed(string message) { return P("Accept failed: " + message, "Không thể nhận kết nối: " + message); }
        public static string RejectedPeerLimit(int limit) { return P("Rejected incoming connection: peer limit (" + limit + ") reached.", "Đã từ chối kết nối đến: đã đạt giới hạn " + limit + " máy."); }
        public static string IncomingFailed(string message) { return P("Incoming connection failed: " + message, "Kết nối đến thất bại: " + message); }
        public static string NoAdapter
        {
            get { return P("No Bluetooth adapter is available. Turn Bluetooth on (or plug in an adapter), then try again.", "Không có bộ điều hợp Bluetooth. Hãy bật Bluetooth (hoặc cắm bộ điều hợp) rồi thử lại."); }
        }
        public static string AlreadyConnectedTo(string address) { return P("Already connected to " + address + ".", "Đã kết nối tới " + address + "."); }
        public static string OwnAdapterMessage
        {
            get
            {
                return P("That is this PC's own Bluetooth adapter. A radio cannot connect to itself - use two devices, or \"Add Demo Peer\" for a single-PC test.",
                         "Đó là địa chỉ Bluetooth của chính máy này. Một máy không thể tự kết nối với chính nó - hãy dùng hai máy, hoặc \"Thêm máy Demo\" để thử trên một máy.");
            }
        }
        public static string DisconnectedDefault { get { return P("Disconnected.", "Đã ngắt kết nối."); } }
        public static string ReplacedByNewer { get { return P("Replaced by a newer connection from the same device.", "Đã được thay bằng kết nối mới hơn từ cùng thiết bị."); } }
        public static string PeerConnectedStatus(string name, string address) { return P("Peer connected: " + name + " (" + address + ").", "Đã kết nối máy: " + name + " (" + address + ")."); }
        public static string HandshakeFailed(string message) { return P("Handshake failed: " + message, "Bắt tay thất bại: " + message); }
        public static string ReasonConnectionClosed { get { return P("Connection closed.", "Kết nối đã đóng."); } }
        public static string ReasonRemoteClosed { get { return P("Remote peer closed the connection.", "Máy kia đã đóng kết nối."); } }
        public static string ReasonMalformed(string message) { return P("Malformed frame: " + message, "Gói tin không hợp lệ: " + message); }
        public static string ReasonCancelled { get { return P("Connection cancelled.", "Kết nối đã bị huỷ."); } }
        public static string ReasonLost(string message) { return P("Connection lost: " + message, "Mất kết nối: " + message); }
        public static string PeerDisconnectedStatus(string name, string address, string reason)
        {
            return P("Peer disconnected: " + name + " (" + address + ") - " + reason, "Đã ngắt kết nối máy: " + name + " (" + address + ") - " + reason);
        }
        public static string HeartbeatTimeout(int seconds)
        {
            return P("Heartbeat timeout (no traffic for " + seconds + "s).", "Hết thời gian chờ tín hiệu (không có dữ liệu trong " + seconds + " giây).");
        }
        public static string HeartbeatSendFailed(string message) { return P("Heartbeat send failed: " + message, "Gửi tín hiệu duy trì thất bại: " + message); }
        public static string ReasonShuttingDown { get { return P("Application is shutting down.", "Ứng dụng đang đóng."); } }
        public static string ReasonDisconnectedByYou { get { return P("Disconnected by you.", "Bạn đã ngắt kết nối."); } }

        // ---------------------------------------------------------------- router
        public static string LogIgnoredFrame(string type) { return P("Ignored unsupported frame: " + type, "Bỏ qua gói không hỗ trợ: " + type); }
        public static string LogPeerRenamed(string nick, string address) { return P("Peer is now known as \"" + nick + "\" (" + address + ").", "Máy kia đổi tên thành \"" + nick + "\" (" + address + ")."); }
        public static string LogNicknameFailed(string name, string message) { return P("Could not send nickname to " + name + ": " + message, "Không thể gửi biệt danh tới " + name + ": " + message); }
        public static string LogPublicSendFailed(string name, string message) { return P("Public send failed for " + name + ": " + message, "Gửi công khai tới " + name + " thất bại: " + message); }
        public static string LogFileSendFailed(string name, string message) { return P("File send to " + name + " failed: " + message, "Gửi tệp tới " + name + " thất bại: " + message); }
        public static string LogRelayFailed(string name, string message) { return P("Relay to " + name + " failed: " + message, "Chuyển tiếp tới " + name + " thất bại: " + message); }
        public static string LogRelayedFileFailed(string name, string message) { return P("Relayed file to " + name + " failed: " + message, "Chuyển tiếp tệp tới " + name + " thất bại: " + message); }
        public static string ErrFileNoMessageId { get { return P("FILE frame without a messageId.", "Gói FILE thiếu messageId."); } }
        public static string ErrFileInvalidSize { get { return P("FILE frame with an invalid file size.", "Gói FILE có kích thước tệp không hợp lệ."); } }
        public static string ErrInvalidFileSize { get { return P("Invalid file size in header.", "Kích thước tệp trong tiêu đề không hợp lệ."); } }
        public static string ErrFileShrank { get { return P("File shrank while it was being sent.", "Tệp bị thu nhỏ trong lúc đang gửi."); } }
        public static string ErrFrameLineBreak { get { return P("A frame header must not contain line breaks.", "Tiêu đề gói tin không được chứa ký tự xuống dòng."); } }
        public static string ErrMalformedMissingType { get { return P("Malformed frame: missing payloadType.", "Gói tin không hợp lệ: thiếu payloadType."); } }
        public static string ErrHeaderTooLong { get { return P("Frame header exceeds the maximum allowed length.", "Tiêu đề gói tin vượt quá độ dài cho phép."); } }
        public static string ErrClosedMidHeader { get { return P("Connection closed in the middle of a frame header.", "Kết nối đã đóng giữa chừng khi đang đọc tiêu đề gói tin."); } }
        public static string ErrClosedDuringFile { get { return P("Connection closed during file transfer.", "Kết nối đã đóng trong lúc truyền tệp."); } }
        public static string ErrClosedDiscarding { get { return P("Connection closed while discarding a payload.", "Kết nối đã đóng trong lúc bỏ qua dữ liệu."); } }
        public static string ErrLoopbackUnpaired { get { return P("Loopback stream is not paired.", "Luồng nội bộ chưa được ghép cặp."); } }
        public static string ErrNoUniqueFileName(string directory) { return P("Could not allocate a unique file name in " + directory, "Không thể tạo tên tệp duy nhất trong " + directory); }
        public static string ErrIncomingFileTooLarge(int megabytes) { return P("Incoming file exceeds the " + megabytes + " MB limit.", "Tệp nhận vào vượt quá giới hạn " + megabytes + " MB."); }
        public static string FileTransferFailedBubble(string message) { return P("File transfer failed: " + message, "Truyền tệp thất bại: " + message); }
        public static string IncomingFileText(string name, string size, string savedPath)
        {
            return P("sent file \"" + name + "\" (" + size + ") - saved to " + savedPath,
                     "đã gửi tệp \"" + name + "\" (" + size + ") - lưu tại " + savedPath);
        }
        public static string NoPeersLocalOnly { get { return P("No peers are connected. The message is only visible locally.", "Không có máy nào đang kết nối. Tin nhắn chỉ hiển thị trên máy này."); } }
        public static string MessageNotDelivered(string details) { return P("Message could not be delivered: " + details, "Không thể gửi tin nhắn: " + details); }
        public static string FileExceedsLimit(int megabytes) { return P("File exceeds the " + megabytes + " MB limit.", "Tệp vượt quá giới hạn " + megabytes + " MB."); }
        public static string NoPeers { get { return P("No peers are connected.", "Không có máy nào đang kết nối."); } }

        public static string NoOpponentAvailable { get { return P("No peers available", "Không có máy khả dụng"); } }
        public static string SendingFileBubble(string name, string size) { return P("Sending \"" + name + "\" (" + size + ")...", "Đang gửi \"" + name + "\" (" + size + ")..."); }
        public static string DeliveredToPeerCount(int peers) { return P("Delivered to " + peers + (peers == 1 ? " peer" : " peers"), "Đã gửi tới " + peers + " máy"); }
        public static string DeliveredToSome(int delivered, int total, string errors) { return P("Delivered to " + delivered + " of " + total + " peers; " + errors, "Đã gửi tới " + delivered + "/" + total + " máy; " + errors); }
        public static string FileNotDeliveredToAny { get { return P("File could not be delivered to any peer.", "Không thể gửi tệp tới bất kỳ máy nào."); } }
        public static string DeliveredTo(string name) { return P("Delivered to " + name, "Đã gửi tới " + name); }
        public static string FileSendFailedBubble(string message) { return P("File send failed: " + message, "Gửi tệp thất bại: " + message); }

        // ---------------------------------------------------------------- discovery & transport
        public static string DeviceListUnavailable
        {
            get { return P("Windows does not expose the Bluetooth device list on this machine. Turn Bluetooth on, pair the other PC in Settings, then try again.", "Windows không cung cấp danh sách thiết bị Bluetooth trên máy này. Hãy bật Bluetooth, ghép đôi máy kia trong Cài đặt rồi thử lại."); }
        }
        public static string AdapterNoLocalAddress { get { return P("the adapter did not report a local address", "bộ điều hợp không báo địa chỉ cục bộ"); } }
        public static string NoChatHostAnswered(string address, string channels, string failures)
        {
            return P("No chat host answered on " + address + ". Tried RFCOMM channels " + channels + ". Make sure the other PC pressed Listen and the two PCs are paired. (" + failures + ")",
                     "Không có máy nào trả lời tại " + address + ". Đã thử các kênh RFCOMM " + channels + ". Hãy chắc chắn máy kia đã nhấn Lắng nghe và hai máy đã ghép đôi. (" + failures + ")");
        }
        public static string NoAnswerWithin(int milliseconds) { return P("no answer within " + milliseconds + " ms", "không phản hồi trong " + milliseconds + " ms"); }

        // ---------------------------------------------------------------- games
        public static string GameWindowTitle { get { return P("Games", "Trò chơi"); } }
        public static string GameSubtitle { get { return P("Play over Bluetooth or against the Demo Peer.", "Chơi qua Bluetooth hoặc với máy Demo."); } }
        public static string GameBoardPlaceholder { get { return P("Pick a game and an opponent,\nthen press Invite.", "Chọn trò chơi và đối thủ,\nrồi nhấn Mời."); } }
        public static string GameName(GameKind kind)
        {
            switch (kind)
            {
                case GameKind.Chess: return P("Chess", "Cờ vua");
                case GameKind.Caro: return P("Caro", "Caro");
                case GameKind.Sabotage: return "Sabotage";
                default: return P("Tag (Chase)", "Đuổi bắt");
            }
        }
        public static string GameLobbyHint(GameKind kind)
        {
            switch (kind)
            {
                case GameKind.Chess:
                    return P("Chess: the host plays White and moves first. Pawns auto-promote to queens.",
                             "Cờ vua: chủ ván cầm Trắng và đi trước. Tốt phong cấp tự động thành Hậu.");
                case GameKind.Caro:
                    return P("Caro: the host plays X and moves first. Get five in a row to win.",
                             "Caro: chủ ván cầm X và đi trước. Ai có năm quân liên tiếp trước sẽ thắng.");
                case GameKind.Sabotage:
                    return P("Sabotage: 3–6 players, one saboteur. Invite players, then start the game.",
                             "Sabotage: 3–6 người, một kẻ phá hoại. Mời người chơi rồi bắt đầu.");
                default:
                    return P("Tag: the host is the chaser, the guest runs. The runner wins after surviving 15 moves.",
                             "Đuổi bắt: chủ ván là quân đuổi, khách là người chạy. Người chạy thắng nếu trụ được 15 lượt.");
            }
        }
        public static string GameOpponentLabel { get { return P("Opponent", "Đối thủ"); } }
        public static string ChessDifficultyLabel { get { return P("Chess difficulty", "Độ khó cờ vua"); } }
        public static string ChessDifficultyName(int level)
        {
            switch (Math.Max(GameBot.MinChessDifficulty, Math.Min(GameBot.MaxChessDifficulty, level)))
            {
                case 0: return P("Very easy", "Rất dễ");
                case 1: return P("Easy", "Dễ");
                case 2: return P("Normal", "Thường");
                case 3: return P("Hard", "Khó");
                default: return P("Boss", "Trùm");
            }
        }
        public static string GameInviteButton { get { return P("Invite to play", "Mời chơi"); } }
        public static string GameWaitingButton { get { return P("Waiting…", "Đang chờ…"); } }
        public static string GameResignButton { get { return P("Resign", "Xin thua"); } }
        public static string GameRematchButton { get { return P("Rematch", "Chơi lại"); } }
        public static string GameNoCompatiblePeers { get { return P("No compatible peer is online. Connect a PC on v1.5 or newer, or add the Demo Peer.", "Chưa có máy nào chơi được. Hãy kết nối máy chạy bản 1.5 trở lên hoặc thêm máy Demo."); } }
        public static string GameSelectPeer { get { return P("Select an opponent first.", "Hãy chọn đối thủ trước."); } }
        public static string GamePeerUnsupported { get { return P("This peer needs v1.5 or newer to play games.", "Máy này cần bản 1.5 trở lên để chơi trò chơi."); } }
        public static string GameSendFailed(string message) { return P("Could not send the game move: " + message, "Không gửi được nước đi: " + message); }
        public static string GameInvalidPayload { get { return P("The game message is invalid or too long.", "Gói trò chơi không hợp lệ hoặc quá dài."); } }
        public static string GameInviteTitle { get { return P("Game invite", "Lời mời chơi"); } }
        public static string GameInvitePrompt(string from, string game) { return P(from + " invites you to play " + game + ".\n\nAccept?", from + " mời bạn chơi " + game + ".\n\nĐồng ý không?"); }
        public static string GameInvitedStatus(string name) { return P("Waiting for " + name + " to accept…", "Đang chờ " + name + " đồng ý…"); }
        public static string GameDeclined(string name) { return P(name + " declined the invite.", name + " đã từ chối lời mời."); }
        public static string GameInviteCancelled(string name) { return P(name + " cancelled the invite.", name + " đã huỷ lời mời."); }
        public static string GameInviteBusyNote { get { return P("busy", "bận"); } }
        public static string GameRematchRequested(string name) { return P("Rematch requested — waiting for " + name + "…", "Đã gửi yêu cầu chơi lại — đang chờ " + name + "…"); }
        public static string GameRematchNeedsPeer { get { return P("The opponent is no longer connected.", "Đối thủ không còn kết nối."); } }
        public static string GameResignConfirmTitle { get { return P("Resign", "Xin thua"); } }
        public static string GameResignConfirm { get { return P("Resign this game?", "Bạn có chắc muốn xin thua không?"); } }

        // turn indicators
        public static string GameYourTurnChess { get { return P("Your turn — you play White.", "Lượt của bạn — bạn cầm Trắng."); } }
        public static string GameOtherTurnChess(string name) { return P(name + " is thinking (Black)…", name + " đang suy nghĩ (Đen)…"); }
        public static string GameYourTurnCaro { get { return P("Your turn — place X.", "Lượt của bạn — đặt X."); } }
        public static string GameOtherTurnCaro(string name) { return P(name + " is thinking — placing O…", name + " đang suy nghĩ — đặt O…"); }
        public static string GameYourTurnTagIt { get { return P("Your turn — move the chaser.", "Lượt của bạn — di chuyển quân đuổi."); } }
        public static string GameYourTurnTagRunner(int movesLeft) { return P("Your turn — run! Survive " + movesLeft + " more " + (movesLeft == 1 ? "move" : "moves") + ".", "Lượt của bạn — hãy chạy! Còn " + movesLeft + " lượt để trụ lại."); }
        public static string GameOtherTurnTag(string name, string role) { return P(name + " is moving (" + role + ")…", name + " đang di chuyển (" + role + ")…"); }
        public static string GameRoleIt { get { return P("chaser", "quân đuổi"); } }
        public static string GameRoleRunner { get { return P("runner", "người chạy"); } }
        public static string GameCheckSuffix { get { return P(" — check!", " — chiếu tướng!"); } }
        public static string GamePreMoveHint { get { return P(" · pre-move: pick a piece", " · đi trước: chọn quân"); } }
        public static string GamePreMovePicking { get { return P("Pre-move: choose a destination (Esc or right-click cancels)", "Đi trước: chọn ô đến (Esc hoặc chuột phải để huỷ)"); } }
        public static string GamePreMoveQueued(string move, string opponent)
        {
            return P("Pre-move " + move + " — waiting for " + opponent + "… (Esc or right-click cancels)",
                     "Đi trước " + move + " — chờ " + opponent + "… (Esc hoặc chuột phải để huỷ)");
        }
        public static string GamePreMoveCancelled { get { return P("Pre-move cancelled — that move is not legal after the opponent's move.", "Đã huỷ đi trước — nước đi không hợp lệ sau nước của đối thủ."); } }

        // results
        public static string GameResultCheckmate(bool youWin, string opponent)
        {
            return youWin
                ? P("Checkmate — you win!", "Chiếu hết — bạn thắng!")
                : P("Checkmate — " + opponent + " wins.", "Chiếu hết — " + opponent + " thắng.");
        }
        public static string GameResultStalemate { get { return P("Draw by stalemate.", "Hòa cờ do hết nước đi."); } }
        public static string GameResultInsufficient { get { return P("Draw — not enough pieces to checkmate.", "Hòa cờ — không đủ quân để chiếu hết."); } }
        public static string GameResultCaro(bool youWin, string opponent)
        {
            return youWin
                ? P("Five in a row — you win!", "Năm quân liên tiếp — bạn thắng!")
                : P(opponent + " got five in a row — you lost.", opponent + " đã có năm quân liên tiếp — bạn thua.");
        }
        public static string GameResultCaroDraw { get { return P("Draw — the board is full.", "Hòa — bàn cờ đã đầy."); } }
        public static string GameResultTagCaught(bool youWin, string opponent)
        {
            return youWin
                ? P("You caught " + opponent + " — you win!", "Bạn đã bắt được " + opponent + " — bạn thắng!")
                : P(opponent + " caught you — you lost.", opponent + " đã bắt được bạn — bạn thua.");
        }
        public static string GameResultTagEscaped(bool youWin, string opponent)
        {
            return youWin
                ? P("You escaped " + opponent + " — you win!", "Bạn đã trốn thoát khỏi " + opponent + " — bạn thắng!")
                : P(opponent + " escaped — you lost.", opponent + " đã trốn thoát — bạn thua.");
        }
        public static string GameResultYouResigned { get { return P("You resigned.", "Bạn đã xin thua."); } }
        public static string GameResultOpponentResigned(string opponent) { return P(opponent + " resigned — you win!", opponent + " đã xin thua — bạn thắng!"); }
        public static string GameResultOpponentLeft(string opponent) { return P(opponent + " disconnected — you win!", opponent + " đã mất kết nối — bạn thắng!"); }

        // ---------------------------------------------------------------- sabotage
        public static string SabBoardPlaceholder
        {
            get
            {
                return P("Invite players to open a Sabotage lobby.\n\nSabotage needs 3–6 players. The Demo Peer fills the lobby with bots, so you can also play alone.",
                         "Mời người chơi để mở phòng chờ Sabotage.\n\nSabotage cần 3–6 người. Máy Demo sẽ thêm bot vào phòng để bạn có thể chơi một mình.");
            }
        }
        public static string SabStationName { get { return P("Kestrel Station", "Trạm Kestrel"); } }
        public static string SabTasksProgress(int done, int total) { return P("Tasks " + done + "/" + total, "Nhiệm vụ " + done + "/" + total); }
        public static string SabRoomName(int room)
        {
            switch (room)
            {
                case 0: return P("Bridge", "Cầu chỉ huy");
                case 1: return P("Reactor", "Lò phản ứng");
                case 2: return P("Medbay", "Y tế");
                case 3: return P("Cargo", "Kho hàng");
                case 4: return P("Hub", "Trung tâm");
                case 5: return P("Lab", "Phòng thí nghiệm");
                case 6: return P("Engine", "Động cơ");
                case 7: return P("Comms", "Liên lạc");
                default: return P("Armory", "Kho vũ khí");
            }
        }
        public static string SabYourRoomTag { get { return P("You are here", "Bạn đang ở đây"); } }

        public static string SabLobbyTitle { get { return P("Sabotage lobby", "Phòng chờ Sabotage"); } }
        public static string SabLobbySubtitle { get { return P("3–6 players. One of you is the saboteur.", "3–6 người chơi. Một người là kẻ phá hoại."); } }
        public static string SabLobbyHint(int missing)
        {
            return missing <= 1
                ? P("Invite 1 more player to start.", "Mời thêm 1 người để bắt đầu.")
                : P("Invite " + missing + " more players to start.", "Mời thêm " + missing + " người để bắt đầu.");
        }
        public static string SabLobbyReadyHint { get { return P("Ready. The host can start the game.", "Đã đủ người. Chủ phòng có thể bắt đầu."); } }
        public static string SabHostTag { get { return P("Host", "Chủ phòng"); } }
        public static string SabYouTag { get { return P("You", "Bạn"); } }
        public static string SabBotTag { get { return P("Bot", "Máy"); } }
        public static string SabOpenSlot { get { return P("Open slot", "Chỗ trống"); } }

        public static string SabMeetingEmergencyTitle { get { return P("Emergency Meeting", "Họp khẩn cấp"); } }
        public static string SabMeetingBodyTitle { get { return P("Reported Body", "Báo cáo thi thể"); } }
        public static string SabMeetingCalled(string caller) { return P(caller + " called an emergency meeting.", caller + " đã gọi cuộc họp khẩn cấp."); }
        public static string SabMeetingReported(string caller, string victim)
        {
            return P(caller + " reported the body of " + victim + ".", caller + " đã báo cáo thi thể của " + victim + ".");
        }
        public static string SabMeetingTime(int seconds)
        {
            seconds = Math.Max(0, seconds);
            return "0:" + seconds.ToString("00");
        }
        public static string SabDeadTag { get { return P("Dead", "Đã chết"); } }
        public static string SabVotedTag { get { return P("Voted", "Đã bỏ phiếu"); } }
        public static string SabVoteHint { get { return P("Click a player or Skip to vote.", "Nhấn vào một người chơi hoặc Bỏ qua để bỏ phiếu."); } }
        public static string SabVoteRecorded { get { return P("Vote recorded. You can change it until voting ends.", "Đã ghi phiếu. Bạn có thể đổi phiếu trước khi hết giờ."); } }
        public static string SabGhostNoVote { get { return P("Ghosts cannot vote. Waiting for the others…", "Hồn ma không thể bỏ phiếu. Đang chờ những người khác…"); } }
        public static string SabSkipVote { get { return P("Skip vote", "Bỏ qua"); } }

        public static string SabWinnerCrew { get { return P("CREW WINS", "PHI HÀNH ĐOÀN THẮNG"); } }
        public static string SabWinnerSaboteur { get { return P("SABOTEUR WINS", "KẺ PHÁ HOẠI THẮNG"); } }
        public static string SabMatchClosed { get { return P("MATCH ENDED", "VÁN ĐẤU KẾT THÚC"); } }
        public static string SabEndReason(string reason)
        {
            switch (reason)
            {
                case "tasks": return P("All tasks were completed.", "Đã hoàn thành tất cả nhiệm vụ.");
                case "ejected": return P("The saboteur was ejected.", "Kẻ phá hoại đã bị loại.");
                case "parity": return P("The saboteur now matches the crew.", "Kẻ phá hoại đã ngang bằng phi hành đoàn.");
                case "saboteur-left": return P("The saboteur left the game.", "Kẻ phá hoại đã rời ván.");
                case "host-left": return P("The host ended the match.", "Chủ phòng đã kết thúc ván.");
                default: return P("The match was closed.", "Ván đấu đã đóng.");
            }
        }
        public static string SabYouWon { get { return P("You win.", "Bạn thắng."); } }
        public static string SabYouLost { get { return P("You lose.", "Bạn thua."); } }
        public static string SabYouWere(string role) { return P("You were " + role + ".", "Bạn là " + role + "."); }
        public static string SabYouAre(string role) { return P("You are " + role, "Bạn là " + role); }
        public static string SabRoleCrew { get { return P("Crew", "Phi hành đoàn"); } }
        public static string SabRoleSaboteur { get { return P("Saboteur", "Kẻ phá hoại"); } }

        public static string SabTaskTitle(int taskId) { return P("Task: " + SabTaskName(taskId), "Nhiệm vụ: " + SabTaskName(taskId)); }
        public static string SabTaskName(int taskId)
        {
            switch (taskId)
            {
                case 0: return P("Wiring", "Đấu dây");
                case 1: return P("Fuel", "Nạp nhiên liệu");
                case 2: return P("Samples", "Mẫu bệnh phẩm");
                case 3: return P("Course", "Lập lộ trình");
                case 4: return P("Comms", "Sửa liên lạc");
                default: return P("Crates", "Kiểm kê hàng");
            }
        }
        public static string SabTaskInstruction { get { return P("Click the lights in the order shown above.", "Nhấn các đèn theo đúng thứ tự hiển thị ở trên."); } }
        public static string SabTaskWrong { get { return P("Wrong order. Starting over.", "Sai thứ tự. Làm lại từ đầu."); } }
        public static string SabCancel { get { return P("Cancel", "Huỷ"); } }

        public static string SabStartButton { get { return P("Start game", "Bắt đầu"); } }
        public static string SabNewRoundButton { get { return P("New round", "Ván mới"); } }
        public static string SabLeaveButton { get { return P("Leave game", "Rời ván"); } }
        public static string SabEndMatchButton { get { return P("End match", "Kết thúc ván"); } }
        public static string SabNoCompatiblePeers { get { return P("No Sabotage-capable peer is online. Connect a PC on v1.7 or newer, or add the Demo Peer.", "Chưa có máy chơi được Sabotage. Hãy kết nối máy chạy bản 1.7 trở lên hoặc thêm máy Demo."); } }
        public static string SabStatusSaboteurGhost { get { return P("Saboteur · You are out. Watch the crew finish or fail.", "Kẻ phá hoại · Bạn đã bị loại. Hãy xem phi hành đoàn hoàn thành hay thất bại."); } }
        public static string SabRematchRequested { get { return P("Asked the host for a new round…", "Đã xin chủ phòng mở ván mới…"); } }
        public static string SabCancelLobbyButton { get { return P("Cancel lobby", "Huỷ phòng chờ"); } }
        public static string SabInvitePlayerButton { get { return P("Invite player", "Mời người chơi"); } }
        public static string SabWaitingHost { get { return P("Waiting for the host…", "Đang chờ chủ phòng…"); } }
        public static string SabDoTaskButton { get { return P("Do task", "Làm nhiệm vụ"); } }
        public static string SabStrikeButton { get { return P("Strike", "Hạ gục"); } }
        public static string SabStrikeTargetButton(string name) { return P("Strike " + name, "Hạ gục " + name); }
        public static string SabReportButton { get { return P("Report", "Báo cáo"); } }
        public static string SabEmergencyButton { get { return P("Emergency", "Họp khẩn cấp"); } }

        public static string SabStatusLobbyHost(int count)
        {
            return _vietnamese
                ? "Phòng chờ: " + count + " người. Mời thêm hoặc bắt đầu."
                : "Lobby: " + count + (count == 1 ? " player" : " players") + ". Invite more or start the game.";
        }
        public static string SabStatusLobbyGuest { get { return P("Waiting for the host to start…", "Đang chờ chủ phòng bắt đầu…"); } }
        public static string SabStatusJoining { get { return P("Joining lobby…", "Đang vào phòng chờ…"); } }
        public static string SabStatusCrew(string taskName, string roomName)
        {
            return P("Crew · Next task: " + taskName + " in " + roomName + ".", "Phi hành đoàn · Nhiệm vụ tiếp theo: " + taskName + " tại " + roomName + ".");
        }
        public static string SabStatusCrewHere(string taskName)
        {
            return P("Crew · " + taskName + " can be done here. Press Do task.", "Phi hành đoàn · Có thể làm " + taskName + " tại đây. Nhấn Làm nhiệm vụ.");
        }
        public static string SabStatusCrewDone { get { return P("Crew · All your tasks are done. Stay safe.", "Phi hành đoàn · Bạn đã làm xong nhiệm vụ. Hãy cẩn thận."); } }
        public static string SabStatusSaboteurReady { get { return P("Saboteur · Strike is ready. Get a crewmate alone and press Strike.", "Kẻ phá hoại · Đã có thể hạ gục. Hãy ở riêng với phi hành đoàn và nhấn Hạ gục."); } }
        public static string SabStatusSaboteurTarget(string name) { return P("Saboteur · Target: " + name + ". Press Strike.", "Kẻ phá hoại · Mục tiêu: " + name + ". Nhấn Hạ gục."); }
        public static string SabStatusSaboteurWait(int seconds)
        {
            return P("Saboteur · Strike ready in " + seconds + "s. Blend in with the crew.", "Kẻ phá hoại · Hạ gục sẵn sàng sau " + seconds + " giây. Hãy trà trộn.");
        }
        public static string SabStatusGhost { get { return P("Ghost · Keep finishing your tasks to help the crew.", "Hồn ma · Tiếp tục làm nhiệm vụ để giúp phi hành đoàn."); } }
        public static string SabStatusBody { get { return P("There is a body in this room. Press Report.", "Có thi thể trong phòng này. Nhấn Báo cáo."); } }
        public static string SabStatusMeeting(int seconds)
        {
            return P("Meeting · Discuss in chat, then vote. " + seconds + "s left.", "Cuộc họp · Thảo luận trong chat rồi bỏ phiếu. Còn " + seconds + " giây.");
        }
        public static string SabStatusMeetingGhost(int seconds)
        {
            return P("Meeting · Ghosts cannot vote. " + seconds + "s left.", "Cuộc họp · Hồn ma không được bỏ phiếu. Còn " + seconds + " giây.");
        }

        public static string SabNoticeStarted { get { return P("The game has started. Find your tasks and watch the others.", "Ván đấu bắt đầu. Hãy tìm nhiệm vụ và để ý những người khác."); } }
        public static string SabNoticeReported(string caller, string victim)
        {
            return P(caller + " reported the body of " + victim + ".", caller + " đã báo cáo thi thể của " + victim + ".");
        }
        public static string SabNoticeEmergency(string caller) { return P(caller + " called an emergency meeting.", caller + " đã gọi cuộc họp khẩn cấp."); }
        public static string SabNoticeEjected(string name, bool saboteur)
        {
            return saboteur
                ? P(name + " was ejected. They were the saboteur.", name + " đã bị loại. Đó là kẻ phá hoại.")
                : P(name + " was ejected. They were not the saboteur.", name + " đã bị loại. Họ không phải kẻ phá hoại.");
        }
        public static string SabNoticeTie { get { return P("The vote was tied. Nobody was ejected.", "Bỏ phiếu hoà. Không ai bị loại."); } }
        public static string SabNoticeLeft(string name) { return P(name + " left the game.", name + " đã rời ván."); }
        public static string SabNoticeLobbyJoined(string name) { return P(name + " joined the lobby.", name + " đã vào phòng chờ."); }
        public static string SabNoticeLobbyLeft(string name) { return P(name + " left the lobby.", name + " đã rời phòng chờ."); }
        public static string SabNoticeMorePlayers { get { return P("Sabotage needs at least 3 players.", "Sabotage cần ít nhất 3 người chơi."); } }
        public static string SabNoticeLobbyFull { get { return P("The lobby is full.", "Phòng chờ đã đầy."); } }
        public static string SabNoticeHostLeft { get { return P("The host left the game.", "Chủ phòng đã rời ván."); } }
        public static string SabNoticeHostClosed { get { return P("The host closed the match.", "Chủ phòng đã đóng ván."); } }
        public static string SabNoticeRematchRequested(string name)
        {
            return P(name + " wants a new round. Press New round when ready.", name + " muốn chơi ván mới. Nhấn Ván mới khi sẵn sàng.");
        }
        public static string SabLeaveConfirmTitle { get { return P("Leave game", "Rời ván"); } }
        public static string SabLeaveConfirm { get { return P("Leave this game?", "Rời khỏi ván này?"); } }
        public static string SabEndMatchConfirm { get { return P("End the match for everyone?", "Kết thúc ván đấu cho tất cả mọi người?"); } }
        public static string SabCancelInviteButton { get { return P("Cancel invite", "Huỷ lời mời"); } }
        public static string SabPeerUnsupported { get { return P("This peer needs v1.7 or newer for Sabotage.", "Máy này cần bản 1.7 trở lên để chơi Sabotage."); } }

        // ---------------------------------------------------------------- help dialog
        public static string HelpTitle { get { return P("How to connect two PCs", "Hướng dẫn kết nối hai máy"); } }
        public static string CloseButton { get { return P("Close", "Đóng"); } }
        public static string HelpBody
        {
            get
            {
                return P(
                    "1. Turn Bluetooth on for both PCs (Windows Settings → Bluetooth & devices).\n\n" +
                    "2. Pair the two PCs once: make the other PC discoverable (Windows Settings → Bluetooth & devices → Advanced), click \"Scan Devices\", select the other PC and click \"Pair Selected\" — or pair them in Windows Settings.\n\n" +
                    "3. On one PC click \"Listen\". On the other PC select the first PC and click \"Connect\", or use \"Join by MAC…\" with the other PC's MAC address (shown in the bar under the buttons).\n\n" +
                    "4. To try the app on a single PC, click \"Add Demo Peer\".\n\n" +
                    "5. Click \"Games\" to play Chess, Caro, Tag or Sabotage with a connected peer. Sabotage is a hidden-role game for 3–6 players; invite players into the lobby and the host starts the round. With the Demo Peer, Sabotage fills the lobby with bots so you can try it alone.\n\n" +
                    "6. Updates: on startup Bluetooth Chat checks GitHub Releases for a newer version, downloads it in the background and asks before restarting to install it. Click the version label (bottom right of the top bar) to check for updates at any time.\n\n" +
                    "Messages in \"Public Room\" reach every connected peer. Click a peer in \"Rooms & peers\" for a private chat.\n\n" +
                    "Tips: Enter sends a message, Shift+Enter adds a new line. Drag a file (up to 10 MB) onto the window to send it. Use the EN / VI button to switch between English and Tiếng Việt.",
                    "1. Bật Bluetooth trên cả hai máy (Cài đặt Windows → Bluetooth & thiết bị).\n\n" +
                    "2. Ghép đôi hai máy một lần: bật cho phép tìm thấy trên máy kia (Cài đặt Windows → Bluetooth & thiết bị → Nâng cao), nhấn \"Quét thiết bị\", chọn máy kia rồi nhấn \"Ghép đôi\" — hoặc ghép đôi trong Cài đặt Windows.\n\n" +
                    "3. Trên một máy nhấn \"Lắng nghe\". Trên máy còn lại chọn máy đầu và nhấn \"Kết nối\", hoặc dùng \"Kết nối bằng MAC…\" với địa chỉ MAC của máy kia (hiển thị trên thanh dưới các nút).\n\n" +
                    "4. Muốn dùng thử trên một máy, hãy nhấn \"Thêm máy Demo\".\n\n" +
                    "5. Nhấn \"Trò chơi\" để chơi Cờ vua, Caro, Đuổi bắt hoặc Sabotage với máy đang kết nối. Sabotage là trò chơi ẩn vai cho 3–6 người: mời người chơi vào phòng chờ rồi chủ phòng bắt đầu. Với máy Demo, Sabotage sẽ thêm bot vào phòng để bạn chơi thử một mình.\n\n" +
                    "6. Cập nhật: khi khởi động, Bluetooth Chat kiểm tra GitHub Releases để tìm bản mới, tải về ở nền và hỏi trước khi khởi động lại để cài đặt. Nhấn vào nhãn phiên bản (góc dưới bên phải thanh trên) để kiểm tra cập nhật bất cứ lúc nào.\n\n" +
                    "Tin nhắn trong \"Phòng chung\" đến mọi máy đang kết nối. Nhấn vào một máy trong \"Phòng & máy\" để trò chuyện riêng.\n\n" +
                    "Mẹo: Enter để gửi tin nhắn, Shift+Enter để xuống dòng. Kéo thả tệp (tối đa 10 MB) vào cửa sổ để gửi. Dùng nút EN / VI để chuyển giữa English và Tiếng Việt.");
            }
        }
    }
}
