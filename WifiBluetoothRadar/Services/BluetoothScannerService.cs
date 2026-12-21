using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using WifiBluetoothRadar.Models;

namespace WifiBluetoothRadar.Services;

public static class BluetoothScannerService
{
    public static string HistoryFilePath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bt_history.csv");

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEMTIME
    {
        public ushort wYear, wMonth, wDayOfWeek, wDay, wHour, wMinute, wSecond, wMilliseconds;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BLUETOOTH_DEVICE_INFO
    {
        public uint dwSize;
        public ulong Address;
        public uint ulClassofDevice;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fConnected;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fRemembered;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fAuthenticated;
        public SYSTEMTIME stLastSeen;
        public SYSTEMTIME stLastUsed;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
        public string szName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BLUETOOTH_DEVICE_SEARCH_PARAMS
    {
        public uint dwSize;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fReturnAuthenticated;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fReturnRemembered;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fReturnUnknown;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fReturnConnected;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fIssueInquiry;
        public byte cTimeoutMultiplier;
        public IntPtr hRadio;
    }

    [DllImport("bthprops.cpl", SetLastError = true)]
    private static extern IntPtr BluetoothFindFirstDevice(ref BLUETOOTH_DEVICE_SEARCH_PARAMS pbtsp, ref BLUETOOTH_DEVICE_INFO pbtdi);

    [DllImport("bthprops.cpl", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BluetoothFindNextDevice(IntPtr hFind, ref BLUETOOTH_DEVICE_INFO pbtdi);

    [DllImport("bthprops.cpl", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BluetoothFindDeviceClose(IntPtr hFind);

    public static Task<List<BluetoothDeviceEntry>> ScanAsync(bool issueInquiry = true, bool includePnp = true)
    {
        return Task.Run(() =>
        {
            var found = new List<BluetoothDeviceEntry>();

            // 1. Native Classic Bluetooth scan (bthprops.cpl)
            try
            {
                var sp = new BLUETOOTH_DEVICE_SEARCH_PARAMS
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_SEARCH_PARAMS)),
                    fReturnAuthenticated = true,
                    fReturnRemembered = true,
                    fReturnUnknown = true,
                    fReturnConnected = true,
                    fIssueInquiry = issueInquiry,
                    cTimeoutMultiplier = issueInquiry ? (byte)2 : (byte)0,
                    hRadio = IntPtr.Zero
                };

                var info = new BLUETOOTH_DEVICE_INFO
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO))
                };

                IntPtr hFind = BluetoothFindFirstDevice(ref sp, ref info);
                if (hFind != IntPtr.Zero)
                {
                    try
                    {
                        do
                        {
                            string addr = FormatBtAddress(info.Address);
                            string status = info.fConnected ? "Connected" : info.fAuthenticated ? "Paired" : info.fRemembered ? "Remembered" : "Nearby";
                            found.Add(new BluetoothDeviceEntry
                            {
                                Address = addr,
                                Name = string.IsNullOrWhiteSpace(info.szName) ? "(Unnamed)" : info.szName.Trim(),
                                DeviceType = "Classic BT",
                                DeviceClass = DecodeDeviceClass(info.ulClassofDevice),
                                IsConnected = info.fConnected,
                                IsPaired = info.fAuthenticated || info.fRemembered,
                                Status = status,
                                RssiDisplay = "—",
                                FirstSeen = DateTime.Now,
                                LastSeen = DateTime.Now,
                                SeenCount = 1,
                                ExtraInfo = $"CoD: 0x{info.ulClassofDevice:X6}"
                            });
                        } while (BluetoothFindNextDevice(hFind, ref info));
                    }
                    finally
                    {
                        BluetoothFindDeviceClose(hFind);
                    }
                }
            }
            catch { }

            // 2. Supplement with Windows Bluetooth / BLE PnP device registry
            if (includePnp)
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; Get-PnpDevice -Class Bluetooth -ErrorAction SilentlyContinue | Select-Object FriendlyName,Status,InstanceId | ConvertTo-Csv -NoTypeInformation\"",
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8
                    };
                    using var proc = Process.Start(psi);
                    if (proc != null)
                    {
                        string output = proc.StandardOutput.ReadToEnd();
                        if (!proc.WaitForExit(5000)) { try { proc.Kill(); } catch { } }
                        var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int i = 1; i < lines.Length; i++)
                        {
                            var cols = ParseCsvLine(lines[i]);
                            if (cols.Count < 3) continue;
                            string name = cols[0].Trim();
                            string st = cols[1].Trim();
                            string id = cols[2].Trim();

                            if (string.IsNullOrWhiteSpace(name)) continue;
                            if (name.Contains("Enumerator") || name.Contains("Adapter") || name.Contains("Protocol") || name.Contains("Generic Attribute"))
                                continue;

                            bool isBle = id.IndexOf("BTHLE", StringComparison.OrdinalIgnoreCase) >= 0;
                            string addr = ExtractMacFromInstanceId(id);

                            bool dup = found.Any(f =>
                                (!string.IsNullOrWhiteSpace(addr) && f.Address.Equals(addr, StringComparison.OrdinalIgnoreCase)) ||
                                f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                            if (dup) continue;

                            found.Add(new BluetoothDeviceEntry
                            {
                                Address = string.IsNullOrWhiteSpace(addr) ? "PnP" : addr,
                                Name = name,
                                DeviceType = isBle ? "BLE" : "Classic / PnP",
                                DeviceClass = isBle ? "Low Energy" : "Peripheral",
                                IsConnected = st.Equals("OK", StringComparison.OrdinalIgnoreCase),
                                IsPaired = true,
                                Status = st.Equals("OK", StringComparison.OrdinalIgnoreCase) ? "Active / OK" : st,
                                RssiDisplay = "—",
                                FirstSeen = DateTime.Now,
                                LastSeen = DateTime.Now,
                                SeenCount = 1,
                                ExtraInfo = id.Length > 60 ? id.Substring(0, 60) + "…" : id
                            });
                        }
                    }
                }
                catch { }
            }

