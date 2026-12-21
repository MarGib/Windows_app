using System;
using System.Collections.Generic;

namespace BatteryHealthMonitor.Models;

public sealed class BatteryDeviceInfo
{
    public int Index { get; set; }
    public string DevicePath { get; set; } = string.Empty;
    public string DeviceName { get; set; } = "Bateria";
    public string Manufacturer { get; set; } = "Nieznany";
    public string SerialNumber { get; set; } = "Nieznany";
    public string Chemistry { get; set; } = "Nieznana";
    public string UniqueId { get; set; } = string.Empty;
    public string? CompatiblePartNumber { get; set; }
    public string? CompatibilityNote { get; set; }
    public DateTime? ManufactureDate { get; set; }

    public uint Capabilities { get; set; }
    public byte Technology { get; set; } // 0 = non-rechargeable, 1 = rechargeable
    public bool IsSystemBattery { get; set; }
    public bool IsRelativeCapacity { get; set; }

    /// <summary>Design capacity in mWh (or relative units).</summary>
    public uint DesignCapacityMwh { get; set; }

    /// <summary>Last full charged capacity in mWh.</summary>
    public uint FullChargedCapacityMwh { get; set; }

    /// <summary>Current remaining capacity in mWh.</summary>
    public uint RemainingCapacityMwh { get; set; }

    /// <summary>Current voltage in mV.</summary>
    public uint VoltageMv { get; set; }

    /// <summary>
    /// Current rate in mW. Positive = charging, negative = discharging, 0 = idle.
    /// </summary>
    public int RateMw { get; set; }

    /// <summary>Cycle count (0 if unsupported or unavailable).</summary>
    public uint CycleCount { get; set; }

    /// <summary>Battery temperature in Celsius (null if not exposed by firmware/driver).</summary>
    public double? TemperatureC { get; set; }

    /// <summary>Estimated seconds remaining reported by battery driver (0xFFFFFFFF if unknown).</summary>
    public uint EstimatedTimeSeconds { get; set; }

    /// <summary>Default low capacity alert threshold in mWh.</summary>
    public uint DefaultAlert1Mwh { get; set; }

    /// <summary>Default warning capacity alert threshold in mWh.</summary>
    public uint DefaultAlert2Mwh { get; set; }

    /// <summary>Power state flags from BATTERY_STATUS.</summary>
    public uint PowerStateFlags { get; set; }

    public bool IsPowerOnline => (PowerStateFlags & 0x00000001) != 0;
    public bool IsDischarging => (PowerStateFlags & 0x00000002) != 0;
    public bool IsCharging => (PowerStateFlags & 0x00000004) != 0;
    public bool IsCritical => (PowerStateFlags & 0x00000008) != 0;

    public double HealthPercent =>
        DesignCapacityMwh > 0
            ? Math.Clamp((double)FullChargedCapacityMwh / DesignCapacityMwh * 100.0, 0.0, 120.0)
            : 0.0;

    public double WearPercent =>
        DesignCapacityMwh > 0
            ? Math.Clamp(100.0 - HealthPercent, 0.0, 100.0)
            : 0.0;

    /// <summary>How many percent longer a brand-new battery would run compared to current max capacity.</summary>
    public double NewBatteryRuntimeGainPercent =>
        FullChargedCapacityMwh > 0 && DesignCapacityMwh > FullChargedCapacityMwh
            ? ((double)DesignCapacityMwh / FullChargedCapacityMwh - 1.0) * 100.0
            : 0.0;

    public double ChargePercent =>
        FullChargedCapacityMwh > 0
            ? Math.Clamp((double)RemainingCapacityMwh / FullChargedCapacityMwh * 100.0, 0.0, 100.0)
            : 0.0;

    public double VoltageV => VoltageMv / 1000.0;
    public double DesignCapacityWh => DesignCapacityMwh / 1000.0;
    public double FullChargedCapacityWh => FullChargedCapacityMwh / 1000.0;
    public double PowerWatts => Math.Abs(RateMw) / 1000.0;
    public double CurrentMa => VoltageMv > 0 ? Math.Abs(RateMw) * 1000.0 / VoltageMv : 0.0;

