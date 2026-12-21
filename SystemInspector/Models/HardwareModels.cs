using System;
using System.Collections.Generic;

namespace SystemInspector.Models;

public sealed class HardwarePropertyRow
{
    public string Category { get; set; } = string.Empty;
    public string Component { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string SearchHint { get; set; } = string.Empty;

    public string SearchableText => $"{Category} {Component} {Name} {Value} {SearchHint}".ToLowerInvariant();
}

public sealed class RamStickInfo
{
    public string DeviceLocator { get; set; } = "—";
    public string BankLocator { get; set; } = string.Empty;
    public uint CapacityMb { get; set; }
    public string MemoryType { get; set; } = "Unknown";
    public string FormFactor { get; set; } = "Unknown";
    public uint SpeedMhz { get; set; }
    public uint ConfiguredSpeedMhz { get; set; }
    public string Manufacturer { get; set; } = "Unknown";
    public string PartNumber { get; set; } = "Unknown";
    public string SerialNumber { get; set; } = "Unknown";
    public uint VoltageMv { get; set; }

    public double CapacityGb => CapacityMb / 1024.0;
    public bool IsPopulated => CapacityMb > 0;
}

public sealed class DiskVolumeInfo
{
    public string DriveLetter { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string FileSystem { get; set; } = string.Empty;
    public long TotalBytes { get; set; }
    public long FreeBytes { get; set; }
    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);
    public double TotalGb => TotalBytes / (1024.0 * 1024.0 * 1024.0);
    public double FreeGb => FreeBytes / (1024.0 * 1024.0 * 1024.0);
    public double UsedPercent => TotalBytes > 0 ? UsedBytes * 100.0 / TotalBytes : 0.0;
}

public sealed class GpuInfo
{
    public string Name { get; set; } = "Unknown";
    public string Manufacturer { get; set; } = string.Empty;
    public string DriverVersion { get; set; } = string.Empty;
    public string DriverDate { get; set; } = string.Empty;
    public long DedicatedMemoryBytes { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public double VramGb => DedicatedMemoryBytes / (1024.0 * 1024.0 * 1024.0);
}

public sealed class NetworkAdapterInfo
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string MacAddress { get; set; } = string.Empty;
    public long SpeedMbps { get; set; }
    public string IpAddresses { get; set; } = string.Empty;
    public string Gateway { get; set; } = string.Empty;
    public string DnsServers { get; set; } = string.Empty;
}

public sealed class SystemSlotInfo
{
    public string Designation { get; set; } = string.Empty;
    public string SlotType { get; set; } = string.Empty;
    public string Usage { get; set; } = string.Empty;
}

public sealed class VoltageProbeInfo
{
    public string Description { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public double? NominalVoltageV { get; set; }
}

public sealed class BatteryBriefInfo
{
    public bool Present { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Serial { get; set; } = string.Empty;
    public string Chemistry { get; set; } = string.Empty;
    public uint DesignMwh { get; set; }
    public uint FullMwh { get; set; }
    public uint RemainingMwh { get; set; }
    public uint VoltageMv { get; set; }
    public uint CycleCount { get; set; }
    public int RateMw { get; set; }
    public bool IsOnAc { get; set; }
    public double HealthPercent => DesignMwh > 0 ? Math.Min(120, (double)FullMwh / DesignMwh * 100.0) : 0;
    public double WearPercent => DesignMwh > 0 ? Math.Max(0, 100.0 - HealthPercent) : 0;
    public double ChargePercent => FullMwh > 0 ? Math.Min(100, (double)RemainingMwh / FullMwh * 100.0) : 0;
}

public sealed class DriverInfo
{
    public string ClassName { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string InfPath { get; set; } = string.Empty;
    public string FullFilePath { get; set; } = string.Empty;
    public bool HasOpenablePath => !string.IsNullOrWhiteSpace(FullFilePath);
    public string SearchableText => $"{ClassName} {DeviceName} {Provider} {Version} {InfPath} {FullFilePath}".ToLowerInvariant();
}

public sealed class MonitorEdidInfo
{
    public string ManufacturerCode { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string Resolution { get; set; } = string.Empty;
    public string DiagonalInches { get; set; } = string.Empty;
    public string Manufactured { get; set; } = string.Empty;
}

public sealed class PhysicalDiskDetail
{
    public int Index { get; set; }
    public string Model { get; set; } = string.Empty;
    public string BusType { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string Firmware { get; set; } = string.Empty;
    public string Summary => $"[#{Index} {BusType}] {Model}" +
        (!string.IsNullOrWhiteSpace(SerialNumber) ? $" • S/N: {SerialNumber}" : "") +
        (!string.IsNullOrWhiteSpace(Firmware) ? $" • FW: {Firmware}" : "");
}

public sealed class StartupItemInfo
{
    public string Scope { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
}

public sealed class WifiNetworkInfo
{
    public string Ssid { get; set; } = string.Empty;
    public string Signal { get; set; } = string.Empty;
    public string Auth { get; set; } = string.Empty;
    public string RadioType { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
}

public sealed class HardwareSnapshot
{
    public DateTime CapturedAt { get; set; } = DateTime.Now;
    public TimeSpan ScanDuration { get; set; }

