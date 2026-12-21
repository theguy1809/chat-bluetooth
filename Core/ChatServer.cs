using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using InTheHand.Net;

namespace BluetoothChat
{
    /// <summary>
    /// Owns the RFCOMM listener, the accepted/outbound connections and their read loops.
    /// All protocol semantics are delegated to MessageRouter.
    /// </summary>
    public sealed class ChatServer : IDisposable
    {
        private readonly ConcurrentDictionary<string, PeerSession> _peers =
            new ConcurrentDictionary<string, PeerSession>(StringComparer.OrdinalIgnoreCase);

        private readonly FileTransferService _files = new FileTransferService();
        private readonly DedupCache _dedup = new DedupCache(AppSettings.DedupCacheSize, AppSettings.DedupTtl);
        private readonly MessageRouter _router;

        private readonly object _nickLock = new object();
        private string _nickname;
        private readonly object _idLock = new object();
        private string _myId;

        private Socket _listener;
        private int _listeningChannel;
        private CancellationTokenSource _listenCts;
        private readonly CancellationTokenSource _maintenanceCts = new CancellationTokenSource();
        private int _shutdown;

        public ChatServer()
        {
            // May be null when Bluetooth is off at startup; MyId resolves it on demand.
            _myId = BluetoothAddressUtil.TryGetLocalId();

            string defaultName = Environment.MachineName;
            _nickname = MessageRouter.SanitizeNickname(defaultName);

            _router = new MessageRouter(
                () => MyId,
                () => Nickname,
                SnapshotPeers,
                _files,
                _dedup,
                OnMessage,
                OnProgress,
                OnPeerUpdated,
                OnTyping,
                OnGame,
                OnStatus);

            Task.Run(() => MaintenanceLoopAsync(_maintenanceCts.Token));
        }

        // ---------------------------------------------------------------- events

        public event Action<PeerSession> PeerConnected;
        public event Action<PeerSession> PeerUpdated;
        public event Action<string, string> PeerDisconnected;   // peerId, reason
        public event Action<ChatMessage> MessageReceived;
        public event Action<TransferProgress> TransferProgressReceived;
        public event Action<string, PeerSession, bool> TypingReceived;   // channel key, peer, isTyping
        /// <summary>Incoming GAME frame (Chess / Caro / Tag), private to this peer.</summary>
        public event Action<PeerSession, string> GameDataReceived;
        /// <summary>Raised for every closed peer (including replaced/duplicate sessions).</summary>
        public event Action<PeerSession, string> PeerDropped;
        public event Action<string> Status;

        // ---------------------------------------------------------------- state

        public string MyId
        {
            get
            {
                string id = Volatile.Read(ref _myId);
                if (IsResolvedId(id)) return id;

                lock (_idLock)
                {
                    if (IsResolvedId(_myId)) return _myId;

                    string resolved = BluetoothAddressUtil.TryGetLocalId();
                    if (!string.IsNullOrEmpty(resolved))
                    {
                        _myId = resolved;
                        return _myId;
                    }

                    if (string.IsNullOrEmpty(_myId))
                    {
                        _myId = "LOCAL-" + Environment.MachineName.ToUpperInvariant().Replace(" ", "") + "-" +
                                Guid.NewGuid().ToString("N").Substring(0, 4).ToUpperInvariant();
                    }

                    return _myId;
                }
            }
        }

        private static bool IsResolvedId(string id)
        {
            return id != null && id.Length == 12;
        }

        public string Nickname
        {
            get { lock (_nickLock) return _nickname; }
            set
            {
                string clean = MessageRouter.SanitizeNickname(value);
                lock (_nickLock)
                {
                    if (string.Equals(_nickname, clean, StringComparison.Ordinal)) return;
                    _nickname = clean;
                }
                Task.Run(() => _router.BroadcastNicknameAsync());
            }
        }

        public bool IsListening { get { return _listener != null; } }

        /// <summary>Local simulator peer that needs no Bluetooth hardware.</summary>
        public const string DemoPeerId = "LOCAL-DEMO-PEER";