    /// <summary>Best human-readable battery model identifier for replacement lookup.</summary>
    public string BestModelIdentifier
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(CompatiblePartNumber))
                return CompatiblePartNumber.Trim();
            if (!string.IsNullOrWhiteSpace(DeviceName) && !DeviceName.StartsWith("Bateria #", StringComparison.OrdinalIgnoreCase))
                return DeviceName.Trim();
            if (!string.IsNullOrWhiteSpace(UniqueId))
                return UniqueId.Trim();
            return "Nieznany model baterii";
        }
    }

    public string DisplayModelWithSource =>
        !string.IsNullOrWhiteSpace(CompatiblePartNumber)
            ? $"{CompatiblePartNumber} ({DeviceName})"
            : BestModelIdentifier;

    public string PowerStateDisplay
    {
        get
        {
            if (IsCritical) return "Krytycznie niski poziom";
            if (IsCharging) return "Ładowanie";
            if (IsDischarging) return "Rozładowywanie";
            if (IsPowerOnline) return "Podłączona (nie ładuje / pełna)";
            return "Bezczynna";
        }
    }
}

public sealed class PowerSchemeInfo
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public sealed class CpuPowerInfo
{
    public uint Number { get; set; }
    public uint MaxMhz { get; set; }
    public uint CurrentMhz { get; set; }
    public uint MhzLimit { get; set; }
    public uint MaxIdleState { get; set; }
    public uint CurrentIdleState { get; set; }
}

public sealed class SystemPowerCapabilitiesInfo
{
    public bool PowerButtonPresent { get; set; }
    public bool SleepButtonPresent { get; set; }
    public bool LidPresent { get; set; }
    public bool SystemS1 { get; set; }
    public bool SystemS2 { get; set; }
    public bool SystemS3 { get; set; }
    public bool SystemS4 { get; set; }
    public bool SystemS5 { get; set; }
    public bool HiberFilePresent { get; set; }
    public bool FullWake { get; set; }
    public bool VideoDimPresent { get; set; }
    public bool ApmPresent { get; set; }
    public bool UpsPresent { get; set; }
    public bool ThermalControl { get; set; }
    public bool ProcessorThrottle { get; set; }
    public byte ProcessorMinThrottle { get; set; }
    public byte ProcessorMaxThrottle { get; set; }
    public bool FastSystemS4 { get; set; }
    public bool AoAc { get; set; } // Modern Standby (Connected Standby)
    public bool SystemBatteriesPresent { get; set; }
    public bool BatteriesAreShortTerm { get; set; }
}

public sealed class DeviceIdentityInfo
{
    public string ComputerName { get; set; } = Environment.MachineName;
    public string Manufacturer { get; set; } = "Nieznany";
    public string ProductName { get; set; } = "Nieznany";
    public string SystemFamily { get; set; } = string.Empty;
    public string SystemSku { get; set; } = string.Empty;
    public string SystemVersion { get; set; } = string.Empty;
    public string SystemSerialNumber { get; set; } = "Nieznany";
    public string ChassisType { get; set; } = "Nieznany";

    public string BaseBoardManufacturer { get; set; } = "Nieznany";
    public string BaseBoardProduct { get; set; } = "Nieznany";
    public string BaseBoardVersion { get; set; } = string.Empty;
    public string BaseBoardSerialNumber { get; set; } = string.Empty;

    public string BiosVendor { get; set; } = "Nieznany";
    public string BiosVersion { get; set; } = "Nieznana";
    public string BiosReleaseDate { get; set; } = string.Empty;

    public string OsDescription { get; set; } = Environment.OSVersion.VersionString;

