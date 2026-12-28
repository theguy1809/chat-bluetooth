using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InTheHand.Net;
using Microsoft.Win32;

namespace BluetoothChat
{
    /// <summary>
    /// Lists Bluetooth devices Windows already knows about and nearby discoverable classic
    /// Bluetooth devices. The native device API works on both Windows 10 and Windows 11 and
    /// returns real names plus paired/authenticated flags. If the radio API is unavailable,
    /// fall back to reading the stack's device cache from the registry.
    /// </summary>
    public sealed class BluetoothDiscovery
    {
        private const string DevicesKey =
            @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices";
        private const int ErrorNoMoreItems = 259;

        public Task<List<DiscoveredDevice>> ScanAsync(CancellationToken ct)
        {
            return Task.Run(() => Scan(ct), ct);
        }

        private static List<DiscoveredDevice> Scan(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            BluetoothAddress local;
            string localId = BtTransport.TryGetLocalAddress(out local)
                ? BluetoothAddressUtil.Normalize(local)
                : null;

            var found = new Dictionary<string, DiscoveredDevice>(StringComparer.OrdinalIgnoreCase);
            Exception nativeError = null;

            try
            {
                ScanNative(found, localId, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                nativeError = ex;
                DiagLog.Write("discovery", "native scan failed: " + ex.Message);
            }

            if (found.Count == 0)
            {
                try
                {
                    ScanRegistry(found, localId, ct);
                    DiagLog.Write("discovery", "registry fallback returned " + found.Count + " device(s)");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    if (nativeError != null) throw new InvalidOperationException(Loc.DeviceListUnavailable, nativeError);
                    throw;
                }
            }

            if (found.Count == 0 && nativeError != null)
                throw new InvalidOperationException(Loc.DeviceListUnavailable, nativeError);

            DiagLog.Write("discovery", "found " + found.Count + " device(s)");

            return found.Values
                .OrderByDescending(d => d.Remembered)
                .ThenByDescending(d => d.Authenticated)
                .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        // ------------------------------------------------------------- native Win32 API

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSystemTime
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
        private struct NativeDeviceInfo
        {
            public int Size;
            public ulong Address;
            public uint ClassOfDevice;
            public int Connected;
            public int Remembered;
            public int Authenticated;
            public NativeSystemTime LastSeen;
            public NativeSystemTime LastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string Name;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DeviceSearchParams
        {
            public int Size;
            public int ReturnAuthenticated;
            public int ReturnRemembered;
            public int ReturnUnknown;
            public int ReturnConnected;
            public int IssueInquiry;
            public byte TimeoutMultiplier;
            public IntPtr Radio;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FindRadioParams
        {
            public int Size;
        }

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstRadio(ref FindRadioParams findParams, out IntPtr radio);

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindNextRadio(IntPtr findHandle, out IntPtr radio);

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindRadioClose(IntPtr findHandle);

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstDevice(ref DeviceSearchParams searchParams, ref NativeDeviceInfo deviceInfo);

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindNextDevice(IntPtr findHandle, ref NativeDeviceInfo deviceInfo);

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindDeviceClose(IntPtr findHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        private static void ScanNative(Dictionary<string, DiscoveredDevice> found, string localId, CancellationToken ct)
        {
            var findParams = new FindRadioParams { Size = Marshal.SizeOf(typeof(FindRadioParams)) };
            IntPtr findHandle = BluetoothFindFirstRadio(ref findParams, out IntPtr radio);
            if (findHandle == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                throw new InvalidOperationException(DescribeWin32Error(error));
            }

            try
            {
                IntPtr currentRadio = radio;
                while (true)
                {
                    if (currentRadio != IntPtr.Zero)
                    {
                        try
                        {
                            ScanRadio(currentRadio, found, localId, ct);
                        }
                        finally
                        {
                            CloseHandle(currentRadio);
                        }
                    }

                    if (!BluetoothFindNextRadio(findHandle, out currentRadio)) break;
                }
            }
            finally
            {
                BluetoothFindRadioClose(findHandle);
            }
        }

        private static void ScanRadio(IntPtr radio, Dictionary<string, DiscoveredDevice> found,
                                      string localId, CancellationToken ct)
        {
            var search = new DeviceSearchParams
            {
                Size = Marshal.SizeOf(typeof(DeviceSearchParams)),
                ReturnAuthenticated = 1,
                ReturnRemembered = 1,
                ReturnConnected = 1,
                ReturnUnknown = 1,
                IssueInquiry = 1,
                TimeoutMultiplier = 6,
                Radio = radio
            };

            var info = new NativeDeviceInfo { Size = Marshal.SizeOf(typeof(NativeDeviceInfo)) };
            IntPtr findHandle = BluetoothFindFirstDevice(ref search, ref info);

            if (findHandle == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                if (error == ErrorNoMoreItems) return;

                // Some adapters cannot run an inquiry; at least return remembered devices.
                search.IssueInquiry = 0;
                search.ReturnUnknown = 0;
                info = new NativeDeviceInfo { Size = Marshal.SizeOf(typeof(NativeDeviceInfo)) };
                findHandle = BluetoothFindFirstDevice(ref search, ref info);
                if (findHandle == IntPtr.Zero)
                {
                    error = Marshal.GetLastWin32Error();
                    if (error == ErrorNoMoreItems) return;
                    throw new InvalidOperationException(DescribeWin32Error(error));
                }
            }

            try
            {
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    AddNativeDevice(found, info, localId);

                    if (!BluetoothFindNextDevice(findHandle, ref info)) break;
                }
            }
            finally
            {
                BluetoothFindDeviceClose(findHandle);
            }
        }

        private static void AddNativeDevice(Dictionary<string, DiscoveredDevice> found,
                                            NativeDeviceInfo info, string localId)
        {
            string id = (info.Address & 0xFFFFFFFFFFFFUL).ToString("X12");
            if (id == "000000000000") return;
            if (string.Equals(id, localId, StringComparison.OrdinalIgnoreCase)) return;

            bool authenticated = info.Authenticated != 0;
            bool remembered = info.Remembered != 0 || authenticated || info.Connected != 0;
            string name = (info.Name ?? string.Empty).Trim();

            DiscoveredDevice existing;
            if (found.TryGetValue(id, out existing))
            {
                if (remembered)
                {
                    existing.Remembered = true;
                    existing.Authenticated = existing.Authenticated || authenticated;
                }
                if (!string.IsNullOrEmpty(name)) existing.Name = name;
                return;
            }

            found[id] = new DiscoveredDevice
            {
                Address = BluetoothAddress.Parse(BluetoothAddressUtil.Format(id)),
                AddressText = BluetoothAddressUtil.Format(id),
                Name = string.IsNullOrEmpty(name) ? BluetoothAddressUtil.Format(id) : name,
                Remembered = remembered,
                Authenticated = authenticated
            };
        }

        private static string DescribeWin32Error(int error)
        {
            try
            {
                if (error != 0) return new Win32Exception(error).Message;
            }
            catch
            {
                // fall through
            }
            return Loc.ErrorDetail(error.ToString());
        }

        // ------------------------------------------------------------- registry fallback

        private static void ScanRegistry(Dictionary<string, DiscoveredDevice> found, string localId, CancellationToken ct)
        {
            using (RegistryKey devices = Registry.LocalMachine.OpenSubKey(DevicesKey, false))
            {
                if (devices == null)
                    throw new InvalidOperationException(Loc.DeviceListUnavailable);

                foreach (string keyName in devices.GetSubKeyNames())
                {
                    ct.ThrowIfCancellationRequested();

                    string address = BluetoothAddressUtil.Normalize(keyName);
                    if (address == null) continue;
                    if (string.Equals(address, localId, StringComparison.OrdinalIgnoreCase)) continue;

                    string name = null;
                    using (RegistryKey device = devices.OpenSubKey(keyName, false))
                    {
                        name = ReadName(device);
                    }

                    found[address] = new DiscoveredDevice
                    {
                        Address = BluetoothAddress.Parse(BluetoothAddressUtil.Format(address)),
                        AddressText = BluetoothAddressUtil.Format(address),
                        Name = string.IsNullOrWhiteSpace(name) ? BluetoothAddressUtil.Format(address) : name,
                        Remembered = true,
                        Authenticated = true
                    };
                }
            }
        }

        private static string ReadName(RegistryKey device)
        {
            if (device == null) return null;

            try
            {
                object value = device.GetValue("Name");
                var bytes = value as byte[];
                if (bytes != null && bytes.Length > 0)
                {
                    string text = Encoding.UTF8.GetString(bytes).TrimEnd('\0').Trim();
                    if (!string.IsNullOrWhiteSpace(text)) return text;
                }

                string plain = value as string;
                if (!string.IsNullOrWhiteSpace(plain)) return plain.Trim();
            }
            catch
            {
                // A name is optional; fall back to the address.
            }

            return null;
        }
    }
}