            return found;
        });
    }

    public static void MergeAndPersist(Dictionary<string, BluetoothDeviceEntry> known, List<BluetoothDeviceEntry> scanResults, bool autoSave)
    {
        foreach (var d in scanResults)
        {
            string key = (!string.IsNullOrWhiteSpace(d.Address) && d.Address != "PnP")
                ? d.Address.ToUpperInvariant()
                : d.Name.ToUpperInvariant();

            if (known.TryGetValue(key, out var existing))
            {
                existing.LastSeen = DateTime.Now;
                existing.SeenCount++;
                existing.Status = d.Status;
                existing.IsConnected = d.IsConnected;
                if (existing.Name == "(Unnamed)" && d.Name != "(Unnamed)") existing.Name = d.Name;
                if (existing.DeviceClass == "Unknown" && d.DeviceClass != "Unknown") existing.DeviceClass = d.DeviceClass;
            }
            else
            {
                known[key] = d;
            }
        }

        if (autoSave)
        {
            SaveHistoryCsv(HistoryFilePath, known.Values.ToList());
        }
    }

    public static void SaveHistoryCsv(string path, List<BluetoothDeviceEntry> devices)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("Name,Address,Type,Class,Status,RSSI,FirstSeen,LastSeen,SeenCount,ExtraInfo");
            foreach (var d in devices.OrderByDescending(x => x.LastSeen))
            {
                sb.AppendLine(string.Join(",",
                    Esc(d.Name), Esc(d.Address), Esc(d.DeviceType), Esc(d.DeviceClass),
                    Esc(d.Status), Esc(d.RssiDisplay),
                    Esc(d.FirstSeen.ToString("yyyy-MM-dd HH:mm:ss")),
                    Esc(d.LastSeen.ToString("yyyy-MM-dd HH:mm:ss")),
                    d.SeenCount, Esc(d.ExtraInfo)));
            }
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
        catch { }
    }

    public static Dictionary<string, BluetoothDeviceEntry> LoadHistoryCsv()
    {
        var dict = new Dictionary<string, BluetoothDeviceEntry>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(HistoryFilePath)) return dict;
            var lines = File.ReadAllLines(HistoryFilePath, Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                var c = ParseCsvLine(lines[i]);
                if (c.Count < 9) continue;
                var entry = new BluetoothDeviceEntry
                {
                    Name = c[0],
                    Address = c[1],
                    DeviceType = c[2],
                    DeviceClass = c[3],
                    Status = c[4],
                    RssiDisplay = c[5],
                    FirstSeen = DateTime.TryParse(c[6], out var fs) ? fs : DateTime.Now,
                    LastSeen = DateTime.TryParse(c[7], out var ls) ? ls : DateTime.Now,
                    SeenCount = int.TryParse(c[8], out var sc) ? sc : 1,
                    ExtraInfo = c.Count > 9 ? c[9] : string.Empty
                };
                string key = (!string.IsNullOrWhiteSpace(entry.Address) && entry.Address != "PnP")
                    ? entry.Address.ToUpperInvariant()
                    : entry.Name.ToUpperInvariant();
                dict[key] = entry;
            }
        }
        catch { }
        return dict;
    }

    private static string FormatBtAddress(ulong addr)
    {
        byte[] bytes = BitConverter.GetBytes(addr);
        return $"{bytes[5]:X2}:{bytes[4]:X2}:{bytes[3]:X2}:{bytes[2]:X2}:{bytes[1]:X2}:{bytes[0]:X2}";
    }

    private static string ExtractMacFromInstanceId(string id)
    {
        int idx = id.IndexOf("DEV_", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0 && idx + 16 <= id.Length)
        {
            string hex = id.Substring(idx + 4, 12).ToUpperInvariant();
            if (hex.All(c => Uri.IsHexDigit(c)))
            {
                return $"{hex.Substring(0, 2)}:{hex.Substring(2, 2)}:{hex.Substring(4, 2)}:{hex.Substring(6, 2)}:{hex.Substring(8, 2)}:{hex.Substring(10, 2)}";
            }
        }
        return string.Empty;
    }

    private static string DecodeDeviceClass(uint cod)
    {
        uint major = (cod >> 8) & 0x1F;
        return major switch
        {
            1 => "Computer",
            2 => "Phone",
            3 => "LAN / AP",
            4 => "Audio / Video",
            5 => "Peripheral",
            6 => "Imaging",
            7 => "Wearable",
            8 => "Toy",
            9 => "Health",
            _ => "Unknown"
        };
    }

    private static string Esc(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes) { result.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        result.Add(sb.ToString());
        return result;
    }
}