    // Extra SMBIOS Type 22 Portable Battery fields (if populated by OEM)
    public string? SmbiosBatteryName { get; set; }
    public string? SmbiosBatteryManufacturer { get; set; }
    public string? SmbiosBatterySerial { get; set; }
    public string? SmbiosBatteryLocation { get; set; }
    public string? SmbiosBatteryChemistry { get; set; }
    public string? SmbiosBatteryManufactureDate { get; set; }
    public uint? SmbiosBatteryDesignVoltageMv { get; set; }
    public uint? SmbiosBatteryDesignCapacityMwh { get; set; }

    public string FullDeviceDisplay
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Manufacturer) && Manufacturer != "Nieznany")
                parts.Add(Manufacturer.Trim());
            if (!string.IsNullOrWhiteSpace(ProductName) && ProductName != "Nieznany")
                parts.Add(ProductName.Trim());
            if (parts.Count == 0)
                return ComputerName;
            return string.Join(" ", parts);
        }
    }

    public string BuildReplacementSearchQuery(BatteryDeviceInfo? battery)
    {
        var terms = new List<string>();
        if (!string.IsNullOrWhiteSpace(Manufacturer) && Manufacturer != "Nieznany")
            terms.Add(Manufacturer.Trim());

        if (!string.IsNullOrWhiteSpace(SystemFamily))
            terms.Add(SystemFamily.Trim());
        else if (!string.IsNullOrWhiteSpace(ProductName) && ProductName != "Nieznany")
            terms.Add(ProductName.Trim());

        if (battery != null && !string.IsNullOrWhiteSpace(battery.BestModelIdentifier) &&
            !battery.BestModelIdentifier.StartsWith("Nieznany", StringComparison.OrdinalIgnoreCase))
        {
            string cleanModel = battery.BestModelIdentifier.Replace(" (Demo)", "", StringComparison.OrdinalIgnoreCase).Trim();
            if (!string.IsNullOrWhiteSpace(cleanModel))
                terms.Add(cleanModel);
        }
        else if (!string.IsNullOrWhiteSpace(SmbiosBatteryName))
        {
            terms.Add(SmbiosBatteryName.Trim());
        }

        terms.Add("bateria zamiennik");
        return string.Join(" ", terms.Distinct(StringComparer.OrdinalIgnoreCase));
    }
}

public sealed class SystemPowerSummary
{
    public DateTime CapturedAt { get; set; } = DateTime.Now;
    public bool IsSimulated { get; set; }
    public bool HasPhysicalBattery { get; set; }
    public string? StatusMessage { get; set; }
    public DeviceIdentityInfo DeviceIdentity { get; set; } = new();

    public byte AcLineStatus { get; set; } // 0 = Offline, 1 = Online, 255 = Unknown
    public byte BatteryFlag { get; set; }
    public byte BatteryLifePercent { get; set; } // 0-100, 255 = unknown
    public byte SystemStatusFlag { get; set; } // 1 = Battery Saver on
    public uint BatteryLifeTimeSeconds { get; set; } // 0xFFFFFFFF = unknown
    public uint BatteryFullLifeTimeSeconds { get; set; } // 0xFFFFFFFF = unknown

    public bool IsOnAcPower => AcLineStatus == 1;
    public bool IsBatterySaverOn => SystemStatusFlag == 1;

    public string AcLineDisplay => AcLineStatus switch
    {
        1 => "Zasilacz sieciowy (AC)",
        0 => "Praca na baterii (DC)",
        _ => "Nieznany"
    };

    public string ActivePowerSchemeName { get; set; } = "Nieznany";
    public List<PowerSchemeInfo> PowerSchemes { get; set; } = new();
    public SystemPowerCapabilitiesInfo Capabilities { get; set; } = new();
    public List<CpuPowerInfo> CpuPowerInfos { get; set; } = new();
    public List<BatteryDeviceInfo> Batteries { get; set; } = new();

    public uint TotalDesignCapacityMwh
    {
        get
        {
            uint sum = 0;
            foreach (var b in Batteries) sum += b.DesignCapacityMwh;
            return sum;
        }
    }