        public bool HasDemoPeer { get { return _peers.ContainsKey(DemoPeerId); } }

        public void AddDemoPeer()
        {
            if (HasDemoPeer) return;
            if (_peers.Count >= AppSettings.MaxPeers)
                throw new InvalidOperationException(Loc.PeerLimitReached(AppSettings.MaxPeers));

            LoopbackStream appSide;
            LoopbackStream botSide;
            LoopbackStream.CreatePair(out appSide, out botSide);

            var peer = new PeerSession(DemoPeerId, null, Loc.DemoPeerName, null, appSide, inbound: true);
            peer.Touch();
            _peers[peer.PeerId] = peer;

            OnStatus(Loc.DemoPeerAddedStatus);
            Raise(PeerConnected, peer);

            Task.Run(() => ReadLoopAsync(peer));
            Task.Run(() => HandshakeAsync(peer));
            Task.Run(() => DemoPeer.RunBotAsync(botSide, DemoPeerId, Loc.DemoPeerName, MyId, () => peer.IsClosed));
        }

        public IReadOnlyList<PeerSession> Peers { get { return SnapshotPeers(); } }

        /// <summary>True when this machine can open an RFCOMM socket at all.</summary>
        public static bool IsAdapterAvailable()
        {
            return BtTransport.IsAdapterAvailable();
        }

        /// <summary>Adapter probe plus the socket reason when it fails.</summary>
        public static bool TryGetAdapterStatus(out string detail)
        {
            BluetoothAddress address;
            return BtTransport.TryProbe(out address, out detail);
        }

        public int ListeningChannel { get { return _listeningChannel; } }

        // ---------------------------------------------------------------- listener

        public void StartListening()
        {
            if (_listener != null) return;

            int channel;
            string error;
            Socket listener = BtTransport.TryStartListener(out channel, out error);
            if (listener == null)
            {
                throw new IOException(Loc.ListenerOpenFailed(
                    string.Join(", ", BtTransport.ChannelCandidates), error));
            }

            _listener = listener;
            _listeningChannel = channel;
            _listenCts = new CancellationTokenSource();

            Task.Run(() => AcceptLoopAsync(_listenCts.Token));
            OnStatus(Loc.ListeningStatus(channel));
        }

        public void StopListening()
        {
            CancellationTokenSource cts = Interlocked.Exchange(ref _listenCts, null);
            Socket listener = Interlocked.Exchange(ref _listener, null);

            if (cts != null) { try { cts.Cancel(); } catch { } }
            if (listener != null)
            {
                try { listener.Close(); } catch { }
            }

            OnStatus(Loc.StoppedListening);
        }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                Socket client = null;

                try
                {
                    Socket listener = _listener;
                    if (listener == null) break;

                    client = await Task.Run(() => listener.Accept()).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    if (ct.IsCancellationRequested) break;
                    OnStatus(Loc.AcceptFailed(ex.Message));
                    try { await Task.Delay(1000, ct).ConfigureAwait(false); }
                    catch (OperationCanceledException) { break; }
                    continue;
                }

                if (client == null) continue;

                if (_peers.Count >= AppSettings.MaxPeers)
                {
                    try { client.Close(); } catch { }
                    OnStatus(Loc.RejectedPeerLimit(AppSettings.MaxPeers));
                    continue;
                }

