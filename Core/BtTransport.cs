using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;
using InTheHand.Net;
using InTheHand.Net.Bluetooth;

namespace BluetoothChat
{
    /// <summary>
    /// Classic RFCOMM transport built directly on Winsock (AF_BTH / BTPROTO_RFCOMM).
    ///
    /// 32feet's radio, listener and inquiry APIs rely on Bluetooth stack entry points that
    /// are unreliable on current Windows 10/11 builds (they can throw
    /// PlatformNotSupportedException or silently return no radios). Raw RFCOMM sockets
    /// work on both, so this class owns the socket lifecycle and uses a fixed set of
    /// candidate RFCOMM channels instead of SDP: the host listens on its first free
    /// channel, and the caller tries the same short list until one answers.
    /// </summary>
    internal static class BtTransport
    {
        public const int AfBth = 32;
        public const int BtProtoRfcomm = 3;

        /// <summary>Channels tried in order by the listener and by every outgoing connection.</summary>
        public static readonly int[] ChannelCandidates = { 15, 16, 17, 18, 19 };

        public static Socket CreateSocket()
        {
            return new Socket((AddressFamily)AfBth, SocketType.Stream, (ProtocolType)BtProtoRfcomm);
        }

        /// <summary>
        /// Binds a listening RFCOMM socket on the first free candidate channel.
        /// Returns null when no channel could be bound.
        /// </summary>
        public static Socket TryStartListener(out int channel, out string error)
        {
            channel = 0;
            error = null;

            foreach (int candidate in ChannelCandidates)
            {
                Socket socket = CreateSocket();
                try
                {
                    socket.Bind(new BluetoothEndPoint(BluetoothAddress.None, Guid.Empty, candidate));
                    socket.Listen(8);
                    channel = candidate;
                    return socket;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    try { socket.Close(); } catch { }
                }
            }

            return null;
        }

        /// <summary>
        /// Reads the local adapter address by binding a throwaway RFCOMM socket to an
        /// ephemeral channel. This works even when the radio enumeration APIs fail.
        /// </summary>
        public static bool TryGetLocalAddress(out BluetoothAddress address)
        {
            string ignored;
            return TryProbe(out address, out ignored);
        }

        /// <summary>
        /// Like <see cref="TryGetLocalAddress"/> but also returns the Win32/socket reason
        /// when the adapter cannot be used (radio off, dead network, driver problem).
        /// </summary>
        public static bool TryProbe(out BluetoothAddress address, out string error)
        {
            address = null;
            error = null;

            try
            {
                using (Socket socket = CreateSocket())
                {
                    socket.Bind(new BluetoothEndPoint(BluetoothAddress.None, Guid.Empty, 0));
                    var local = socket.LocalEndPoint as BluetoothEndPoint;
                    if (local != null && local.Address != null)
                    {
                        address = local.Address;
                        return true;
                    }

                    error = Loc.AdapterNoLocalAddress;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }

            return false;
        }

        /// <summary>Cheap adapter check: can we bind an RFCOMM socket at all?</summary>
        public static bool IsAdapterAvailable()
        {
            BluetoothAddress ignored;
            string error;
            return TryProbe(out ignored, out error);
        }

        /// <summary>
        /// Tries every candidate channel and returns the first connected socket.
        /// A channel with no listener fails immediately, so the scan is fast.
        /// </summary>
        public static async Task<Socket> ConnectAsync(BluetoothAddress address, int timeoutMs)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (timeoutMs < 3000) timeoutMs = 3000;

            var failures = new List<string>();
            var total = Stopwatch.StartNew();

            for (int i = 0; i < ChannelCandidates.Length; i++)
            {
                int remaining = timeoutMs - (int)total.ElapsedMilliseconds;
                if (remaining <= 300) break;

                int channelsLeft = ChannelCandidates.Length - i;
                int perTry = Math.Max(1000, remaining / channelsLeft);
                int channel = ChannelCandidates[i];

                Socket socket = CreateSocket();
                try
                {
                    await ConnectOneAsync(socket, address, channel, perTry).ConfigureAwait(false);
                    return socket;
                }
                catch (Exception ex)
                {
                    failures.Add("ch " + channel + ": " + ex.Message);
                    try { socket.Close(); } catch { }
                }
            }

            throw new IOException(Loc.NoChatHostAnswered(
                address.ToString(), string.Join(", ", ChannelCandidates), string.Join(" | ", failures)));
        }

        private static async Task ConnectOneAsync(Socket socket, BluetoothAddress address, int channel, int timeoutMs)
        {
            var endPoint = new BluetoothEndPoint(address, Guid.Empty, channel);
            Task connectTask = Task.Run(() => socket.Connect(endPoint));

            Task finished = await Task.WhenAny(connectTask, Task.Delay(timeoutMs)).ConfigureAwait(false);
            if (finished != connectTask)
            {
                try { socket.Close(); } catch { }
                throw new TimeoutException(Loc.NoAnswerWithin(timeoutMs));
            }

            await connectTask.ConfigureAwait(false); // observe exceptions
        }
    }
}
