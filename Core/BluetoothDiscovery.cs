using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InTheHand.Net;
using Microsoft.Win32;

namespace BluetoothChat
{
    /// <summary>
    /// Lists Bluetooth devices Windows already knows about (paired or previously seen)
    /// by reading the stack's device cache. The legacy inquiry API returns nothing on
    /// several Windows 10/11 builds, and RFCOMM connections to unpaired devices are
    /// rejected anyway, so this is both faster and more useful than an inquiry.
    /// </summary>
    public sealed class BluetoothDiscovery
    {
        private const string DevicesKey =
            @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices";

        public Task<List<DiscoveredDevice>> ScanAsync(CancellationToken ct)
        {
            return Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();

                var results = new List<DiscoveredDevice>();
                BluetoothAddress local;
                string localId = BtTransport.TryGetLocalAddress(out local)
                    ? BluetoothAddressUtil.Normalize(local)
                    : null;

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

                        results.Add(new DiscoveredDevice
                        {
                            Address = BluetoothAddress.Parse(BluetoothAddressUtil.Format(address)),
                            AddressText = BluetoothAddressUtil.Format(address),
                            Name = string.IsNullOrWhiteSpace(name) ? BluetoothAddressUtil.Format(address) : name,
                            Remembered = true,
                            Authenticated = true
                        });
                    }
                }

                return results
                    .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }, ct);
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
                    return string.IsNullOrWhiteSpace(text) ? null : text;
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
