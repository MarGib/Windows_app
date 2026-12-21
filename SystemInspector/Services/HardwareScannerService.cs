using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using SystemInspector.Models;

namespace SystemInspector.Services;

public sealed class HardwareScannerService
{
    private const uint RSMB = 0x52534D42;
    private static readonly Guid GUID_DEVCLASS_BATTERY = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetSystemFirmwareTable(uint provider, uint id, IntPtr buffer, uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll")]
    private static extern ulong GetTickCount64();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS sps);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr devInfo, IntPtr devData, ref Guid classGuid, uint idx, ref SP_DEVICE_INTERFACE_DATA did);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr devInfo, ref SP_DEVICE_INTERFACE_DATA did, IntPtr detail, uint detailSize, out uint requiredSize, IntPtr devData);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr devInfo);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(IntPtr h, uint code, IntPtr inBuf, uint inSize, IntPtr outBuf, uint outSize, out uint returned, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr h);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public uint cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_QUERY_INFORMATION
    {
        public uint BatteryTag;
        public int InformationLevel;
        public int AtRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_INFORMATION
    {
        public uint Capabilities;
        public byte Technology;
        public byte Reserved0, Reserved1, Reserved2;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public byte[] Chemistry;
        public uint DesignedCapacity;
        public uint FullChargedCapacity;
        public uint DefaultAlert1;
        public uint DefaultAlert2;
        public uint CriticalBias;
        public uint CycleCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_WAIT_STATUS
    {
        public uint BatteryTag;
        public uint Timeout;
        public uint PowerState;
        public uint LowCapacity;
        public uint HighCapacity;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_STATUS
    {
        public uint PowerState;
        public uint Capacity;
        public uint Voltage;
        public int Rate;
    }

    public HardwareSnapshot Scan()
    {
        var sw = Stopwatch.StartNew();
        var s = new HardwareSnapshot
        {
            CapturedAt = DateTime.Now,
            Uptime = TimeSpan.FromMilliseconds(GetTickCount64())
        };

        ReadOsAndSecurity(s);
        ReadMemoryStatus(s);
        ReadCpuFromRegistry(s);
        ReadSmbios(s);
        ReadPhysicalDisksFromRegistry(s);
        s.PhysicalDisksDetailed = AdvancedCollectorsService.CollectPhysicalDisks();
        ReadVolumes(s);
        ReadGpusFromRegistry(s);
        ReadMonitorsFromRegistry(s);
        s.MonitorsDetailed = AdvancedCollectorsService.CollectMonitorsEdid();
        ReadAudioFromRegistry(s);
        ReadNetworkAdapters(s);
        ReadBattery(s);
        s.Drivers = AdvancedCollectorsService.CollectDrivers();
        s.StartupItems = AdvancedCollectorsService.CollectStartupItems();
        s.OemProductKey = AdvancedCollectorsService.ReadOemProductKey();
        BuildFlatRows(s);

        sw.Stop();
        s.ScanDuration = sw.Elapsed;
        return s;
    }

    private static void ReadOsAndSecurity(HardwareSnapshot s)
    {
        try
        {
            using var nt = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (nt != null)
            {
                string product = nt.GetValue("ProductName") as string ?? "Windows";
                string disp = nt.GetValue("DisplayVersion") as string ?? "";
                string build = nt.GetValue("CurrentBuildNumber") as string ?? "";
                string ubr = nt.GetValue("UBR")?.ToString() ?? "";
                if (int.TryParse(build, out int bn) && bn >= 22000 && product.Contains("Windows 10"))
                    product = product.Replace("Windows 10", "Windows 11");
                s.OsName = $"{product} {disp}".Trim();
                s.OsBuild = string.IsNullOrEmpty(ubr) ? build : $"{build}.{ubr}";

                if (nt.GetValue("InstallDate") is int unixSec && unixSec > 0)
                {
                    var dt = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(unixSec).ToLocalTime();
                    s.OsInstallDate = dt.ToString("yyyy-MM-dd");
                }
            }
        }
        catch { }

        try
        {
            using var sb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
            if (sb?.GetValue("UEFISecureBootEnabled") is int enabled)
            {
                s.SecureBootStatus = enabled == 1 ? "Enabled (UEFI)" : "Disabled";
                s.BootMode = "UEFI";
            }
            else
            {
                s.BootMode = "UEFI / Legacy";
            }
        }
        catch { }

        try
        {
            using var tpm = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\TPM\WMI");
            if (tpm != null)
            {
                string spec = tpm.GetValue("SpecVersion") as string ?? "";
                s.TpmInfo = !string.IsNullOrWhiteSpace(spec) ? $"TPM {spec.Split(',')[0].Trim()}" : "Present";
            }
        }
        catch
        {
            s.TpmInfo = "Unavailable (requires access)";
        }

        try
        {
            using var biosKey = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            if (biosKey != null)
            {
                s.Manufacturer = Clean(biosKey.GetValue("SystemManufacturer") as string) ?? s.Manufacturer;
                s.ProductName = Clean(biosKey.GetValue("SystemProductName") as string) ?? s.ProductName;
                s.SystemFamily = Clean(biosKey.GetValue("SystemFamily") as string) ?? s.SystemFamily;
                s.SystemSku = Clean(biosKey.GetValue("SystemSKU") as string) ?? s.SystemSku;
                s.SystemVersion = Clean(biosKey.GetValue("SystemVersion") as string) ?? s.SystemVersion;
                s.BoardManufacturer = Clean(biosKey.GetValue("BaseBoardManufacturer") as string) ?? s.BoardManufacturer;
                s.BoardProduct = Clean(biosKey.GetValue("BaseBoardProduct") as string) ?? s.BoardProduct;
                s.BoardVersion = Clean(biosKey.GetValue("BaseBoardVersion") as string) ?? s.BoardVersion;
                s.BiosVendor = Clean(biosKey.GetValue("BIOSVendor") as string) ?? s.BiosVendor;
                s.BiosVersion = Clean(biosKey.GetValue("BIOSVersion") as string) ?? s.BiosVersion;
                s.BiosReleaseDate = Clean(biosKey.GetValue("BIOSReleaseDate") as string) ?? s.BiosReleaseDate;
            }
        }
        catch { }
    }

    private static void ReadMemoryStatus(HardwareSnapshot s)
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem))
        {
            s.TotalPhysicalMemoryBytes = (long)mem.ullTotalPhys;
            s.AvailablePhysicalMemoryBytes = (long)mem.ullAvailPhys;
        }
    }

    private static void ReadCpuFromRegistry(HardwareSnapshot s)
    {
        try
        {
            using var cpu = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            if (cpu != null)
            {
                s.CpuName = (cpu.GetValue("ProcessorNameString") as string)?.Trim() ?? s.CpuName;
                s.CpuManufacturer = (cpu.GetValue("VendorIdentifier") as string)?.Trim() ?? "";
                s.CpuIdentifier = (cpu.GetValue("Identifier") as string)?.Trim() ?? "";
                if (cpu.GetValue("~MHz") is int mhz && mhz > 0)
                    s.CpuBaseMhz = (uint)mhz;
            }
        }
        catch { }
    }

    private static void ReadSmbios(HardwareSnapshot s)
    {
        try
        {
            uint size = GetSystemFirmwareTable(RSMB, 0, IntPtr.Zero, 0);
            if (size < 8) return;

            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                uint written = GetSystemFirmwareTable(RSMB, 0, buf, size);
                if (written < 8) return;

                byte[] raw = new byte[written];
                Marshal.Copy(buf, raw, 0, (int)written);

                s.SmbiosVersion = $"{raw[1]}.{raw[2]}";
                int offset = 8;
                int end = Math.Min(raw.Length, 8 + BitConverter.ToInt32(raw, 4));

                while (offset + 4 <= end)
                {
                    byte type = raw[offset];
                    byte len = raw[offset + 1];
                    if (len < 4 || offset + len > end) break;

                    int strOffset = offset + len;
                    var strings = new List<string>();
                    while (strOffset < end)
                    {
                        if (raw[strOffset] == 0)
                        {
                            strOffset++;
                            if (strings.Count == 0 && strOffset < end && raw[strOffset] == 0)
                                strOffset++;
                            break;
                        }
                        int start = strOffset;
                        while (strOffset < end && raw[strOffset] != 0) strOffset++;
                        strings.Add(Encoding.ASCII.GetString(raw, start, strOffset - start).Trim());
                        if (strOffset < end && raw[strOffset] == 0) strOffset++;
                    }

                    if (type == 127) break;

                    switch (type)
                    {
                        case 0: // BIOS
                            s.BiosVendor = FirstGood(s.BiosVendor, GetStr(raw, offset, len, 4, strings));
                            s.BiosVersion = FirstGood(s.BiosVersion, GetStr(raw, offset, len, 5, strings));
                            s.BiosReleaseDate = FirstGood(s.BiosReleaseDate, GetStr(raw, offset, len, 8, strings));
                            if (len > 0x17 && raw[offset + 0x16] != 0xFF)
                                s.EcFirmwareVersion = $"{raw[offset + 0x16]}.{raw[offset + 0x17]}";
                            break;

                        case 1: // System
                            s.Manufacturer = FirstGood(s.Manufacturer, GetStr(raw, offset, len, 4, strings));
                            s.ProductName = FirstGood(s.ProductName, GetStr(raw, offset, len, 5, strings));
                            s.SystemVersion = FirstGood(s.SystemVersion, GetStr(raw, offset, len, 6, strings));
                            s.SystemSerial = FirstGood(s.SystemSerial, GetStr(raw, offset, len, 7, strings));
                            if (len >= 0x18)
                            {
                                var uuidBytes = new byte[16];
                                Array.Copy(raw, offset + 8, uuidBytes, 0, 16);
                                s.SystemUuid = new Guid(uuidBytes).ToString().ToUpperInvariant();
                            }
                            if (len > 0x19) s.SystemSku = FirstGood(s.SystemSku, GetStr(raw, offset, len, 0x19, strings));
                            if (len > 0x1A) s.SystemFamily = FirstGood(s.SystemFamily, GetStr(raw, offset, len, 0x1A, strings));
                            break;

                        case 2: // Baseboard
                            s.BoardManufacturer = FirstGood(s.BoardManufacturer, GetStr(raw, offset, len, 4, strings));
                            s.BoardProduct = FirstGood(s.BoardProduct, GetStr(raw, offset, len, 5, strings));
                            s.BoardVersion = FirstGood(s.BoardVersion, GetStr(raw, offset, len, 6, strings));
                            s.BoardSerial = FirstGood(s.BoardSerial, GetStr(raw, offset, len, 7, strings));
                            s.BoardAssetTag = FirstGood(s.BoardAssetTag, GetStr(raw, offset, len, 8, strings));
                            break;

                        case 3: // Chassis
                            if (len > 5) s.ChassisType = MapChassis((byte)(raw[offset + 5] & 0x7F));
                            break;

                        case 4: // Processor
                            s.CpuSocket = FirstGood(s.CpuSocket, GetStr(raw, offset, len, 4, strings));
                            s.CpuManufacturer = FirstGood(s.CpuManufacturer, GetStr(raw, offset, len, 7, strings));
                            if (len >= 0x16)
                            {
                                ushort maxMhz = BitConverter.ToUInt16(raw, offset + 0x14);
                                if (maxMhz > 0 && maxMhz < 10000) s.CpuMaxMhz = maxMhz;
                            }
                            if (len >= 0x24)
                            {
                                byte cores = raw[offset + 0x23];
                                if (cores > 0) s.CpuPhysicalCores = cores;
                            }
                            break;

                        case 7: // Cache
                            string? cName = Clean(GetStr(raw, offset, len, 4, strings));
                            if (len >= 0x0B)
                            {
                                ushort installed = BitConverter.ToUInt16(raw, offset + 9);
                                if (installed > 0)
                                {
                                    bool is64K = (installed & 0x8000) != 0;
                                    int kb = (installed & 0x7FFF) * (is64K ? 64 : 1);
                                    string sizeLabel = kb >= 1024 ? $"{kb / 1024.0:0.#} MB" : $"{kb} KB";
                                    s.CpuCaches.Add($"{cName ?? "Cache"}: {sizeLabel}");
                                }
                            }
                            break;

                        case 9: // System Slots
                            s.Slots.Add(new SystemSlotInfo
                            {
                                Designation = Clean(GetStr(raw, offset, len, 4, strings)) ?? "Slot",
                                SlotType = len > 5 ? MapSlotType(raw[offset + 5]) : "Unknown",
                                Usage = len > 7 ? (raw[offset + 7] == 4 ? "In Use" : raw[offset + 7] == 3 ? "Available" : "Unknown") : "Unknown"
                            });
                            break;

                        case 16: // Physical Memory Array
                            if (len >= 0x0F)
                            {
                                uint maxKb = BitConverter.ToUInt32(raw, offset + 7);
                                if (maxKb > 0 && maxKb != 0x80000000)
                                    s.MaxMemoryCapacityMb += maxKb / 1024;
                                ushort count = BitConverter.ToUInt16(raw, offset + 0x0D);
                                if (count > 0 && count < 64) s.TotalMemorySlots += count;
                            }
                            break;

                        case 17: // Memory Device (RAM Stick)
                            if (len >= 0x15)
                            {
                                ushort sizeRaw = BitConverter.ToUInt16(raw, offset + 0x0C);
                                uint mb = 0;
                                if (sizeRaw == 0x7FFF && len >= 0x20)
                                    mb = BitConverter.ToUInt32(raw, offset + 0x1C) & 0x7FFFFFFF;
                                else if (sizeRaw != 0 && sizeRaw != 0xFFFF)
                                    mb = (sizeRaw & 0x8000) != 0 ? (uint)(sizeRaw & 0x7FFF) / 1024 : sizeRaw;

                                var stick = new RamStickInfo
                                {
                                    DeviceLocator = Clean(GetStr(raw, offset, len, 0x10, strings)) ?? $"DIMM {s.RamSticks.Count + 1}",
                                    BankLocator = Clean(GetStr(raw, offset, len, 0x11, strings)) ?? "",
                                    CapacityMb = mb,
                                    FormFactor = len > 0x0E ? MapFormFactor(raw[offset + 0x0E]) : "Unknown",
                                    MemoryType = len > 0x12 ? MapMemoryType(raw[offset + 0x12]) : "Unknown",
                                    SpeedMhz = len >= 0x17 ? BitConverter.ToUInt16(raw, offset + 0x15) : 0u,
                                    Manufacturer = len > 0x17 ? (Clean(GetStr(raw, offset, len, 0x17, strings)) ?? "Unknown") : "Unknown",
                                    SerialNumber = len > 0x18 ? (Clean(GetStr(raw, offset, len, 0x18, strings)) ?? "Unknown") : "Unknown",
                                    PartNumber = len > 0x1A ? (Clean(GetStr(raw, offset, len, 0x1A, strings)) ?? "Unknown") : "Unknown",
                                    ConfiguredSpeedMhz = len >= 0x22 ? BitConverter.ToUInt16(raw, offset + 0x20) : 0u,
                                    VoltageMv = len >= 0x28 ? BitConverter.ToUInt16(raw, offset + 0x26) : 0u
                                };
                                s.RamSticks.Add(stick);
                            }
                            break;

                        case 28: // Voltage Probe (sometimes exposes board / CMOS battery voltage!)
                            string? desc = Clean(GetStr(raw, offset, len, 4, strings));
                            double? nomV = null;
                            if (len >= 0x10)
                            {
                                ushort mv = BitConverter.ToUInt16(raw, offset + 0x0E);
                                if (mv > 0 && mv != 0x8000) nomV = mv / 1000.0;
                            }
                            s.VoltageProbes.Add(new VoltageProbeInfo
                            {
                                Description = desc ?? "Voltage Probe",
                                Location = len > 5 ? MapProbeLocation(raw[offset + 5]) : "System",
                                NominalVoltageV = nomV
                            });
                            break;
                    }

                    offset = strOffset;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        catch { }
    }

    private static void ReadPhysicalDisksFromRegistry(HardwareSnapshot s)
    {
        try
        {
            using var diskEnum = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\disk\Enum");
            if (diskEnum == null) return;
            if (diskEnum.GetValue("Count") is int count)
            {
                for (int i = 0; i < count; i++)
                {
                    if (diskEnum.GetValue(i.ToString()) is string pnp)
                    {
                        using var dev = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{pnp}");
                        string friendly = (dev?.GetValue("FriendlyName") as string)?.Trim()
                            ?? (dev?.GetValue("DeviceDesc") as string)?.Split(';').LastOrDefault()?.Trim()
                            ?? pnp;
                        string bus = pnp.StartsWith("NVME", StringComparison.OrdinalIgnoreCase) ? "NVMe"
                            : pnp.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase) ? "USB"
                            : "SATA / SCSI";
                        s.PhysicalDisksSummary.Add($"[{bus}] {friendly}");
                    }
                }
            }
        }
        catch { }
    }

    private static void ReadVolumes(HardwareSnapshot s)
    {
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (!d.IsReady) continue;
                s.Volumes.Add(new DiskVolumeInfo
                {
                    DriveLetter = d.Name.TrimEnd('\\'),
                    Label = d.VolumeLabel,
                    FileSystem = d.DriveFormat,
                    TotalBytes = d.TotalSize,
                    FreeBytes = d.TotalFreeSpace
                });
            }
        }
        catch { }
    }

    private static void ReadGpusFromRegistry(HardwareSnapshot s)
    {
        try
        {
            using var video = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (video == null) return;
            foreach (string sub in video.GetSubKeyNames())
            {
                if (!char.IsDigit(sub[0])) continue;
                using var k = video.OpenSubKey(sub);
                if (k == null) continue;
                string? desc = k.GetValue("DriverDesc") as string;
                if (string.IsNullOrWhiteSpace(desc)) continue;

                long vram = 0;
                object? qw = k.GetValue("HardwareInformation.qwMemorySize");
                if (qw is long l) vram = l;
                else if (qw is byte[] b && b.Length >= 8) vram = BitConverter.ToInt64(b, 0);
                else if (k.GetValue("HardwareInformation.MemorySize") is int i && i > 0) vram = i;
                else if (k.GetValue("HardwareInformation.MemorySize") is byte[] b4 && b4.Length >= 4) vram = BitConverter.ToUInt32(b4, 0);

                s.Gpus.Add(new GpuInfo
                {
                    Name = desc!.Trim(),
                    Manufacturer = (k.GetValue("ProviderName") as string)?.Trim() ?? "",
                    DriverVersion = (k.GetValue("DriverVersion") as string)?.Trim() ?? "",
                    DriverDate = (k.GetValue("DriverDate") as string)?.Trim() ?? "",
                    DedicatedMemoryBytes = vram,
                    DeviceId = (k.GetValue("MatchingDeviceId") as string)?.Trim() ?? ""
                });
            }
        }
        catch { }
    }

    private static void ReadMonitorsFromRegistry(HardwareSnapshot s)
    {
        try
        {
            using var disp = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY");
            if (disp == null) return;
            foreach (string model in disp.GetSubKeyNames())
            {
                using var mk = disp.OpenSubKey(model);
                if (mk == null) continue;
                foreach (string inst in mk.GetSubKeyNames())
                {
                    using var ik = mk.OpenSubKey(inst);
                    string? name = (ik?.GetValue("DeviceDesc") as string)?.Split(';').LastOrDefault()?.Trim();
                    string entry = string.IsNullOrWhiteSpace(name) ? model : $"{model} ({name})";
                    if (!s.MonitorNames.Contains(entry))
                        s.MonitorNames.Add(entry);
                }
            }
        }
        catch { }
    }

    private static void ReadAudioFromRegistry(HardwareSnapshot s)
    {
        try
        {
            using var media = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e96c-e325-11ce-bfc1-08002be10318}");
            if (media == null) return;
            foreach (string sub in media.GetSubKeyNames())
            {
                if (!char.IsDigit(sub[0])) continue;
                using var k = media.OpenSubKey(sub);
                string? desc = k?.GetValue("DriverDesc") as string;
                if (!string.IsNullOrWhiteSpace(desc) && !s.AudioDevices.Contains(desc!.Trim()))
                    s.AudioDevices.Add(desc!.Trim());
            }
        }
        catch { }
    }

    private static void ReadNetworkAdapters(HardwareSnapshot s)
    {
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var props = ni.GetIPProperties();
                string ips = string.Join(", ", props.UnicastAddresses
                    .Where(u => u.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    .Select(u => u.Address.ToString()));
                string gw = string.Join(", ", props.GatewayAddresses.Select(g => g.Address.ToString()));
                string dns = string.Join(", ", props.DnsAddresses
                    .Where(d => d.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    .Select(d => d.ToString()));
                var macBytes = ni.GetPhysicalAddress().GetAddressBytes();
                string mac = macBytes.Length > 0 ? string.Join(":", macBytes.Select(b => b.ToString("X2"))) : "—";

                s.NetworkAdapters.Add(new NetworkAdapterInfo
                {
                    Name = ni.Name,
                    Description = ni.Description,
                    Type = ni.NetworkInterfaceType.ToString(),
                    Status = ni.OperationalStatus.ToString(),
                    MacAddress = mac,
                    SpeedMbps = ni.Speed > 0 ? ni.Speed / 1_000_000 : 0,
                    IpAddresses = string.IsNullOrEmpty(ips) ? "—" : ips,
                    Gateway = string.IsNullOrEmpty(gw) ? "—" : gw,
                    DnsServers = string.IsNullOrEmpty(dns) ? "—" : dns
                });
            }
        }
        catch { }
    }

    private static void ReadBattery(HardwareSnapshot s)
    {
        if (GetSystemPowerStatus(out var sps))
            s.Battery.IsOnAc = sps.ACLineStatus == 1;

        Guid g = GUID_DEVCLASS_BATTERY;
        IntPtr hDev = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x02 | 0x10);
        if (hDev == new IntPtr(-1)) return;
        try
        {
            var did = new SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
            if (!SetupDiEnumDeviceInterfaces(hDev, IntPtr.Zero, ref g, 0, ref did)) return;

            SetupDiGetDeviceInterfaceDetail(hDev, ref did, IntPtr.Zero, 0, out uint req, IntPtr.Zero);
            if (req == 0) return;
            IntPtr det = Marshal.AllocHGlobal((int)req);
            try
            {
                Marshal.WriteInt32(det, IntPtr.Size == 8 ? 8 : 6);
                if (!SetupDiGetDeviceInterfaceDetail(hDev, ref did, det, req, out _, IntPtr.Zero)) return;
                string? path = Marshal.PtrToStringUni(IntPtr.Add(det, 4));
                if (string.IsNullOrWhiteSpace(path)) return;

                IntPtr h = CreateFile(path!, 0xC0000000u, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
                if (h == new IntPtr(-1))
                    h = CreateFile(path!, 0x80000000u, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
                if (h == new IntPtr(-1)) return;
                try
                {
                    IntPtr inT = Marshal.AllocHGlobal(4);
                    IntPtr outT = Marshal.AllocHGlobal(4);
                    uint tag = 0;
                    try
                    {
                        Marshal.WriteInt32(inT, 0);
                        if (DeviceIoControl(h, 0x00294040, inT, 4, outT, 4, out _, IntPtr.Zero))
                            tag = (uint)Marshal.ReadInt32(outT);
                    }
                    finally { Marshal.FreeHGlobal(inT); Marshal.FreeHGlobal(outT); }
                    if (tag == 0) return;

                    s.Battery.Present = true;
                    // Query BATTERY_INFORMATION
                    var bqi = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = 0 };
                    int qiSz = Marshal.SizeOf<BATTERY_QUERY_INFORMATION>();
                    int biSz = Marshal.SizeOf<BATTERY_INFORMATION>();
                    IntPtr qiPtr = Marshal.AllocHGlobal(qiSz);
                    IntPtr biPtr = Marshal.AllocHGlobal(biSz);
                    try
                    {
                        Marshal.StructureToPtr(bqi, qiPtr, false);
                        if (DeviceIoControl(h, 0x00294044, qiPtr, (uint)qiSz, biPtr, (uint)biSz, out _, IntPtr.Zero))
                        {
                            var bi = Marshal.PtrToStructure<BATTERY_INFORMATION>(biPtr);
                            s.Battery.DesignMwh = bi.DesignedCapacity;
                            s.Battery.FullMwh = bi.FullChargedCapacity;
                            s.Battery.CycleCount = bi.CycleCount;
                            s.Battery.Chemistry = bi.Chemistry != null ? Encoding.ASCII.GetString(bi.Chemistry).Trim('\0', ' ') : "";
                        }
                    }
                    finally { Marshal.FreeHGlobal(qiPtr); Marshal.FreeHGlobal(biPtr); }

                    // Query BATTERY_STATUS
                    var ws = new BATTERY_WAIT_STATUS { BatteryTag = tag };
                    IntPtr wsPtr = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_WAIT_STATUS>());
                    IntPtr bsPtr = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_STATUS>());
                    try
                    {
                        Marshal.StructureToPtr(ws, wsPtr, false);
                        if (DeviceIoControl(h, 0x0029404C, wsPtr, (uint)Marshal.SizeOf<BATTERY_WAIT_STATUS>(), bsPtr, (uint)Marshal.SizeOf<BATTERY_STATUS>(), out _, IntPtr.Zero))
                        {
                            var bs = Marshal.PtrToStructure<BATTERY_STATUS>(bsPtr);
                            s.Battery.RemainingMwh = bs.Capacity;
                            s.Battery.VoltageMv = bs.Voltage == 0xFFFFFFFF ? 0 : bs.Voltage;
                            s.Battery.RateMw = bs.Rate == int.MinValue ? 0 : bs.Rate;
                        }
                    }
                    finally { Marshal.FreeHGlobal(wsPtr); Marshal.FreeHGlobal(bsPtr); }

                    s.Battery.Name = QueryBatStr(h, tag, 4) ?? "Battery";
                    s.Battery.Manufacturer = QueryBatStr(h, tag, 6) ?? "Unknown";
                    s.Battery.Serial = QueryBatStr(h, tag, 8) ?? "Unknown";
                }
                finally { CloseHandle(h); }
            }
            finally { Marshal.FreeHGlobal(det); }
        }
        finally { SetupDiDestroyDeviceInfoList(hDev); }
    }

    private static string? QueryBatStr(IntPtr h, uint tag, int level)
    {
        var bqi = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = level };
        IntPtr iPtr = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_QUERY_INFORMATION>());
        IntPtr oPtr = Marshal.AllocHGlobal(256);
        try
        {
            Marshal.StructureToPtr(bqi, iPtr, false);
            if (!DeviceIoControl(h, 0x00294044, iPtr, (uint)Marshal.SizeOf<BATTERY_QUERY_INFORMATION>(), oPtr, 256, out uint ret, IntPtr.Zero) || ret == 0)
                return null;
            return Marshal.PtrToStringUni(oPtr)?.Trim('\0', ' ');
        }
        finally { Marshal.FreeHGlobal(iPtr); Marshal.FreeHGlobal(oPtr); }
    }

    private static void BuildFlatRows(HardwareSnapshot s)
    {
        void Add(string cat, string comp, string name, string val, string hint = "")
        {
            if (string.IsNullOrWhiteSpace(val)) return;
            s.AllRows.Add(new HardwarePropertyRow { Category = cat, Component = comp, Name = name, Value = val, SearchHint = hint });
        }

        // System
        Add("System", "Computer", "Computer Name", s.ComputerName, "hostname pc");
        Add("System", "Computer", "Manufacturer", s.Manufacturer, "brand oem");
        Add("System", "Computer", "Model / Product Name", s.ProductName, "laptop model");
        Add("System", "Computer", "Series / Family", s.SystemFamily);
        Add("System", "Computer", "SKU", s.SystemSku);
        Add("System", "Computer", "Serial Number", s.SystemSerial, "sn service tag");
        Add("System", "Computer", "UUID", s.SystemUuid);
        Add("System", "Computer", "Chassis Type", s.ChassisType);
        Add("System", "OS", "Operating System", $"{s.OsName} (build {s.OsBuild})", "windows");
        Add("System", "OS", "Architecture", s.Architecture);
        Add("System", "OS", "Install Date", s.OsInstallDate);
        Add("System", "OS", "Uptime", $"{(int)s.Uptime.TotalDays}d {s.Uptime.Hours}h {s.Uptime.Minutes}m");
        Add("System", "Security", "Boot Mode / Secure Boot", $"{s.BootMode} / {s.SecureBootStatus}");
        Add("System", "Security", "TPM", s.TpmInfo);

        // BIOS & CMOS
        Add("BIOS", "Firmware", "BIOS Vendor", s.BiosVendor);
        Add("BIOS", "Firmware", "BIOS Version", s.BiosVersion);
        Add("BIOS", "Firmware", "BIOS Release Date", s.BiosReleaseDate);
        Add("BIOS", "Firmware", "EC Firmware Version", s.EcFirmwareVersion);
        Add("BIOS", "Firmware", "SMBIOS Version", s.SmbiosVersion);
        if (s.VoltageProbes.Count > 0)
        {
            foreach (var vp in s.VoltageProbes)
                Add("BIOS", "Voltage Probe", vp.Description, vp.NominalVoltageV.HasValue ? $"{vp.NominalVoltageV:0.00} V ({vp.Location})" : vp.Location, "cmos battery voltage");
        }
        else
        {
            Add("BIOS", "CMOS / RTC Battery", "Voltage / Level", "Not exposed by OEM firmware / ACPI (standard on most Windows laptops)", "cmos bios battery cr2032");
        }

        // Motherboard
        Add("Motherboard", "Mainboard", "Manufacturer", s.BoardManufacturer);
        Add("Motherboard", "Mainboard", "Model / Product", s.BoardProduct);
        Add("Motherboard", "Mainboard", "Version", s.BoardVersion);
        Add("Motherboard", "Mainboard", "Serial Number", s.BoardSerial, "sn");
        Add("Motherboard", "Mainboard", "Asset Tag", s.BoardAssetTag);
        foreach (var slot in s.Slots)
            Add("Motherboard", "Slot", slot.Designation, $"{slot.SlotType} ({slot.Usage})", "pcie m2 expansion");

        // CPU
        Add("CPU", "Processor", "Model", s.CpuName, "cpu processor");
        Add("CPU", "Processor", "Manufacturer", s.CpuManufacturer);
        Add("CPU", "Processor", "Socket", s.CpuSocket);
        Add("CPU", "Processor", "Cores / Threads", $"{(s.CpuPhysicalCores > 0 ? s.CpuPhysicalCores.ToString() : "—")} / {s.CpuLogicalThreads}");
        Add("CPU", "Processor", "Base / Max Clock", $"{s.CpuBaseMhz} MHz / {(s.CpuMaxMhz > 0 ? s.CpuMaxMhz + " MHz" : "—")}");
        Add("CPU", "Processor", "Identifier", s.CpuIdentifier);
        foreach (var c in s.CpuCaches)
            Add("CPU", "Cache", "Cache", c, "l1 l2 l3");

        // RAM
        Add("RAM", "Summary", "Total Installed", $"{s.TotalRamGb:0.0} GB (Available: {s.AvailablePhysicalMemoryBytes / (1024.0 * 1024 * 1024):0.0} GB)", "memory");
        if (s.MaxMemoryCapacityMb > 0)
            Add("RAM", "Summary", "Max Supported / Slots", $"{s.MaxMemoryCapacityMb / 1024.0:0.#} GB / {s.TotalMemorySlots} slots");
        foreach (var stick in s.RamSticks)
        {
            if (!stick.IsPopulated)
            {
                Add("RAM", stick.DeviceLocator, "Status", "Empty slot");
                continue;
            }
            Add("RAM", stick.DeviceLocator, "Capacity / Type", $"{stick.CapacityGb:0.#} GB {stick.MemoryType} ({stick.FormFactor})", "memory dimm sodimm");
            Add("RAM", stick.DeviceLocator, "Speed (Rated / Configured)", $"{stick.SpeedMhz} / {(stick.ConfiguredSpeedMhz > 0 ? stick.ConfiguredSpeedMhz : stick.SpeedMhz)} MT/s");
            Add("RAM", stick.DeviceLocator, "Manufacturer / Part No.", $"{stick.Manufacturer} • {stick.PartNumber}", "ram model upgrade");
            Add("RAM", stick.DeviceLocator, "Serial Number", stick.SerialNumber, "sn");
            if (stick.VoltageMv > 0)
                Add("RAM", stick.DeviceLocator, "Voltage", $"{stick.VoltageMv / 1000.0:0.00} V ({stick.VoltageMv} mV)");
        }

        // Storage
        if (s.PhysicalDisksDetailed.Count > 0)
        {
            foreach (var d in s.PhysicalDisksDetailed)
                Add("Storage", $"PhysicalDrive{d.Index}", $"{d.BusType} Drive", $"{d.Model} • S/N: {d.SerialNumber} • FW: {d.Firmware}", "ssd hdd nvme sata serial");
        }
        else
        {
            for (int i = 0; i < s.PhysicalDisksSummary.Count; i++)
                Add("Storage", $"Disk #{i + 1}", "Physical Drive", s.PhysicalDisksSummary[i], "ssd hdd nvme sata");
        }
        foreach (var v in s.Volumes)
            Add("Storage", v.DriveLetter, $"{(string.IsNullOrWhiteSpace(v.Label) ? "Volume" : v.Label)} ({v.FileSystem})",
                $"{v.TotalGb:0.0} GB total • {v.FreeGb:0.0} GB free ({v.UsedPercent:0}% used)", "partition drive");

        // GPU & Displays
        foreach (var g in s.Gpus)
        {
            Add("GPU & Display", g.Name, "Driver", $"{g.DriverVersion} ({g.DriverDate})", "graphics video");
            if (g.DedicatedMemoryBytes > 0)
                Add("GPU & Display", g.Name, "Dedicated VRAM", $"{g.VramGb:0.0} GB");
            Add("GPU & Display", g.Name, "PNP Device ID", g.DeviceId);
        }
        if (s.MonitorsDetailed.Count > 0)
        {
            foreach (var m in s.MonitorsDetailed)
                Add("GPU & Display", "Monitor (EDID)", $"{m.ManufacturerCode} {m.ModelName}", $"{m.Resolution} • {m.DiagonalInches} • {m.Manufactured}", "screen panel edid");
        }
        else
        {
            foreach (var m in s.MonitorNames)
                Add("GPU & Display", "Monitor", "Display", m, "screen panel");
        }

        // Drivers (key summary count + individual rows searchable!)
        foreach (var drv in s.Drivers)
            Add("Drivers", drv.ClassName, drv.DeviceName, $"v{drv.Version} ({drv.Date}) • {drv.Provider} • {drv.InfPath}", "driver inf sys update");

        // OEM Windows Key (MSDM)
        if (!string.IsNullOrWhiteSpace(s.OemProductKey))
            Add("System", "License", "OEM BIOS Key (MSDM)", s.OemProductKey, "windows license product key");

        // Network
        foreach (var n in s.NetworkAdapters)
        {
            Add("Network", n.Name, "Adapter", $"{n.Description} [{n.Type}, {n.Status}]", "wifi ethernet lan");
            Add("Network", n.Name, "MAC / Speed", $"{n.MacAddress} • {(n.SpeedMbps > 0 ? n.SpeedMbps + " Mbps" : "—")}");
            Add("Network", n.Name, "IP / Gateway / DNS", $"IP: {n.IpAddresses} | GW: {n.Gateway} | DNS: {n.DnsServers}");
        }

        // Audio
        foreach (var a in s.AudioDevices)
            Add("Audio", "Audio Controller", "Device", a, "sound speaker microphone");

        // Battery
        if (s.Battery.Present)
        {
            Add("Battery", s.Battery.Name, "Health / Wear", $"{s.Battery.HealthPercent:0.0}% health • {s.Battery.WearPercent:0.0}% wear");
            Add("Battery", s.Battery.Name, "Capacity (Full / Design)", $"{s.Battery.FullMwh:N0} / {s.Battery.DesignMwh:N0} mWh");
            Add("Battery", s.Battery.Name, "Manufacturer / Serial", $"{s.Battery.Manufacturer} • S/N: {s.Battery.Serial}");
            Add("Battery", s.Battery.Name, "Chemistry / Cycles", $"{s.Battery.Chemistry} • {(s.Battery.CycleCount > 0 ? s.Battery.CycleCount.ToString() : "—")} cycles");
            Add("Battery", s.Battery.Name, "Voltage / Power", $"{s.Battery.VoltageMv / 1000.0:0.00} V • {Math.Abs(s.Battery.RateMw) / 1000.0:0.0} W");
        }
        else
        {
            Add("Battery", "Power", "Battery", "No physical battery detected (AC desktop / VM)");
        }
    }

    private static string? GetStr(byte[] raw, int start, int len, int fieldOffset, List<string> strings)
    {
        if (fieldOffset >= len) return null;
        int idx = raw[start + fieldOffset];
        if (idx <= 0 || idx > strings.Count) return null;
        return Clean(strings[idx - 1]);
    }

    private static string FirstGood(string current, string? candidate) =>
        !string.IsNullOrWhiteSpace(candidate) ? candidate! : current;

    private static string? Clean(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        string t = s!.Trim();
        string l = t.ToLowerInvariant();
        if (l is "to be filled by o.e.m." or "default string" or "system serial number" or "not specified" or "unknown" or "none" or "n/a" or "0" or "invalid")
            return null;
        return t;
    }

    private static string MapChassis(byte c) => c switch
    {
        3 or 4 or 5 or 6 or 7 or 15 or 16 => "Desktop",
        8 => "Portable",
        9 => "Laptop",
        10 => "Notebook",
        13 => "All-in-One",
        14 => "Sub Notebook",
        30 => "Tablet",
        31 => "Convertible (2-in-1)",
        32 => "Detachable",
        35 => "Mini PC",
        _ => $"Type #{c}"
    };

    private static string MapMemoryType(byte t) => t switch
    {
        20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4",
        27 => "LPDDR", 28 => "LPDDR2", 29 => "LPDDR3", 30 => "LPDDR4",
        34 => "DDR5", 35 => "LPDDR5", _ => $"RAM ({t})"
    };

    private static string MapFormFactor(byte f) => f switch
    {
        9 => "DIMM",
        11 => "Soldered (Row of chips)",
        12 => "SODIMM (Upgradeable)",
        13 => "SRIMM",
        15 => "FB-DIMM",
        16 => "Soldered / Onboard",
        _ => $"FF #{f}"
    };

    private static string MapSlotType(byte t) => t switch
    {
        0xA5 => "PCIe", 0xA6 => "PCIe x1", 0xA8 => "PCIe x4", 0xAA => "PCIe x8",
        0xAB => "PCIe x16", 0xB1 => "PCIe Gen3", 0xB6 => "PCIe Gen4", 0xB7 => "M.2 Socket",
        _ => $"Slot #{t}"
    };

    private static string MapProbeLocation(byte b) => (b & 0x1F) switch
    {
        3 => "Processor", 5 => "System Unit", 7 => "Motherboard", 10 => "Power Unit", _ => "System"
    };
}