    public uint TotalFullChargedCapacityMwh
    {
        get
        {
            uint sum = 0;
            foreach (var b in Batteries) sum += b.FullChargedCapacityMwh;
            return sum;
        }
    }

    public uint TotalRemainingCapacityMwh
    {
        get
        {
            uint sum = 0;
            foreach (var b in Batteries) sum += b.RemainingCapacityMwh;
            return sum;
        }
    }

    public int TotalRateMw
    {
        get
        {
            int sum = 0;
            foreach (var b in Batteries) sum += b.RateMw;
            return sum;
        }
    }

    public double OverallHealthPercent =>
        TotalDesignCapacityMwh > 0
            ? Math.Clamp((double)TotalFullChargedCapacityMwh / TotalDesignCapacityMwh * 100.0, 0.0, 120.0)
            : 0.0;

    public double OverallWearPercent =>
        TotalDesignCapacityMwh > 0
            ? Math.Clamp(100.0 - OverallHealthPercent, 0.0, 100.0)
            : 0.0;

    /// <summary>How many percent longer a brand-new battery would last compared to current max capacity.</summary>
    public double NewBatteryRuntimeGainPercent =>
        TotalFullChargedCapacityMwh > 0 && TotalDesignCapacityMwh > TotalFullChargedCapacityMwh
            ? ((double)TotalDesignCapacityMwh / TotalFullChargedCapacityMwh - 1.0) * 100.0
            : 0.0;

    public string NewBatteryComparisonText
    {
        get
        {
            if (TotalDesignCapacityMwh == 0 || TotalFullChargedCapacityMwh == 0)
                return "Brak danych o pojemności.";

            double fullWh = TotalFullChargedCapacityMwh / 1000.0;
            double designWh = TotalDesignCapacityMwh / 1000.0;
            double gain = NewBatteryRuntimeGainPercent;

            if (gain < 0.5)
                return $"Bateria ma praktycznie pełną pojemność projektową ({fullWh:0.0} Wh / {designWh:0.0} Wh).";

            return $"Z {fullWh:0.0} Wh na {designWh:0.0} Wh — nowa bateria działałaby o ok. {gain:0.#}% dłużej niż teraz.";
        }
    }

    public double OverallChargePercent =>
        TotalFullChargedCapacityMwh > 0
            ? Math.Clamp((double)TotalRemainingCapacityMwh / TotalFullChargedCapacityMwh * 100.0, 0.0, 100.0)
            : (BatteryLifePercent <= 100 ? BatteryLifePercent : 0.0);

    public uint MaxCycleCount
    {
        get
        {
            uint max = 0;
            foreach (var b in Batteries)
                if (b.CycleCount > max) max = b.CycleCount;
            return max;
        }
    }

    public double? AverageVoltageV
    {
        get
        {
            if (Batteries.Count == 0) return null;
            double sum = 0;
            int count = 0;
            foreach (var b in Batteries)
            {
                if (b.VoltageMv > 0)
                {
                    sum += b.VoltageV;
                    count++;
                }
            }
            return count > 0 ? sum / count : null;
        }
    }

    public double? MaxTemperatureC
    {
        get
        {
            double? max = null;
            foreach (var b in Batteries)
            {
                if (b.TemperatureC.HasValue && (!max.HasValue || b.TemperatureC > max))
                    max = b.TemperatureC;
            }
            return max;
        }
    }
}

public sealed class BatteryHistoryPoint
{
    public DateTime Date { get; set; }
    public uint FullChargeCapacityMwh { get; set; }
    public uint DesignCapacityMwh { get; set; }
    public double HealthPercent =>
        DesignCapacityMwh > 0
            ? Math.Clamp((double)FullChargeCapacityMwh / DesignCapacityMwh * 100.0, 0.0, 120.0)
            : 0.0;
    public double WearPercent => Math.Clamp(100.0 - HealthPercent, 0.0, 100.0);
    public string DateLabel => Date.ToString("dd.MM.yyyy");
}

