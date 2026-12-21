using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using BatteryHealthMonitor.Models;
using Microsoft.Win32;

namespace BatteryHealthMonitor.Services;

public sealed class DeviceIdentityService
{
    private const uint RSMB = 0x52534D42; // 'RSMB' signature

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetSystemFirmwareTable(
        uint FirmwareTableProviderSignature,
        uint FirmwareTableID,
        IntPtr pFirmwareTableBuffer,
        uint BufferSize);

    private DeviceIdentityInfo? _cachedLiveIdentity;

    public DeviceIdentityInfo GetDeviceIdentity()
    {
        if (_cachedLiveIdentity != null)
            return _cachedLiveIdentity;

        var info = new DeviceIdentityInfo
        {
            ComputerName = Environment.MachineName,
            OsDescription = ReadOsFriendlyName()
        };

        // 1. Read reliable hardware info from Registry (HKLM\HARDWARE\DESCRIPTION\System\BIOS)
        ReadFromRegistry(info);

        // 2. Enrich with raw SMBIOS table (Serial Numbers, SKU, Chassis, Type 22 Portable Battery)
        TryReadSmbios(info);

        _cachedLiveIdentity = info;
        return info;
    }

    public DeviceIdentityInfo CreateDemoDeviceIdentity()
    {
        return new DeviceIdentityInfo
        {
            ComputerName = "LAPTOP-DEMO-PRO",
            Manufacturer = "LENOVO",
            ProductName = "21CBCTO1WW",
            SystemFamily = "ThinkPad X1 Carbon Gen 10",
            SystemSku = "LENOVO_MT_21CB_BU_Think_FM_ThinkPad X1 Carbon Gen 10",
            SystemVersion = "ThinkPad X1 Carbon Gen 10",
            SystemSerialNumber = "PF3XDEMO",
            ChassisType = "Laptop / Notebook",
            BaseBoardManufacturer = "LENOVO",
            BaseBoardProduct = "21CBCTO1WW",
            BaseBoardVersion = "SDK0T76530 WIN",
            BaseBoardSerialNumber = "L1HF329DEMO",
            BiosVendor = "LENOVO",
            BiosVersion = "N3AET81W (1.46)",
            BiosReleaseDate = "18.11.2025",
            OsDescription = ReadOsFriendlyName(),
            SmbiosBatteryName = "L21M4PF0",
            SmbiosBatteryManufacturer = "SMP",
            SmbiosBatterySerial = "4281",
            SmbiosBatteryLocation = "Wewnętrzna (główna)",
            SmbiosBatteryChemistry = "Li-Ion Polymer",
            SmbiosBatteryManufactureDate = "14.03.2024",
            SmbiosBatteryDesignVoltageMv = 15480,
            SmbiosBatteryDesignCapacityMwh = 57000
        };
    }

    private static void ReadFromRegistry(DeviceIdentityInfo info)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            if (key == null) return;

            info.Manufacturer = Clean(key.GetValue("SystemManufacturer") as string) ?? info.Manufacturer;
            info.ProductName = Clean(key.GetValue("SystemProductName") as string) ?? info.ProductName;
            info.SystemFamily = Clean(key.GetValue("SystemFamily") as string) ?? info.SystemFamily;
            info.SystemSku = Clean(key.GetValue("SystemSKU") as string) ?? info.SystemSku;
            info.SystemVersion = Clean(key.GetValue("SystemVersion") as string) ?? info.SystemVersion;

            info.BaseBoardManufacturer = Clean(key.GetValue("BaseBoardManufacturer") as string) ?? info.BaseBoardManufacturer;
            info.BaseBoardProduct = Clean(key.GetValue("BaseBoardProduct") as string) ?? info.BaseBoardProduct;
            info.BaseBoardVersion = Clean(key.GetValue("BaseBoardVersion") as string) ?? info.BaseBoardVersion;

