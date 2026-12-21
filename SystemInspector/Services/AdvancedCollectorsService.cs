using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;
using SystemInspector.Models;

namespace SystemInspector.Services;

public static class AdvancedCollectorsService
{
    private const uint MSDM = 0x4D53444D; // 'MSDM'

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetSystemFirmwareTable(uint provider, uint id, IntPtr buffer, uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(IntPtr h, uint code, IntPtr inBuf, uint inSize, IntPtr outBuf, uint outSize, out uint returned, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr h);

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint LowDateTime;
        public uint HighDateTime;
        public ulong ToUInt64() => ((ulong)HighDateTime << 32) | LowDateTime;
    }

    private static ulong _lastIdle;
    private static ulong _lastKernel;
    private static ulong _lastUser;

    public static double ReadCpuUsagePercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            return 0;

        ulong i = idle.ToUInt64();
        ulong k = kernel.ToUInt64();
        ulong u = user.ToUInt64();

        ulong di = i - _lastIdle;
        ulong dk = k - _lastKernel;
        ulong du = u - _lastUser;

        _lastIdle = i;
        _lastKernel = k;
        _lastUser = u;

        ulong total = dk + du;
        if (total == 0) return 0;
        double busy = (double)(total - di) / total * 100.0;
        return Math.Max(0, Math.Min(100, busy));
    }

    public static string ReadOemProductKey()
    {
        try
        {
            uint size = GetSystemFirmwareTable(MSDM, 0, IntPtr.Zero, 0);
            if (size < 56) return string.Empty;

            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                uint written = GetSystemFirmwareTable(MSDM, 0, buf, size);
                if (written < 56) return string.Empty;

                byte[] raw = new byte[written];
                Marshal.Copy(buf, raw, 0, (int)written);
                uint dataLen = BitConverter.ToUInt32(raw, 52);
                if (56 + dataLen > raw.Length || dataLen == 0) return string.Empty;

                return Encoding.ASCII.GetString(raw, 56, (int)dataLen).Trim('\0', ' ');
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { return string.Empty; }
    }

    public static List<DriverInfo> CollectDrivers()
    {
        var list = new List<DriverInfo>();
        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string infDir = Path.Combine(winDir, "INF");

        try
        {
            using var classRoot = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class");
            if (classRoot == null) return list;

            foreach (string guid in classRoot.GetSubKeyNames())
            {
                using var ck = classRoot.OpenSubKey(guid);
                if (ck == null) continue;
                string className = (ck.GetValue("Class") as string)?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(className)) continue;

                // Focus on key hardware classes for high signal
                string[] interested =
                {
                    "Display", "Net", "Bluetooth", "MEDIA", "DiskDrive", "SCSIAdapter",
                    "USB", "HIDClass", "Camera", "Image", "Monitor", "System", "Keyboard", "Mouse", "Battery"
                };
                if (!interested.Any(x => string.Equals(x, className, StringComparison.OrdinalIgnoreCase)))
                    continue;

                foreach (string sub in ck.GetSubKeyNames())
                {
                    if (sub.Length == 0 || !char.IsDigit(sub[0])) continue;
                    using var dk = ck.OpenSubKey(sub);
                    if (dk == null) continue;

                    string name = (dk.GetValue("DriverDesc") as string)?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    string version = (dk.GetValue("DriverVersion") as string)?.Trim() ?? "";
                    string date = (dk.GetValue("DriverDate") as string)?.Trim() ?? "";
                    string provider = (dk.GetValue("ProviderName") as string)?.Trim() ?? "";
                    string infName = (dk.GetValue("InfPath") as string)?.Trim() ?? "";

                    string fullPath = string.Empty;
                    if (!string.IsNullOrWhiteSpace(infName))
                    {
                        string candidate = Path.Combine(infDir, infName);
                        if (File.Exists(candidate))
                            fullPath = candidate;
                    }

                    // Avoid exact duplicates inside same class
                    if (list.Any(d => d.ClassName == className && d.DeviceName == name && d.Version == version))
                        continue;

                    list.Add(new DriverInfo
                    {
                        ClassName = className,
                        DeviceName = name,
                        Provider = provider,
                        Version = version,
                        Date = date,
                        InfPath = infName,
                        FullFilePath = fullPath
                    });
                }
            }
        }
        catch { }

        return list.OrderBy(d => d.ClassName).ThenBy(d => d.DeviceName).ToList();
    }

    public static List<MonitorEdidInfo> CollectMonitorsEdid()
    {
        var result = new List<MonitorEdidInfo>();
        try
        {
            using var dispRoot = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY");
            if (dispRoot == null) return result;

            foreach (string mfg in dispRoot.GetSubKeyNames())
            {
                using var mk = dispRoot.OpenSubKey(mfg);
                if (mk == null) continue;

                foreach (string inst in mk.GetSubKeyNames())
                {
                    using var dp = mk.OpenSubKey($@"{inst}\Device Parameters");
                    if (dp?.GetValue("EDID") is not byte[] edid || edid.Length < 128) continue;

                    // 3-letter PNP manufacturer ID
                    int mCode = (edid[8] << 8) | edid[9];
                    char c1 = (char)(((mCode >> 10) & 0x1F) + 'A' - 1);
                    char c2 = (char)(((mCode >> 5) & 0x1F) + 'A' - 1);
                    char c3 = (char)((mCode & 0x1F) + 'A' - 1);
                    string pnp = $"{c1}{c2}{c3}";

                    int week = edid[16];
                    int year = 1990 + edid[17];
                    int wCm = edid[21];
                    int hCm = edid[22];
                    string diag = (wCm > 0 && hCm > 0)
                        ? $"{Math.Sqrt(wCm * wCm + hCm * hCm) / 2.54:0.0}\""
                        : "—";

                    string model = string.Empty;
                    string res = string.Empty;

                    // Detailed timing descriptor #1 (native resolution)
                    int hActive = edid[56] | ((edid[58] & 0xF0) << 4);
                    int vActive = edid[59] | ((edid[61] & 0xF0) << 4);
                    if (hActive > 0 && vActive > 0)
                        res = $"{hActive}×{vActive}";

                    // Scan descriptors 54, 72, 90, 108 for monitor name (0xFC)
                    for (int off = 54; off <= 108; off += 18)
                    {
                        if (off + 18 > edid.Length) break;
                        if (edid[off] == 0 && edid[off + 1] == 0 && edid[off + 2] == 0 && edid[off + 3] == 0xFC)
                        {
                            model = Encoding.ASCII.GetString(edid, off + 5, 13).Trim('\0', '\n', '\r', ' ');
                            break;
                        }
                    }

                    string entryKey = $"{pnp}-{model}-{res}";
                    if (result.Any(m => $"{m.ManufacturerCode}-{m.ModelName}-{m.Resolution}" == entryKey))
                        continue;

                    result.Add(new MonitorEdidInfo
                    {
                        ManufacturerCode = pnp,
                        ModelName = string.IsNullOrWhiteSpace(model) ? mfg : model,
                        Resolution = string.IsNullOrWhiteSpace(res) ? "—" : res,
                        DiagonalInches = diag,
                        Manufactured = year >= 2000 ? $"{year} (W{week})" : "—"
                    });
                }
            }
        }
        catch { }
        return result;
    }

    public static List<PhysicalDiskDetail> CollectPhysicalDisks()
    {
        var result = new List<PhysicalDiskDetail>();
        const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;

        for (int i = 0; i < 8; i++)
        {
            IntPtr h = CreateFile($@"\\.\PhysicalDrive{i}", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == new IntPtr(-1)) continue;

            try
            {
                // STORAGE_PROPERTY_QUERY: PropertyId=0 (StorageDeviceProperty), QueryType=0 (PropertyStandardQuery)
                IntPtr inBuf = Marshal.AllocHGlobal(12);
                IntPtr outBuf = Marshal.AllocHGlobal(1024);
                try
                {
                    Marshal.WriteInt32(inBuf, 0, 0);
                    Marshal.WriteInt32(inBuf, 4, 0);
                    Marshal.WriteInt32(inBuf, 8, 0);

                    if (DeviceIoControl(h, IOCTL_STORAGE_QUERY_PROPERTY, inBuf, 12, outBuf, 1024, out uint ret, IntPtr.Zero) && ret >= 36)
                    {
                        byte[] raw = new byte[ret];
                        Marshal.Copy(outBuf, raw, 0, (int)ret);

                        uint vendorOff = BitConverter.ToUInt32(raw, 12);
                        uint prodOff = BitConverter.ToUInt32(raw, 16);
                        uint revOff = BitConverter.ToUInt32(raw, 20);
                        uint serOff = BitConverter.ToUInt32(raw, 24);
                        byte bus = raw[28];

                        string vendor = ReadAsciiZ(raw, vendorOff);
                        string prod = ReadAsciiZ(raw, prodOff);
                        string rev = ReadAsciiZ(raw, revOff);
                        string ser = ReadAsciiZ(raw, serOff);

                        result.Add(new PhysicalDiskDetail
                        {
                            Index = i,
                            Model = $"{vendor} {prod}".Trim(),
                            BusType = MapBusType(bus),
                            Firmware = rev,
                            SerialNumber = ser
                        });
                    }
                }
                finally { Marshal.FreeHGlobal(inBuf); Marshal.FreeHGlobal(outBuf); }
            }
            finally { CloseHandle(h); }
        }
        return result;
    }

    public static List<StartupItemInfo> CollectStartupItems()
    {
        var list = new List<StartupItemInfo>();
        ReadRunKey(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKCU (User)", list);
        ReadRunKey(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM (All)", list);
        return list;
    }

    private static void ReadRunKey(RegistryKey root, string path, string scope, List<StartupItemInfo> list)
    {
        try
        {
            using var key = root.OpenSubKey(path, false);
            if (key == null) return;
            foreach (string name in key.GetValueNames())
            {
                string cmd = key.GetValue(name)?.ToString()?.Trim() ?? "";
                if (string.IsNullOrEmpty(cmd)) continue;
                list.Add(new StartupItemInfo
                {
                    Scope = scope,
                    Name = name,
                    Command = cmd,
                    ExecutablePath = ExtractExePath(cmd)
                });
            }
        }
        catch { }
    }

    private static string ExtractExePath(string cmd)
    {
        cmd = cmd.Trim();
        if (cmd.StartsWith("\""))
        {
            int end = cmd.IndexOf('"', 1);
            if (end > 1) return cmd.Substring(1, end - 1);
        }
        int sp = cmd.IndexOf(' ');
        return sp > 0 ? cmd.Substring(0, sp) : cmd;
    }

    public static Task<List<WifiNetworkInfo>> ScanWifiNetworksAsync()
    {
        return Task.Run(() =>
        {
            var networks = new List<WifiNetworkInfo>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "wlan show networks mode=bssid",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using var proc = Process.Start(psi);
                if (proc == null) return networks;
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(4000);

                WifiNetworkInfo? current = null;
                foreach (string rawLine in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = rawLine.Trim();
                    if (line.StartsWith("SSID ", StringComparison.OrdinalIgnoreCase) && !line.StartsWith("BSSID", StringComparison.OrdinalIgnoreCase))
                    {
                        int colon = line.IndexOf(':');
                        string ssid = colon >= 0 ? line.Substring(colon + 1).Trim() : "";
                        current = new WifiNetworkInfo { Ssid = string.IsNullOrWhiteSpace(ssid) ? "(Hidden Network)" : ssid };
                        networks.Add(current);
                    }
                    else if (current != null)
                    {
                        int colon = line.IndexOf(':');
                        if (colon < 0) continue;
                        string key = line.Substring(0, colon).Trim().ToLowerInvariant();
                        string val = line.Substring(colon + 1).Trim();

                        if (key.Contains("auth") || key.Contains("uwierz")) current.Auth = val;
                        else if (key.Contains("signal") || key.Contains("sygna")) { if (string.IsNullOrEmpty(current.Signal)) current.Signal = val; }
                        else if (key.Contains("radio") || key.Contains("typ radia")) { if (string.IsNullOrEmpty(current.RadioType)) current.RadioType = val; }
                        else if (key.Contains("channel") || key.Contains("kana")) { if (string.IsNullOrEmpty(current.Channel)) current.Channel = val; }
                    }
                }
            }
            catch { }
            return networks;
        });
    }

    private static string ReadAsciiZ(byte[] raw, uint offset)
    {
        if (offset == 0 || offset >= raw.Length) return string.Empty;
        int end = (int)offset;
        while (end < raw.Length && raw[end] != 0) end++;
        return Encoding.ASCII.GetString(raw, (int)offset, end - (int)offset).Trim();
    }

    private static string MapBusType(byte b) => b switch
    {
        1 => "SCSI", 3 => "ATA", 7 => "USB", 11 => "SATA", 17 => "NVMe", 18 => "Virtual", _ => $"Bus #{b}"
    };
}
