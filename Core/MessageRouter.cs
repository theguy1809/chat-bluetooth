using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BluetoothChat
{
    /// <summary>
    /// Protocol semantics: handshake, nickname sync, dedup, room routing, relay and file IO.
    /// Transport lifecycle lives in ChatServer; this class never owns sockets.
    /// </summary>
    public sealed class MessageRouter
    {
        private readonly Func<string> _myId;
        private readonly Func<string> _nickname;
        private readonly Func<IReadOnlyList<PeerSession>> _peers;
        private readonly FileTransferService _files;
        private readonly DedupCache _dedup;
        private readonly Action<ChatMessage> _onMessage;
        private readonly Action<TransferProgress> _onProgress;
        private readonly Action<PeerSession> _onPeerUpdated;
        private readonly Action<string, PeerSession, bool> _onTyping;
        private readonly Action<PeerSession, string> _onGame;
        private readonly Action<string> _log;

        private readonly object _historyLock = new object();
        private readonly List<Frame> _publicHistory = new List<Frame>();

        public MessageRouter(Func<string> myId, Func<string> nickname,
                             Func<IReadOnlyList<PeerSession>> peers,
                             FileTransferService files, DedupCache dedup,
                             Action<ChatMessage> onMessage, Action<TransferProgress> onProgress,
                             Action<PeerSession> onPeerUpdated, Action<string, PeerSession, bool> onTyping,
                             Action<PeerSession, string> onGame, Action<string> log)
        {
            _myId = myId;
            _nickname = nickname;
            _peers = peers;
            _files = files;
            _dedup = dedup;
            _onMessage = onMessage;
            _onProgress = onProgress;
            _onPeerUpdated = onPeerUpdated;
            _onTyping = onTyping;
            _onGame = onGame;
            _log = log;
        }

        public static string SanitizeNickname(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "peer";
            var sb = new StringBuilder(value.Length);
            foreach (char c in value.Trim())
            {
                if (!char.IsControl(c)) sb.Append(c);
            }
            string clean = sb.ToString().Trim();
            if (clean.Length == 0) clean = "peer";
            return clean.Length > 32 ? clean.Substring(0, 32) : clean;
        }

        // ---------------------------------------------------------------- inbound

        public async Task HandleFrameAsync(PeerSession source, Frame frame, CancellationToken ct)
        {
            switch (frame.PayloadType)
            {
                case Protocol.TypePing:
                    await source.SendFrameAsync(Protocol.Pong(_myId(), _nickname()), ct).ConfigureAwait(false);
                    break;

                case Protocol.TypePong:
                    break;

                case Protocol.TypeHello:
                    ApplyPeerInfo(source, frame);
                    if (source.TryMarkHistorySent()) SendHistoryToAsync(source);
                    break;

                case Protocol.TypeNick:
                    ApplyPeerInfo(source, frame);
                    break;

                case Protocol.TypeHistory:
                    HandleHistoryFrame(source, frame);
                    break;

                case Protocol.TypeText:
                    HandleTextFrame(source, frame);
                    break;

                case Protocol.TypeFile:
                    await HandleFileFrameAsync(source, frame, ct).ConfigureAwait(false);
                    break;

                case Protocol.TypeTyping:
                    HandleTypingFrame(source, frame);
                    break;

                case Protocol.TypeGame:
                    HandleGameFrame(source, frame);
                    break;

                default:
                    _log(Loc.LogIgnoredFrame(frame.PayloadType));
                    break;
            }
        }

        private void ApplyPeerInfo(PeerSession source, Frame frame)
        {
            if (!string.IsNullOrWhiteSpace(frame.SenderId)) source.SetAnnouncedId(frame.SenderId);
            bool changed = false;
            if (!string.IsNullOrWhiteSpace(frame.Capabilities) && source.SetCapabilities(frame.Capabilities))
                changed = true;

            string nick = SanitizeNickname(frame.SenderNickname);
            if (source.SetNickname(nick))
            {
                _log(Loc.LogPeerRenamed(nick, source.AddressText));
                changed = true;
            }
            if (changed) _onPeerUpdated(source);
        }

        private void HandleGameFrame(PeerSession source, Frame frame)
        {
            if (string.IsNullOrWhiteSpace(frame.GameData) || frame.GameData.Length > 4096) return;
            if (!IsPrivateToMe(frame)) return;
            if (string.Equals(frame.SenderId, _myId(), StringComparison.OrdinalIgnoreCase)) return;
            if (_onGame != null) _onGame(source, frame.GameData);
        }

        private void HandleTypingFrame(PeerSession source, Frame frame)
        {
            if (string.Equals(frame.SenderId, _myId(), StringComparison.OrdinalIgnoreCase)) return;

            string channel;
            if (IsPublic(frame))
            {
                channel = Protocol.TargetPublic;
            }
            else if (IsPrivateToMe(frame))
            {
                channel = source.PeerId;
            }
            else
            {
                return;
            }

            bool typing = frame.IsTyping ?? string.Equals(frame.Text, "1", StringComparison.Ordinal);
            if (_onTyping != null) _onTyping(channel, source, typing);
        }

        private void HandleTextFrame(PeerSession source, Frame frame)
        {
            if (string.IsNullOrEmpty(frame.MessageId) || frame.Text == null) return;
            if (!_dedup.TryAdd(frame.MessageId)) return; // duplicate: drop, do not relay

            if (IsPublic(frame))
            {
                RememberPublic(frame);

                _onMessage(new ChatMessage
                {
                    ChannelKey = Protocol.TargetPublic,
                    Sender = DisplaySender(frame, source),
                    Text = frame.Text,
                    Kind = ChatMessageKind.Text,
                    TimestampLocal = FrameTime(frame)
                });

                RelayText(frame, source.PeerId);
            }
            else if (IsPrivateToMe(frame))
            {
                _onMessage(new ChatMessage
                {
                    ChannelKey = source.PeerId,
                    Sender = DisplaySender(frame, source),
                    Text = frame.Text,
                    Kind = ChatMessageKind.Text,
                    TimestampLocal = FrameTime(frame)
                });
            }
            // Private frames addressed elsewhere are silently dropped (never relayed).
        }

        private async Task HandleFileFrameAsync(PeerSession source, Frame frame, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(frame.MessageId))
                throw new InvalidDataException(Loc.ErrFileNoMessageId);
            if (frame.FileSize <= 0)
                throw new InvalidDataException(Loc.ErrFileInvalidSize);
            if (frame.FileSize > AppSettings.MaxFileBytes)
                throw new InvalidDataException(Loc.ErrIncomingFileTooLarge((int)(AppSettings.MaxFileBytes / (1024 * 1024))));

            bool isPublic = IsPublic(frame);
            bool forMe = isPublic || IsPrivateToMe(frame);
            bool firstTime = _dedup.TryAdd(frame.MessageId);

            if (!forMe || !firstTime)
            {
                // The bytes are still on the wire: consume them or the stream desynchronises.
                await FrameReader.DiscardAsync(source.Stream, frame.FileSize, ct).ConfigureAwait(false);
                return;
            }

            string channel = isPublic ? Protocol.TargetPublic : source.PeerId;
            string savedPath;

            try
            {
                savedPath = await _files.ReceiveFileAsync(source, frame, p =>
                {
                    p.ChannelKey = channel;
                    p.PeerId = source.PeerId;
                    p.Incoming = true;
                    if (_onProgress != null) _onProgress(p);
                }, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _onMessage(new ChatMessage
                {
                    ChannelKey = channel,
                    Sender = "System",
                    Text = Loc.FileTransferFailedBubble(ex.Message),
                    Kind = ChatMessageKind.Error,
                    TimestampLocal = DateTime.Now
                });
                throw;
            }

            _onMessage(new ChatMessage
            {
                ChannelKey = channel,
                Sender = DisplaySender(frame, source),
                Text = Loc.IncomingFileText(FileNames.Sanitize(frame.FileName), FileNames.FormatSize(frame.FileSize), savedPath),
                Kind = ChatMessageKind.File,
                TimestampLocal = FrameTime(frame),
                MessageId = frame.MessageId,
                IsOutgoing = false,
                FileName = Path.GetFileName(savedPath),
                FilePath = savedPath,
                FileSize = frame.FileSize,
                FileState = FileDeliveryState.Received
            });

            if (isPublic && AppSettings.RelayPublicFiles)
            {
                RelayFile(frame, savedPath, source.PeerId);
            }
        }

        // ---------------------------------------------------------------- history

        private void HandleHistoryFrame(PeerSession source, Frame frame)
        {
            if (string.IsNullOrEmpty(frame.MessageId) || frame.Text == null) return;
            if (!IsPublic(frame)) return;
            if (!_dedup.TryAdd(frame.MessageId)) return; // already have it from the live session

            _onMessage(new ChatMessage
            {
                ChannelKey = Protocol.TargetPublic,
                Sender = DisplaySender(frame, source),
                Text = frame.Text,
                Kind = ChatMessageKind.History,
                TimestampLocal = FrameTime(frame)
            });
            // History is never remembered again and never relayed.
        }

        private void RememberPublic(Frame frame)
        {
            var copy = new Frame
            {
                MessageId = frame.MessageId,
                PayloadType = Protocol.TypeText,
                Scope = Protocol.PublicScope,
                SenderId = frame.SenderId,
                SenderNickname = frame.SenderNickname,
                TargetId = Protocol.TargetPublic,
                TimestampUtc = frame.TimestampUtc,
                Text = frame.Text
            };

            lock (_historyLock)
            {
                _publicHistory.Add(copy);
                while (_publicHistory.Count > AppSettings.HistoryReplayCount)
                {
                    _publicHistory.RemoveAt(0);
                }
            }
        }

        private void SendHistoryToAsync(PeerSession peer)
        {
            List<Frame> snapshot;
            lock (_historyLock)
            {
                if (_publicHistory.Count == 0) return;
                snapshot = new List<Frame>(_publicHistory);
            }

            _ = SendHistoryCoreAsync(peer, snapshot);
        }

        private async Task SendHistoryCoreAsync(PeerSession peer, List<Frame> snapshot)
        {
            try
            {
                foreach (Frame original in snapshot)
                {
                    if (peer.IsClosed) return;

                    Frame history = Protocol.History(original.SenderId, original.SenderNickname,
                        original.MessageId, original.TimestampUtc, original.Text);

                    await peer.SendFrameAsync(history, CancellationToken.None).ConfigureAwait(false);
                }
            }
            catch
            {
                // Peer vanished mid-replay; the read loop will handle the disconnect.
            }
        }

        // ---------------------------------------------------------------- outbound

        public Task SendHelloAsync(PeerSession peer)
        {
            return peer.SendFrameAsync(Protocol.Hello(_myId(), _nickname()), CancellationToken.None);
        }

        public async Task BroadcastNicknameAsync()
        {
            Frame frame = Protocol.Nick(_myId(), _nickname());
            foreach (PeerSession peer in _peers())
            {
                try
                {
                    await peer.SendFrameAsync(frame, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _log(Loc.LogNicknameFailed(peer.Nickname, ex.Message));
                }
            }
        }

        public async Task SendTextAsync(string scope, string targetId, string text, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            bool isPublic = scope == Protocol.PublicScope;
            PeerSession targetPeer = null;
            if (!isPublic)
            {
                targetPeer = FindPeer(targetId);
                if (targetPeer == null) throw new InvalidOperationException(Loc.PeerNoLongerConnected);
            }

            string wireTarget = isPublic
                ? Protocol.TargetPublic
                : (targetPeer.AnnouncedId ?? targetPeer.PeerId);
            Frame frame = Protocol.Text(_myId(), _nickname(), scope, wireTarget, text.TrimEnd());
            _dedup.TryAdd(frame.MessageId);
            if (isPublic) RememberPublic(frame);

            _onMessage(new ChatMessage
            {
                ChannelKey = scope == Protocol.PublicScope ? Protocol.TargetPublic : targetId,
                Sender = _nickname(),
                Text = frame.Text,
                Kind = ChatMessageKind.Text,
                TimestampLocal = DateTime.Now,
                MessageId = frame.MessageId,
                IsOutgoing = true
            });

            if (scope == Protocol.PublicScope)
            {
                IReadOnlyList<PeerSession> peers = _peers();
                if (peers.Count == 0) throw new InvalidOperationException(Loc.NoPeersLocalOnly);

                var errors = new List<string>();
                foreach (PeerSession peer in peers)
                {
                    try
                    {
                        await peer.SendFrameAsync(frame, ct).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        errors.Add(peer.Nickname + ": " + ex.Message);
                        _log(Loc.LogPublicSendFailed(peer.Nickname, ex.Message));
                    }
                }

                if (errors.Count == peers.Count)
                    throw new IOException(Loc.MessageNotDelivered(string.Join("; ", errors)));
            }
            else
            {
                await targetPeer.SendFrameAsync(frame, ct).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Best-effort typing signal. Only peers that advertised the "typing" capability
        /// (1.4+) receive TYPING frames, so 1.3 peers never see an unknown frame type.
        /// </summary>
        public async Task SendTypingAsync(string scope, string targetId, bool isTyping, CancellationToken ct)
        {
            bool isPublic = string.Equals(scope, Protocol.PublicScope, StringComparison.OrdinalIgnoreCase);

            if (isPublic)
            {
                Frame frame = Protocol.Typing(_myId(), _nickname(), Protocol.PublicScope, Protocol.TargetPublic, isTyping);
                foreach (PeerSession peer in _peers())
                {
                    if (!peer.Supports(Protocol.CapTyping) || peer.IsClosed) continue;
                    try
                    {
                        await peer.SendFrameAsync(frame, ct).ConfigureAwait(false);
                    }
                    catch
                    {
                        // Typing is ephemeral; a real failure is handled by the read loop.
                    }
                }
                return;
            }

            PeerSession target = FindPeer(targetId);
            if (target == null || target.IsClosed || !target.Supports(Protocol.CapTyping)) return;

            Frame privateFrame = Protocol.Typing(_myId(), _nickname(), Protocol.PrivateScope,
                target.AnnouncedId ?? target.PeerId, isTyping);
            try
            {
                await target.SendFrameAsync(privateFrame, ct).ConfigureAwait(false);
            }
            catch
            {
                // Best effort only.
            }
        }

        public async Task SendGameAsync(string targetPeerId, string gameData, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(gameData) || gameData.Length > 4096)
                throw new InvalidOperationException(Loc.GameInvalidPayload);
            PeerSession target = FindPeer(targetPeerId);
            if (target == null || target.IsClosed)
                throw new InvalidOperationException(Loc.PeerNoLongerConnected);
            if (!target.Supports(Protocol.CapGames))
                throw new InvalidOperationException(Loc.GamePeerUnsupported);

            Frame frame = Protocol.Game(_myId(), _nickname(), target.AnnouncedId ?? target.PeerId, gameData);
            await target.SendFrameAsync(frame, ct).ConfigureAwait(false);
        }

        public async Task SendFileAsync(string scope, string targetId, string filePath,
                                        IProgress<TransferProgress> progress, CancellationToken ct)
        {
            bool isPublic = string.Equals(scope, Protocol.PublicScope, StringComparison.OrdinalIgnoreCase);
            string channel = isPublic ? Protocol.TargetPublic : targetId;
            bool cardEmitted = false;
            bool updateEmitted = false;
            Frame frame = null;

            try
            {
                var info = new FileInfo(filePath);
                if (!info.Exists) throw new FileNotFoundException(Loc.SelectedFileMissing, filePath);
                if (info.Length <= 0) throw new InvalidOperationException(Loc.EmptyFilesNotAllowed);
                if (info.Length > AppSettings.MaxFileBytes)
                    throw new InvalidOperationException(Loc.FileExceedsLimit((int)(AppSettings.MaxFileBytes / (1024 * 1024))));

                PeerSession targetPeer = null;
                IReadOnlyList<PeerSession> peers = null;
                if (isPublic)
                {
                    peers = _peers();
                    if (peers.Count == 0) throw new InvalidOperationException(Loc.NoPeers);
                }
                else
                {
                    targetPeer = FindPeer(targetId);
                    if (targetPeer == null) throw new InvalidOperationException(Loc.PeerNoLongerConnected);
                }

                string wireTarget = isPublic
                    ? Protocol.TargetPublic
                    : (targetPeer.AnnouncedId ?? targetPeer.PeerId);
                frame = Protocol.File(_myId(), _nickname(), scope, wireTarget, FileNames.Sanitize(info.Name), info.Length);
                _dedup.TryAdd(frame.MessageId);

                // One outgoing card is shown immediately; FileUpdate events below
                // change its state to Sent/Failed without adding more bubbles.
                cardEmitted = true;
                _onMessage(new ChatMessage
                {
                    ChannelKey = channel,
                    Sender = _nickname(),
                    Text = Loc.SendingFileBubble(frame.FileName, FileNames.FormatSize(info.Length)),
                    Kind = ChatMessageKind.File,
                    TimestampLocal = DateTime.Now,
                    MessageId = frame.MessageId,
                    IsOutgoing = true,
                    FileName = frame.FileName,
                    FilePath = filePath,
                    FileSize = info.Length,
                    FileState = FileDeliveryState.Sending
                });

                if (isPublic)
                {
                    long total = info.Length * peers.Count;
                    long offset = 0;
                    var errors = new List<string>();

                    foreach (PeerSession peer in peers)
                    {
                        long peerOffset = offset;
                        var adapter = new DelegateProgress<TransferProgress>(p =>
                        {
                            p.ChannelKey = channel;
                            p.PeerId = peer.PeerId;
                            p.Incoming = false;
                            p.BytesDone += peerOffset;
                            p.BytesTotal = total;
                            if (progress != null) progress.Report(p);
                        });

                        try
                        {
                            await _files.SendFileAsync(peer, filePath, frame, adapter, ct).ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            errors.Add(peer.Nickname + ": " + ex.Message);
                            _log(Loc.LogFileSendFailed(peer.Nickname, ex.Message));
                        }

                        offset += info.Length;
                    }

                    int delivered = peers.Count - errors.Count;
                    bool allFailed = delivered == 0;
                    string detail = allFailed
                        ? string.Join("; ", errors)
                        : errors.Count == 0
                            ? Loc.DeliveredToPeerCount(peers.Count)
                            : Loc.DeliveredToSome(delivered, peers.Count, string.Join("; ", errors));

                    updateEmitted = true;
                    _onMessage(new ChatMessage
                    {
                        ChannelKey = channel,
                        Sender = _nickname(),
                        Kind = ChatMessageKind.FileUpdate,
                        TimestampLocal = DateTime.Now,
                        MessageId = frame.MessageId,
                        IsOutgoing = true,
                        FileName = frame.FileName,
                        FilePath = filePath,
                        FileSize = info.Length,
                        FileState = allFailed ? FileDeliveryState.Failed : FileDeliveryState.Sent,
                        FileStateDetail = detail
                    });

                    if (allFailed) throw new IOException(Loc.FileNotDeliveredToAny);
                }
                else
                {
                    var adapter = new DelegateProgress<TransferProgress>(p =>
                    {
                        p.ChannelKey = channel;
                        p.PeerId = targetPeer.PeerId;
                        p.Incoming = false;
                        if (progress != null) progress.Report(p);
                    });

                    await _files.SendFileAsync(targetPeer, filePath, frame, adapter, ct).ConfigureAwait(false);

                    updateEmitted = true;
                    _onMessage(new ChatMessage
                    {
                        ChannelKey = channel,
                        Sender = _nickname(),
                        Kind = ChatMessageKind.FileUpdate,
                        TimestampLocal = DateTime.Now,
                        MessageId = frame.MessageId,
                        IsOutgoing = true,
                        FileName = frame.FileName,
                        FilePath = filePath,
                        FileSize = info.Length,
                        FileState = FileDeliveryState.Sent,
                        FileStateDetail = Loc.DeliveredTo(targetPeer.Nickname)
                    });
                }
            }
            catch (Exception ex)
            {
                if (cardEmitted && !updateEmitted && frame != null)
                {
                    updateEmitted = true;
                    _onMessage(new ChatMessage
                    {
                        ChannelKey = channel,
                        Sender = _nickname(),
                        Kind = ChatMessageKind.FileUpdate,
                        TimestampLocal = DateTime.Now,
                        MessageId = frame.MessageId,
                        IsOutgoing = true,
                        FileName = frame.FileName,
                        FilePath = filePath,
                        FileState = FileDeliveryState.Failed,
                        FileStateDetail = ex.Message
                    });
                }

                if (!cardEmitted)
                {
                    _onMessage(new ChatMessage
                    {
                        ChannelKey = channel,
                        Sender = "System",
                        Text = Loc.FileSendFailedBubble(ex.Message),
                        Kind = ChatMessageKind.Error,
                        TimestampLocal = DateTime.Now
                    });
                }

                throw;
            }
        }

        // ---------------------------------------------------------------- relay

        private void RelayText(Frame frame, string exceptPeerId)
        {
            foreach (PeerSession peer in _peers())
            {
                if (peer.PeerId == exceptPeerId) continue;
                RelayTextToAsync(peer, frame);
            }
        }

        private async void RelayTextToAsync(PeerSession peer, Frame frame)
        {
            try
            {
                await peer.SendFrameAsync(frame, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log(Loc.LogRelayFailed(peer.Nickname, ex.Message));
            }
        }

        private void RelayFile(Frame frame, string localPath, string exceptPeerId)
        {
            foreach (PeerSession peer in _peers())
            {
                if (peer.PeerId == exceptPeerId) continue;
                RelayFileToAsync(peer, frame, localPath);
            }
        }

        private async void RelayFileToAsync(PeerSession peer, Frame frame, string localPath)
        {
            try
            {
                await _files.SendFileAsync(peer, localPath, frame, null, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log(Loc.LogRelayedFileFailed(peer.Nickname, ex.Message));
            }
        }

        // ---------------------------------------------------------------- helpers

        private PeerSession FindPeer(string peerId)
        {
            return _peers().FirstOrDefault(p => string.Equals(p.PeerId, peerId, StringComparison.OrdinalIgnoreCase));
        }

        private bool IsPublic(Frame frame)
        {
            return string.Equals(frame.Scope, Protocol.PublicScope, StringComparison.OrdinalIgnoreCase);
        }

        private bool IsPrivateToMe(Frame frame)
        {
            return string.Equals(frame.Scope, Protocol.PrivateScope, StringComparison.OrdinalIgnoreCase)
                   && string.Equals(frame.TargetId, _myId(), StringComparison.OrdinalIgnoreCase);
        }

        private static string DisplaySender(Frame frame, PeerSession source)
        {
            if (!string.IsNullOrWhiteSpace(frame.SenderNickname)) return SanitizeNickname(frame.SenderNickname);
            return source.Nickname;
        }

        private static DateTime FrameTime(Frame frame)
        {
            try
            {
                if (frame.TimestampUtc > 0)
                {
                    DateTime utc = DateTimeOffset.FromUnixTimeMilliseconds(frame.TimestampUtc).UtcDateTime;
                    if (utc.Year >= 2000 && utc <= DateTime.UtcNow.AddDays(1)) return utc.ToLocalTime();
                }
            }
            catch
            {
                // fall through to local clock
            }
            return DateTime.Now;
        }
    }
}