                try
                {
                    RegisterPeer(client, inbound: true);
                }
                catch (Exception ex)
                {
                    try { client.Close(); } catch { }
                    OnStatus(Loc.IncomingFailed(ex.Message));
                }
            }
        }

        // ---------------------------------------------------------------- connect

        public Task ConnectAsync(BluetoothAddress address)
        {
            return ConnectAsync(address, AppSettings.ConnectTimeoutMs);
        }

        public async Task ConnectAsync(BluetoothAddress address, int timeoutMs)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (!BtTransport.IsAdapterAvailable())
                throw new InvalidOperationException(Loc.NoAdapter);

            if (timeoutMs < 3000) timeoutMs = 3000;

            if (_peers.Count >= AppSettings.MaxPeers)
                throw new InvalidOperationException(Loc.PeerLimitReached(AppSettings.MaxPeers));

            string peerId = BluetoothAddressUtil.Normalize(address);
            if (_peers.ContainsKey(peerId))
            {
                OnStatus(Loc.AlreadyConnectedTo(BluetoothAddressUtil.Format(address)));
                return;
            }

            if (string.Equals(peerId, MyId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(Loc.OwnAdapterMessage);
            }

            Socket socket = await BtTransport.ConnectAsync(address, timeoutMs).ConfigureAwait(false);
            try
            {
                RegisterPeer(socket, inbound: false);
            }
            catch
            {
                try { socket.Close(); } catch { }
                throw;
            }
        }

        public void DisconnectPeer(string peerId, string reason)
        {
            PeerSession peer;
            if (_peers.TryGetValue(peerId, out peer))
            {
                ClosePeer(peer, string.IsNullOrWhiteSpace(reason) ? Loc.DisconnectedDefault : reason);
            }
        }

        // ---------------------------------------------------------------- peer lifecycle

        private PeerSession RegisterPeer(Socket socket, bool inbound)
        {
            Stream stream = new NetworkStream(socket, ownsSocket: true);

            BluetoothAddress address = null;
            try
            {
                var endpoint = socket.RemoteEndPoint as BluetoothEndPoint;
                if (endpoint != null) address = endpoint.Address;
            }
            catch
            {
                // fall back to a generated id below
            }

            string peerId = address != null
                ? BluetoothAddressUtil.Normalize(address)
                : "UNKNOWN-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();

            string nickname = address != null ? BluetoothAddressUtil.Format(address) : peerId;

            var peer = new PeerSession(peerId, address, nickname, socket, stream, inbound);
            peer.Touch();

            PeerSession existing;
            bool replaced = _peers.TryGetValue(peerId, out existing);

            // Install the new session first so PeerDropped for the replaced session sees a live peer.
            _peers[peerId] = peer;
            if (replaced)
            {
                ClosePeer(existing, Loc.ReplacedByNewer);
            }

            OnStatus(Loc.PeerConnectedStatus(peer.Nickname, peer.AddressText));
            Raise(PeerConnected, peer);

            Task.Run(() => ReadLoopAsync(peer));
            Task.Run(() => HandshakeAsync(peer));

            return peer;
        }

        private async Task HandshakeAsync(PeerSession peer)
        {
            try
            {
                await _router.SendHelloAsync(peer).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                ClosePeer(peer, Loc.HandshakeFailed(ex.Message));
            }
        }

        private async Task ReadLoopAsync(PeerSession peer)
        {
            CancellationToken ct = peer.Cts.Token;
            string reason = Loc.ReasonConnectionClosed;

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    string header = await FrameReader.ReadHeaderLineAsync(peer.Stream, AppSettings.MaxHeaderBytes, ct)
                        .ConfigureAwait(false);

                    if (header == null)
                    {
                        reason = Loc.ReasonRemoteClosed;
                        break;
                    }

                    if (header.Length == 0) continue;

                    peer.Touch();

                    Frame frame;
                    try
                    {
                        frame = Protocol.Parse(header);
                    }
                    catch (Exception ex)
                    {
                        reason = Loc.ReasonMalformed(ex.Message);
                        break;
                    }

                    await _router.HandleFrameAsync(peer, frame, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                reason = Loc.ReasonCancelled;
            }
            catch (ObjectDisposedException)
            {
                reason = Loc.ReasonConnectionClosed;
            }
            catch (Exception ex)
            {
                reason = Loc.ReasonLost(ex.Message);
            }
            finally
            {
                ClosePeer(peer, reason);
            }
        }

        private void ClosePeer(PeerSession peer, string reason)
        {
            if (peer == null || !peer.TryBeginClose()) return;

            try { peer.Cts.Cancel(); } catch { }
            try { peer.Stream.Dispose(); } catch { }
            if (peer.Socket != null)
            {
                try { peer.Socket.Close(); } catch { }
            }

            ((ICollection<KeyValuePair<string, PeerSession>>)_peers)
                .Remove(new KeyValuePair<string, PeerSession>(peer.PeerId, peer));

            OnStatus(Loc.PeerDisconnectedStatus(peer.Nickname, peer.AddressText, reason));
            try { PeerDropped?.Invoke(peer, reason); } catch { }
            try { PeerDisconnected?.Invoke(peer.PeerId, reason); } catch { }
        }

        // ---------------------------------------------------------------- heartbeat

        private async Task MaintenanceLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(AppSettings.MaintenanceIntervalMs, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                DateTime now = DateTime.UtcNow;
                foreach (PeerSession peer in SnapshotPeers())
                {
                    if (peer.IsClosed) continue;

                    if (now - peer.LastSeenUtc > TimeSpan.FromSeconds(AppSettings.PeerTimeoutSeconds))
                    {
                        ClosePeer(peer, Loc.HeartbeatTimeout(AppSettings.PeerTimeoutSeconds));
                        continue;
                    }

                    if (now - peer.LastPingSentUtc > TimeSpan.FromSeconds(AppSettings.PingIntervalSeconds))
                    {
                        peer.LastPingSentUtc = now;
                        SendPingAsync(peer);
                    }
                }
            }
        }

        private async void SendPingAsync(PeerSession peer)
        {
            try
            {
                await peer.SendFrameAsync(Protocol.Ping(MyId, Nickname), CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                ClosePeer(peer, Loc.HeartbeatSendFailed(ex.Message));
            }
        }

        // ---------------------------------------------------------------- public API for UI

        public Task SendTextAsync(string scope, string targetId, string text)
        {
            return _router.SendTextAsync(scope, targetId, text, CancellationToken.None);
        }

        public Task SendFileAsync(string scope, string targetId, string filePath, IProgress<TransferProgress> progress)
        {
            return _router.SendFileAsync(scope, targetId, filePath, progress, CancellationToken.None);
        }

        /// <summary>Best-effort typing signal; silently ignored by peers without the capability.</summary>
        public Task SendTypingAsync(string scope, string targetId, bool isTyping)
        {
            return _router.SendTypingAsync(scope, targetId, isTyping, CancellationToken.None);
        }

        /// <summary>Sends one private game message to a peer that advertised the "games" capability.</summary>
        public Task SendGameAsync(string peerId, string gameData)
        {
            return _router.SendGameAsync(peerId, gameData, CancellationToken.None);
        }

        // ---------------------------------------------------------------- infrastructure

        private IReadOnlyList<PeerSession> SnapshotPeers()
        {
            return _peers.Values.ToList();
        }

        private void OnMessage(ChatMessage message)
        {
            try { MessageReceived?.Invoke(message); } catch { }
        }

        private void OnProgress(TransferProgress progress)
        {
            try { TransferProgressReceived?.Invoke(progress); } catch { }
        }

        private void OnPeerUpdated(PeerSession peer)
        {
            try { PeerUpdated?.Invoke(peer); } catch { }
        }

        private void OnTyping(string channelKey, PeerSession peer, bool isTyping)
        {
            try { TypingReceived?.Invoke(channelKey, peer, isTyping); } catch { }
        }

        private void OnGame(PeerSession peer, string gameData)
        {
            try { GameDataReceived?.Invoke(peer, gameData); } catch { }
        }

        private void OnStatus(string text)
        {
            try { Status?.Invoke(text); } catch { }
        }

        private static void Raise<T>(Action<T> handler, T value)
        {
            if (handler == null) return;
            try { handler(value); } catch { }
        }

        public void Shutdown()
        {
            if (Interlocked.Exchange(ref _shutdown, 1) != 0) return;

            try { _maintenanceCts.Cancel(); } catch { }
            StopListening();

            foreach (PeerSession peer in SnapshotPeers())
            {
                ClosePeer(peer, Loc.ReasonShuttingDown);
            }
        }

        public void Dispose()
        {
            Shutdown();
        }
    }
}
