using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace BluetoothChat
{
    /// <summary>Simple synchronous IProgress adapter (no SynchronizationContext capture).</summary>
    public sealed class DelegateProgress<T> : IProgress<T>
    {
        private readonly Action<T> _action;
        public DelegateProgress(Action<T> action) { _action = action; }
        public void Report(T value) { _action(value); }
    }

    /// <summary>
    /// Chunked file IO over an already-framed peer stream.
    /// The caller passes the header Frame; the service writes the header and exactly FileSize bytes
    /// while holding the peer write lock for the whole transfer.
    /// </summary>
    public sealed class FileTransferService
    {
        public async Task SendFileAsync(PeerSession peer, string filePath, Frame frame,
                                        IProgress<TransferProgress> progress, CancellationToken ct)
        {
            if (peer == null) throw new ArgumentNullException(nameof(peer));

            var info = new FileInfo(filePath);
            if (!info.Exists) throw new FileNotFoundException(Loc.SelectedFileMissing, filePath);
            if (info.Length <= 0) throw new InvalidOperationException(Loc.EmptyFilesNotAllowed);
            if (info.Length > AppSettings.MaxFileBytes)
                throw new InvalidOperationException(Loc.FileExceedsLimit((int)(AppSettings.MaxFileBytes / (1024 * 1024))));

            frame.PayloadType = Protocol.TypeFile;
            frame.FileName = FileNames.Sanitize(string.IsNullOrWhiteSpace(frame.FileName) ? info.Name : frame.FileName);
            frame.FileSize = info.Length;

            byte[] header = Protocol.Encode(frame);

            await peer.WriteLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await peer.Stream.WriteAsync(header, 0, header.Length, ct).ConfigureAwait(false);

                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
                                              AppSettings.FileChunkSize, FileOptions.Asynchronous))
                {
                    var buffer = new byte[AppSettings.FileChunkSize];
                    long done = 0;

                    while (done < info.Length)
                    {
                        ct.ThrowIfCancellationRequested();

                        int read = await fs.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false);
                        if (read <= 0) throw new EndOfStreamException(Loc.ErrFileShrank);

                        await peer.Stream.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                        done += read;

                        if (progress != null)
                        {
                            progress.Report(new TransferProgress
                            {
                                FileName = frame.FileName,
                                Incoming = false,
                                BytesDone = done,
                                BytesTotal = info.Length
                            });
                        }
                    }
                }

                await peer.Stream.FlushAsync(ct).ConfigureAwait(false);

                if (progress != null)
                {
                    progress.Report(new TransferProgress
                    {
                        FileName = frame.FileName,
                        Incoming = false,
                        BytesDone = info.Length,
                        BytesTotal = info.Length,
                        Completed = true
                    });
                }
            }
            finally
            {
                peer.WriteLock.Release();
            }
        }

        /// <summary>
        /// Reads exactly frame.FileSize bytes into ReceivedFiles. Any failure or cancellation
        /// deletes the partial file before the exception leaves this method.
        /// </summary>
        public async Task<string> ReceiveFileAsync(PeerSession peer, Frame frame,
                                                   Action<TransferProgress> progress, CancellationToken ct)
        {
            if (peer == null) throw new ArgumentNullException(nameof(peer));
            if (frame.FileSize <= 0) throw new InvalidDataException(Loc.ErrInvalidFileSize);
            if (frame.FileSize > AppSettings.MaxFileBytes)
                throw new InvalidDataException(Loc.ErrIncomingFileTooLarge((int)(AppSettings.MaxFileBytes / (1024 * 1024))));

            AppSettings.EnsureFolders();

            string path;
            FileStream fs = FileNames.CreateNewFile(AppSettings.ReceivedFilesDir, frame.FileName, out path);
            bool completed = false;

            try
            {
                var buffer = new byte[AppSettings.FileChunkSize];
                long remaining = frame.FileSize;
                long done = 0;

                while (remaining > 0)
                {
                    ct.ThrowIfCancellationRequested();

                    int want = (int)Math.Min(buffer.Length, remaining);
                    await FrameReader.ReadExactAsync(peer.Stream, buffer, 0, want, ct).ConfigureAwait(false);
                    await fs.WriteAsync(buffer, 0, want, ct).ConfigureAwait(false);

                    remaining -= want;
                    done += want;

                    if (progress != null)
                    {
                        progress(new TransferProgress
                        {
                            FileName = Path.GetFileName(path),
                            Incoming = true,
                            BytesDone = done,
                            BytesTotal = frame.FileSize
                        });
                    }
                }

                await fs.FlushAsync(ct).ConfigureAwait(false);
                completed = true;

                if (progress != null)
                {
                    progress(new TransferProgress
                    {
                        FileName = Path.GetFileName(path),
                        Incoming = true,
                        BytesDone = frame.FileSize,
                        BytesTotal = frame.FileSize,
                        Completed = true
                    });
                }

                return path;
            }
            finally
            {
                try { fs.Dispose(); } catch { }

                if (!completed)
                {
                    try { if (File.Exists(path)) File.Delete(path); } catch { }
                }
            }
        }
    }
}
