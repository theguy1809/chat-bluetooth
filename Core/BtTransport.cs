using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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

        /// <summary>
        /// Channels tried in order by the listener and by every outgoing connection.
        /// 15-19 are the preferred channels; the rest are a fallback for Windows builds
        /// that already have several RFCOMM server channels reserved. Channel 1 is omitted
        /// because Windows normally keeps it for SDP.
        /// </summary>
        public static readonly int[] ChannelCandidates = BuildChannelCandidates();

        private static int[] BuildChannelCandidates()
        {
            var channels = new List<int>();
            for (int c = 15; c <= 19; c++) channels.Add(c);
            for (int c = 2; c <= 14; c++) channels.Add(c);
            for (int c = 20; c <= 30; c++) channels.Add(c);
            return channels.ToArray();
        }

        public static string ChannelRangeText
        {
            get { return "15-19, 2-14, 20-30"; }
        }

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
                    DiagLog.Write("rfcomm", "listening on channel " + candidate);
                    return socket;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    try { socket.Close(); } catch { }
                }
            }

            DiagLog.Write("rfcomm", "listener failed on all channels: " + error);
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
        /// Tries candidate channels and returns the first connected socket.
        /// A wrong channel normally fails quickly once the ACL link is up, so the first
        /// candidate gets a generous timeout for Bluetooth paging and authentication;
        /// later candidates share the remaining time.
        /// </summary>
        public static async Task<Socket> ConnectAsync(BluetoothAddress address, int timeoutMs)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (timeoutMs < 3000) timeoutMs = 3000;

            var failures = new List<string>();
            var total = Stopwatch.StartNew();
            DiagLog.Write("rfcomm", "connect " + BluetoothAddressUtil.Format(address) + " timeout=" + timeoutMs + "ms");

            for (int i = 0; i < ChannelCandidates.Length; i++)
            {
                int remaining = timeoutMs - (int)total.ElapsedMilliseconds;
                if (remaining <= 300) break;

                int channelsLeft = ChannelCandidates.Length - i;
                int share = i == 0
                    ? remaining / 2
                    : remaining / Math.Min(channelsLeft, 4);
                int perTry = Math.Max(2500, Math.Min(share, 8000));
                if (perTry > remaining) perTry = remaining;
                int channel = ChannelCandidates[i];

                Socket socket = CreateSocket();
                try
                {
                    await ConnectOneAsync(socket, address, channel, perTry).ConfigureAwait(false);
                    DiagLog.Write("rfcomm", "connected to " + BluetoothAddressUtil.Format(address) +
                                           " on channel " + channel + " after " + total.ElapsedMilliseconds + "ms");
                    return socket;
                }
                catch (Exception ex)
                {
                    failures.Add("ch " + channel + ": " + ex.Message);
                    try { socket.Close(); } catch { }
                }
            }

            string allFailures = string.Join(" | ", failures);
            DiagLog.Write("rfcomm", "connect failed after " + total.ElapsedMilliseconds + "ms: " + allFailures);

            string failureText = string.Join(" | ", failures.Take(8));
            if (failures.Count > 8) failureText += " | ...";

            throw new IOException(Loc.NoChatHostAnswered(
                BluetoothAddressUtil.Format(address), ChannelRangeText, failureText));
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
