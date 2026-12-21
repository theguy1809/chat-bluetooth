using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BluetoothChat
{
    /// <summary>
    /// Strict framing helpers. Never mix StreamReader with binary file reads:
    /// a header is one '\n'-terminated line, a body is an exact byte count.
    /// </summary>
    public static class FrameReader
    {
        /// <summary>Reads one header line (without '\n'). Returns null on clean EOF.</summary>
        public static async Task<string> ReadHeaderLineAsync(Stream stream, int maxBytes, CancellationToken ct)
        {
            int limit = maxBytes > 0 ? maxBytes : 8192;
            var buffer = new byte[limit];
            int length = 0;

            while (true)
            {
                if (length >= limit) throw new InvalidDataException(Loc.ErrHeaderTooLong);

                int read = await stream.ReadAsync(buffer, length, 1, ct).ConfigureAwait(false);
                if (read == 0)
                {
                    if (length == 0) return null;
                    throw new EndOfStreamException(Loc.ErrClosedMidHeader);
                }

                if (buffer[length] == (byte)'\n')
                {
                    int len = length;
                    if (len > 0 && buffer[len - 1] == (byte)'\r') len--;
                    return Encoding.UTF8.GetString(buffer, 0, len);
                }

                length++;
            }
        }

        /// <summary>Loops until exactly <paramref name="count"/> bytes are read or the stream ends.</summary>
        public static async Task ReadExactAsync(Stream stream, byte[] buffer, int offset, int count, CancellationToken ct)
        {
            while (count > 0)
            {
                int read = await stream.ReadAsync(buffer, offset, count, ct).ConfigureAwait(false);
                if (read <= 0) throw new EndOfStreamException(Loc.ErrClosedDuringFile);
                offset += read;
                count -= read;
            }
        }

        /// <summary>Reads and throws away an exact byte count (used for duplicate file frames).</summary>
        public static async Task DiscardAsync(Stream stream, long count, CancellationToken ct)
        {
            var buffer = new byte[8192];
            while (count > 0)
            {
                int want = (int)Math.Min(buffer.Length, count);
                int read = await stream.ReadAsync(buffer, 0, want, ct).ConfigureAwait(false);
                if (read <= 0) throw new EndOfStreamException(Loc.ErrClosedDiscarding);
                count -= read;
            }
        }
    }
}