            info.BiosVendor = Clean(key.GetValue("BIOSVendor") as string) ?? info.BiosVendor;
            info.BiosVersion = Clean(key.GetValue("BIOSVersion") as string) ?? info.BiosVersion;
            info.BiosReleaseDate = Clean(key.GetValue("BIOSReleaseDate") as string) ?? info.BiosReleaseDate;
        }
        catch
        {
            // Ignore registry permission errors gracefully
        }
    }

    private static string ReadOsFriendlyName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key != null)
            {
                string product = key.GetValue("ProductName") as string ?? "Windows";
                string displayVer = key.GetValue("DisplayVersion") as string ?? "";
                string build = key.GetValue("CurrentBuildNumber") as string ?? "";
                string ubr = key.GetValue("UBR")?.ToString() ?? "";

                if (int.TryParse(build, out int buildNum) && buildNum >= 22000 && product.Contains("Windows 10"))
                    product = product.Replace("Windows 10", "Windows 11");

                string fullBuild = string.IsNullOrEmpty(ubr) ? build : $"{build}.{ubr}";
                return $"{product} {displayVer} (build {fullBuild})".Trim();
            }
        }
        catch { }
        return Environment.OSVersion.VersionString;
    }

    private static void TryReadSmbios(DeviceIdentityInfo info)
    {
        try
        {
            uint size = GetSystemFirmwareTable(RSMB, 0, IntPtr.Zero, 0);
            if (size < 8) return;

            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                uint written = GetSystemFirmwareTable(RSMB, 0, buffer, size);
                if (written < 8) return;

                byte[] raw = new byte[written];
                Marshal.Copy(buffer, raw, 0, (int)written);

                // RawSMBIOSData header is 8 bytes: Used20CallingMethod(1), Major(1), Minor(1), DmiRevision(1), Length(4)
                int offset = 8;
                int end = Math.Min(raw.Length, 8 + BitConverter.ToInt32(raw, 4));

                while (offset + 4 <= end)
                {
                    byte type = raw[offset];
                    byte length = raw[offset + 1];
                    if (length < 4 || offset + length > end)
                        break;

                    // Parse trailing null-terminated string table
                    int strOffset = offset + length;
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

                        int strStart = strOffset;
                        while (strOffset < end && raw[strOffset] != 0)
                            strOffset++;

                        string s = Encoding.ASCII.GetString(raw, strStart, strOffset - strStart).Trim();
                        strings.Add(s);
                        if (strOffset < end && raw[strOffset] == 0)
                            strOffset++;
                    }

                    // Move past double-null terminator if needed
                    if (type == 127) // End-of-table
                        break;

                    switch (type)
                    {
                        case 1: // System Information
                            info.Manufacturer = FirstGood(info.Manufacturer, GetStr(raw, offset, length, 4, strings));
                            info.ProductName = FirstGood(info.ProductName, GetStr(raw, offset, length, 5, strings));
                            info.SystemVersion = FirstGood(info.SystemVersion, GetStr(raw, offset, length, 6, strings));
                            info.SystemSerialNumber = FirstGood(info.SystemSerialNumber, GetStr(raw, offset, length, 7, strings));
                            if (length > 0x19)
                                info.SystemSku = FirstGood(info.SystemSku, GetStr(raw, offset, length, 0x19, strings));
                            if (length > 0x1A)
                                info.SystemFamily = FirstGood(info.SystemFamily, GetStr(raw, offset, length, 0x1A, strings));
                            break;

                        case 2: // Baseboard Information
                            info.BaseBoardManufacturer = FirstGood(info.BaseBoardManufacturer, GetStr(raw, offset, length, 4, strings));
                            info.BaseBoardProduct = FirstGood(info.BaseBoardProduct, GetStr(raw, offset, length, 5, strings));
                            info.BaseBoardVersion = FirstGood(info.BaseBoardVersion, GetStr(raw, offset, length, 6, strings));
                            info.BaseBoardSerialNumber = FirstGood(info.BaseBoardSerialNumber, GetStr(raw, offset, length, 7, strings));
                            break;

                        case 3: // System Enclosure / Chassis
                            if (length > 5)
                            {
                                byte chassisCode = (byte)(raw[offset + 5] & 0x7F);
                                info.ChassisType = MapChassisType(chassisCode);
                            }
                            break;

                        case 22: // Portable Battery
                            info.SmbiosBatteryLocation ??= Clean(GetStr(raw, offset, length, 4, strings));
                            info.SmbiosBatteryManufacturer ??= Clean(GetStr(raw, offset, length, 5, strings));
                            info.SmbiosBatteryManufactureDate ??= Clean(GetStr(raw, offset, length, 6, strings));
                            info.SmbiosBatterySerial ??= Clean(GetStr(raw, offset, length, 7, strings));
                            info.SmbiosBatteryName ??= Clean(GetStr(raw, offset, length, 8, strings));
                            if (length > 9)
                                info.SmbiosBatteryChemistry ??= MapBatteryChemistry(raw[offset + 9]);
                            if (length >= 12)
                            {
                                ushort cap = BitConverter.ToUInt16(raw, offset + 10);
                                byte mult = length > 0x15 && raw[offset + 0x15] > 0 ? raw[offset + 0x15] : (byte)1;
                                if (cap > 0)
                                    info.SmbiosBatteryDesignCapacityMwh ??= (uint)(cap * mult);
                            }
                            if (length >= 14)
                            {
                                ushort volt = BitConverter.ToUInt16(raw, offset + 12);
                                if (volt > 0)
                                    info.SmbiosBatteryDesignVoltageMv ??= volt;
                            }
                            break;
                    }

                    offset = strOffset;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            // SMBIOS may be restricted in some environments; Registry fallback remains valid
        }
    }

    private static string? GetStr(byte[] raw, int structStart, int structLen, int fieldOffset, List<string> strings)
    {
        if (fieldOffset >= structLen) return null;
        int idx = raw[structStart + fieldOffset];
        if (idx <= 0 || idx > strings.Count) return null;
        return Clean(strings[idx - 1]);
    }

    private static string FirstGood(string current, string? candidate)
    {
        if (!string.IsNullOrWhiteSpace(candidate))
            return candidate;
        return current;
    }

    private static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string trimmed = value.Trim();
        string lower = trimmed.ToLowerInvariant();
        if (lower is "to be filled by o.e.m." or "default string" or "system serial number"
            or "not specified" or "unknown" or "none" or "n/a" or "0" or "invalid")
            return null;
        return trimmed;
    }

    private static string MapChassisType(byte code) => code switch
    {
        3 or 4 or 5 or 6 or 7 or 15 or 16 => "Komputer stacjonarny (Desktop)",
        8 => "Przenośny (Portable)",
        9 => "Laptop",
        10 => "Notebook",
        11 => "Urządzenie przenośne (Handheld)",
        13 => "All-in-One",
        14 => "Sub Notebook",
        30 => "Tablet",
        31 => "Laptop konwertowalny (2-w-1)",
        32 => "Odłączany (Detachable)",
        35 => "Mini PC",
        _ => $"Inny (kod SMBIOS: {code})"
    };

    private static string? MapBatteryChemistry(byte code) => code switch
    {
        3 => "Kwasowo-ołowiowa (Lead Acid)",
        4 => "Niklowo-kadmowa (NiCd)",
        5 => "Niklowo-metalowo-wodorkowa (NiMH)",
        6 => "Litowo-jonowa (Li-Ion)",
        7 => "Cynkowo-powietrzna",
        8 => "Litowo-polimerowa (Li-Po)",
        _ => null
    };
}
