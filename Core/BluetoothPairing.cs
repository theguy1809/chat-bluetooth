using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using InTheHand.Net;

namespace BluetoothChat
{
    /// <summary>Result of the Windows pairing prompt: localizable message plus a language-neutral success flag.</summary>
    internal sealed class PairingOutcome
    {
        public bool Success { get; set; }
        public string Message { get; set; }
    }

    /// <summary>
    /// Starts the Windows Bluetooth pairing flow from inside the app, using the same
    /// system API the Settings app uses. Pairing is still required by the Windows radio
    /// stack for RFCOMM, but the user never has to leave the chat window.
    /// </summary>
    internal static class BluetoothPairing
    {
        private const int ErrorSuccess = 0;
        private const int ErrorCancelled = 1223;
        private const int MitmProtectionNotRequired = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct SystemTime
        {
            public ushort Year;
            public ushort Month;
            public ushort DayOfWeek;
            public ushort Day;
            public ushort Hour;
            public ushort Minute;
            public ushort Second;
            public ushort Milliseconds;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BluetoothDeviceInfo
        {
            public int dwSize;
            public ulong Address;          // BLUETOOTH_ADDRESS union (8 bytes)
            public uint ClassOfDevice;
            public int Connected;          // BOOL
            public int Remembered;
            public int Authenticated;
            public SystemTime LastSeen;
            public SystemTime LastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string Name;
        }

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint BluetoothAuthenticateDeviceEx(
            IntPtr hwndParent, IntPtr hRadio, ref BluetoothDeviceInfo device,
            IntPtr oobData, int requirements);

        /// <summary>
        /// Shows the Windows pairing prompt for the given address. Must run off the UI
        /// thread because the call blocks while the user confirms on both machines.
        /// </summary>
        public static Task<PairingOutcome> PairAsync(IntPtr owner, BluetoothAddress address, string nickname)
        {
            return Task.Run(() =>
            {
                var info = new BluetoothDeviceInfo
                {
                    dwSize = Marshal.SizeOf(typeof(BluetoothDeviceInfo)),
                    Address = (ulong)address,
                    Name = string.IsNullOrEmpty(nickname) ? address.ToString() : nickname
                };

                uint result = BluetoothAuthenticateDeviceEx(
                    owner, IntPtr.Zero, ref info, IntPtr.Zero, MitmProtectionNotRequired);

                if (result == ErrorSuccess)
                {
                    return new PairingOutcome
                    {
                        Success = true,
                        Message = Loc.PairingSuccess(BluetoothAddressUtil.Format(address))
                    };
                }

                if (result == ErrorCancelled)
                {
                    return new PairingOutcome
                    {
                        Success = false,
                        Message = Loc.PairingCancelled
                    };
                }

                string detail;
                try { detail = new Win32Exception((int)result).Message; }
                catch { detail = Loc.ErrorDetail(result.ToString()); }

                return new PairingOutcome
                {
                    Success = false,
                    Message = Loc.PairingFailedDetail(detail)
                };
            });
        }
    }
}