public sealed class PowerUsageEntry
{
    public DateTime Timestamp { get; set; }
    public TimeSpan Duration { get; set; }
    public string State { get; set; } = string.Empty;
    public string PowerSource { get; set; } = string.Empty;
    public double StartCapacityPercent { get; set; }
    public double EnergyMwh { get; set; }
    public string TimestampLabel => Timestamp.ToString("dd.MM.yyyy HH:mm");
    public string DurationLabel =>
        Duration.TotalHours >= 1
            ? $"{(int)Duration.TotalHours} godz. {Duration.Minutes} min"
            : $"{Duration.Minutes} min {Duration.Seconds} s";
}

public sealed class BatteryReportData
{
    public bool IsLoaded { get; set; }
    public bool IsSimulated { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? ReportTime { get; set; }
    public string ComputerName { get; set; } = Environment.MachineName;
    public string SystemProductName { get; set; } = string.Empty;
    public string BiosVersion { get; set; } = string.Empty;
    public string OsBuild { get; set; } = Environment.OSVersion.VersionString;
    public string ConnectedStandby { get; set; } = "Nieznane";

    public TimeSpan? EstimatedActiveRuntimeFull { get; set; }
    public TimeSpan? EstimatedActiveRuntimeDesign { get; set; }
    public TimeSpan? EstimatedStandbyRuntimeFull { get; set; }
    public TimeSpan? EstimatedStandbyRuntimeDesign { get; set; }

    public List<BatteryHistoryPoint> CapacityHistory { get; set; } = new();
    public List<PowerUsageEntry> RecentUsage { get; set; } = new();
}

public sealed class RuntimeEstimate
{
    public string Scenario { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double PowerWatts { get; set; }
    public TimeSpan EstimatedRemaining { get; set; }
    public TimeSpan EstimatedFromFull { get; set; }
    public TimeSpan EstimatedFromDesign { get; set; }
    public string RemainingLabel => FormatDuration(EstimatedRemaining);
    public string FromFullLabel => FormatDuration(EstimatedFromFull);
    public string FromDesignLabel => FormatDuration(EstimatedFromDesign);
    public string PowerLabel => $"{PowerWatts:0.0} W";

    public static string FormatDuration(TimeSpan span)
    {
        if (span <= TimeSpan.Zero || span.TotalHours > 999)
            return "—";
        int totalHours = (int)span.TotalHours;
        return totalHours > 0
            ? $"{totalHours} godz. {span.Minutes} min"
            : $"{Math.Max(1, span.Minutes)} min";
    }
}

public sealed class DegradationForecast
{
    public double? MonthlyLossMwh { get; set; }
    public double? YearlyWearPercent { get; set; }
    public double? MonthsTo80Percent { get; set; }
    public DateTime? ProjectedDateAt80Percent { get; set; }
    public string Summary { get; set; } = "Brak wystarczających danych historycznych do wyznaczenia trendu.";
}

public sealed class PowerSample
{
    public DateTime Timestamp { get; set; }
    public double PowerWatts { get; set; }
    public double SignedWatts { get; set; }
    public double ChargePercent { get; set; }
    public double VoltageV { get; set; }
}

public sealed class DiagnosticTip
{
    public string Severity { get; set; } = "Info"; // Ok, Info, Warning, Critical
    public string BadgeText => Severity switch
    {
        "Critical" => "KRYTYCZNE",
        "Warning" => "UWAGA",
        "Ok" => "DOBRY STAN",
        _ => "WSKAZÓWKA"
    };
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public sealed class HealthAssessment
{
    public double Score { get; set; }
    public string Grade { get; set; } = "Brak danych";
    public string Summary { get; set; } = string.Empty;
    public string AccentHex { get; set; } = "#22C55E";
    public List<RuntimeEstimate> RuntimeEstimates { get; set; } = new();
    public TimeSpan? TimeToFullCharge { get; set; }
    public DegradationForecast Degradation { get; set; } = new();
    public List<DiagnosticTip> Tips { get; set; } = new();
}
