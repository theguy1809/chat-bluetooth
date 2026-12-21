using System;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BluetoothChat
{
    /// <summary>
    /// One endpoint of an in-memory, bidirectional byte pipe. Writes to one side are
    /// readable from the other. Used only by the local demo peer.
    /// </summary>
    internal sealed class LoopbackStream : Stream
    {
        private readonly Channel<byte[]> _inbox = Channel.CreateUnbounded<byte[]>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

        private readonly object _sync = new object();
        private LoopbackStream _peer;
        private byte[] _current;
        private int _currentOffset;
        private volatile bool _disposed;

        public static void CreatePair(out LoopbackStream appSide, out LoopbackStream peerSide)
        {
            appSide = new LoopbackStream();
            peerSide = new LoopbackStream();
            appSide._peer = peerSide;
            peerSide._peer = appSide;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (count <= 0) return 0;

            int read;
            if (TryReadBuffered(buffer, offset, count, out read)) return read;

            while (!_disposed)
            {
                if (!_inbox.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult()) return 0;
                if (TryReadBuffered(buffer, offset, count, out read)) return read;
            }
            return 0;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (count <= 0) return 0;

            // Fast path: bytes already buffered never touch the thread pool.
            int read;
            if (TryReadBuffered(buffer, offset, count, out read)) return read;

            while (await _inbox.Reader.WaitToReadAsync(ct).ConfigureAwait(false))
            {
                if (TryReadBuffered(buffer, offset, count, out read)) return read;
            }
            return 0;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (buffer.Length <= 0) return new ValueTask<int>(0);

            byte[] rented = null;
            try
            {
                // Array overload keeps the hot path allocation-free once data is queued.
                if (buffer.Length <= 1024)
                {
                    rented = new byte[buffer.Length];
                    var task = ReadAsync(rented, 0, rented.Length, ct);
                    if (task.IsCompleted)
                    {
                        int n = task.GetAwaiter().GetResult();
                        if (n > 0) rented.AsSpan(0, n).CopyTo(buffer.Span);
                        return new ValueTask<int>(n);
                    }
                    return FinishMemoryReadAsync(task, rented, buffer);
                }
            }
            catch
            {
                // fall through to the default implementation
            }
            return base.ReadAsync(buffer, ct);
        }

        private static async ValueTask<int> FinishMemoryReadAsync(Task<int> task, byte[] temp, Memory<byte> destination)
        {
            int n = await task.ConfigureAwait(false);
            if (n > 0) temp.AsSpan(0, n).CopyTo(destination.Span);
            return n;
        }

        private bool TryReadBuffered(byte[] buffer, int offset, int count, out int read)
        {
            lock (_sync)
            {
                while (true)
                {
                    if (_current != null && _currentOffset < _current.Length)
                    {
                        int n = Math.Min(count, _current.Length - _currentOffset);
                        Buffer.BlockCopy(_current, _currentOffset, buffer, offset, n);
                        _currentOffset += n;
                        if (_currentOffset >= _current.Length)
                        {
                            _current = null;
                            _currentOffset = 0;
                        }
                        read = n;
                        return true;
                    }

                    byte[] chunk;
                    if (!_inbox.Reader.TryRead(out chunk))
                    {
                        read = 0;
                        return false;
                    }

                    _current = chunk;
                    _currentOffset = 0;
                }
            }
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(LoopbackStream));
            LoopbackStream peer = _peer;
            if (peer == null) throw new InvalidOperationException(Loc.ErrLoopbackUnpaired);
            if (count <= 0) return;

            var copy = new byte[count];
            Buffer.BlockCopy(buffer, offset, copy, 0, count);
            peer.Enqueue(copy);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            Write(buffer.ToArray(), 0, buffer.Length);
            return default(ValueTask);
        }

        private void Enqueue(byte[] data)
        {
            if (_disposed || !_inbox.Writer.TryWrite(data))
                throw new ObjectDisposedException(nameof(LoopbackStream));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                _inbox.Writer.TryComplete();

                LoopbackStream peer = _peer;
                if (peer != null) peer.CloseFromPeer();
            }

            base.Dispose(disposing);
        }

        private void CloseFromPeer()
        {
            if (_disposed) return;
            _disposed = true;
            _inbox.Writer.TryComplete();
        }

        public override void Flush() { }

        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return false; } }

        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }
    }

    /// <summary>
    /// Scripted peer that speaks the real wire protocol over an in-memory pipe.
    /// It answers PING, echoes PUBLIC text, replies to PRIVATE text and acknowledges
    /// received files. No Bluetooth adapter is involved.
    /// </summary>
    internal static class DemoPeer
    {
        public static async Task RunBotAsync(Stream botStream, string botId, string botNickname,
                                             string appId, Func<bool> isClosed)
        {
            var writeLock = new SemaphoreSlim(1, 1);

            Func<Frame, Task> send = async frame =>
            {
                byte[] bytes = Protocol.Encode(frame);
                await writeLock.WaitAsync().ConfigureAwait(false);
                try
                {
                    await botStream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
                    await botStream.FlushAsync().ConfigureAwait(false);
                }
                finally
                {
                    writeLock.Release();
                }
            };

            var gameBot = new DemoGameBot(botId, botNickname, appId, send);

            try
            {
                await send(Protocol.Hello(botId, botNickname)).ConfigureAwait(false);

                while (!isClosed())
                {
                    string header = await FrameReader.ReadHeaderLineAsync(botStream, 8192, CancellationToken.None)
                        .ConfigureAwait(false);
                    if (header == null) break;

                    Frame frame;
                    try
                    {
                        frame = Protocol.Parse(header);
                    }
                    catch
                    {
                        break; // malformed demo input is never expected
                    }

                    switch (frame.PayloadType)
                    {
                        case Protocol.TypePing:
                            await send(Protocol.Pong(botId, botNickname)).ConfigureAwait(false);
                            break;

                        case Protocol.TypeHello:
                        case Protocol.TypeNick:
                            break;

                        case Protocol.TypeText:
                            if (string.Equals(frame.Scope, Protocol.PublicScope, StringComparison.OrdinalIgnoreCase))
                            {
                                await TypingPulseAsync(send, botId, botNickname, Protocol.PublicScope, Protocol.TargetPublic)
                                    .ConfigureAwait(false);
                                await send(Protocol.Text(botId, botNickname, Protocol.PublicScope,
                                    Protocol.TargetPublic, Loc.DemoEcho(frame.Text))).ConfigureAwait(false);
                            }
                            else if (string.Equals(frame.TargetId, botId, StringComparison.OrdinalIgnoreCase))
                            {
                                await TypingPulseAsync(send, botId, botNickname, Protocol.PrivateScope, appId)
                                    .ConfigureAwait(false);
                                await send(Protocol.Text(botId, botNickname, Protocol.PrivateScope,
                                    appId, Loc.DemoReply(frame.Text))).ConfigureAwait(false);
                            }
                            break;

                        case Protocol.TypeFile:
                            await FrameReader.DiscardAsync(botStream, frame.FileSize, CancellationToken.None)
                                .ConfigureAwait(false);

                            bool isPublic = string.Equals(frame.Scope, Protocol.PublicScope, StringComparison.OrdinalIgnoreCase);
                            await TypingPulseAsync(send, botId, botNickname,
                                isPublic ? Protocol.PublicScope : Protocol.PrivateScope,
                                isPublic ? Protocol.TargetPublic : appId,
                                delayMs: 500).ConfigureAwait(false);
                            await send(Protocol.Text(
                                botId, botNickname,
                                isPublic ? Protocol.PublicScope : Protocol.PrivateScope,
                                isPublic ? Protocol.TargetPublic : appId,
                                Loc.DemoFileAck(FileNames.Sanitize(frame.FileName), FileNames.FormatSize(frame.FileSize))))
                                .ConfigureAwait(false);
                            break;

                        case Protocol.TypeGame:
                            await gameBot.HandleAsync(frame, GameMessage.TryParse(frame.GameData)).ConfigureAwait(false);
                            break;
                    }
                }
            }
            catch
            {
                // The app closed the pipe or the demo peer was removed.
            }
            finally
            {
                try { writeLock.Dispose(); } catch { }
            }
        }

        /// <summary>Shows a brief "typing…" pulse before the demo peer's scripted reply.</summary>
        private static async Task TypingPulseAsync(Func<Frame, Task> send, string botId, string botNickname,
                                                   string scope, string targetId, int delayMs = 900)
        {
            try
            {
                await send(Protocol.Typing(botId, botNickname, scope, targetId, true)).ConfigureAwait(false);
                await Task.Delay(delayMs).ConfigureAwait(false);
                await send(Protocol.Typing(botId, botNickname, scope, targetId, false)).ConfigureAwait(false);
                await Task.Delay(120).ConfigureAwait(false);
            }
            catch
            {
                // The app closed the pipe; the main loop will exit.
            }
        }
    }
}