    // System & OS
    public string ComputerName { get; set; } = Environment.MachineName;
    public string UserName { get; set; } = Environment.UserName;
    public string Manufacturer { get; set; } = "—";
    public string ProductName { get; set; } = "—";
    public string SystemFamily { get; set; } = string.Empty;
    public string SystemSku { get; set; } = string.Empty;
    public string SystemVersion { get; set; } = string.Empty;
    public string SystemSerial { get; set; } = "—";
    public string SystemUuid { get; set; } = string.Empty;
    public string ChassisType { get; set; } = "—";
    public string OsName { get; set; } = "Windows";
    public string OsBuild { get; set; } = string.Empty;
    public string OsInstallDate { get; set; } = string.Empty;
    public string Architecture { get; set; } = Environment.Is64BitOperatingSystem ? "x64 (64-bit)" : "x86 (32-bit)";
    public TimeSpan Uptime { get; set; }

    // BIOS / UEFI / Security
    public string BiosVendor { get; set; } = "—";
    public string BiosVersion { get; set; } = "—";
    public string BiosReleaseDate { get; set; } = string.Empty;
    public string SmbiosVersion { get; set; } = "—";
    public string EcFirmwareVersion { get; set; } = string.Empty;
    public string BootMode { get; set; } = "—";
    public string SecureBootStatus { get; set; } = "—";
    public string TpmInfo { get; set; } = "—";

    // Motherboard
    public string BoardManufacturer { get; set; } = "—";
    public string BoardProduct { get; set; } = "—";
    public string BoardVersion { get; set; } = string.Empty;
    public string BoardSerial { get; set; } = string.Empty;
    public string BoardAssetTag { get; set; } = string.Empty;

    // CPU
    public string CpuName { get; set; } = "—";
    public string CpuManufacturer { get; set; } = string.Empty;
    public string CpuSocket { get; set; } = string.Empty;
    public int CpuLogicalThreads { get; set; } = Environment.ProcessorCount;
    public int CpuPhysicalCores { get; set; }
    public uint CpuBaseMhz { get; set; }
    public uint CpuMaxMhz { get; set; }
    public string CpuIdentifier { get; set; } = string.Empty;
    public List<string> CpuCaches { get; set; } = new();

    // RAM summary
    public long TotalPhysicalMemoryBytes { get; set; }
    public long AvailablePhysicalMemoryBytes { get; set; }
    public uint MaxMemoryCapacityMb { get; set; }
    public int TotalMemorySlots { get; set; }
    public List<RamStickInfo> RamSticks { get; set; } = new();

    // Subsystems
    public List<DiskVolumeInfo> Volumes { get; set; } = new();
    public List<string> PhysicalDisksSummary { get; set; } = new();
    public List<GpuInfo> Gpus { get; set; } = new();
    public List<NetworkAdapterInfo> NetworkAdapters { get; set; } = new();
    public List<SystemSlotInfo> Slots { get; set; } = new();
    public List<VoltageProbeInfo> VoltageProbes { get; set; } = new();
    public List<string> AudioDevices { get; set; } = new();
    public List<string> MonitorNames { get; set; } = new();
    public List<MonitorEdidInfo> MonitorsDetailed { get; set; } = new();
    public List<PhysicalDiskDetail> PhysicalDisksDetailed { get; set; } = new();
    public List<DriverInfo> Drivers { get; set; } = new();
    public List<StartupItemInfo> StartupItems { get; set; } = new();
    public string OemProductKey { get; set; } = string.Empty;
    public BatteryBriefInfo Battery { get; set; } = new();

    public double TotalRamGb => TotalPhysicalMemoryBytes / (1024.0 * 1024.0 * 1024.0);
    public double UsedRamGb => Math.Max(0, TotalPhysicalMemoryBytes - AvailablePhysicalMemoryBytes) / (1024.0 * 1024.0 * 1024.0);
    public double RamUsagePercent => TotalPhysicalMemoryBytes > 0
        ? (TotalPhysicalMemoryBytes - AvailablePhysicalMemoryBytes) * 100.0 / TotalPhysicalMemoryBytes
        : 0.0;

    // Flattened searchable inventory
    public List<HardwarePropertyRow> AllRows { get; set; } = new();
}
