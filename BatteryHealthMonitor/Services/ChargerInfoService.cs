using System;
using BatteryHealthMonitor.Models;

namespace BatteryHealthMonitor.Services;

public sealed class ChargerTelemetryInfo
{
    public bool IsConnected { get; set; }
    public bool IsCharging { get; set; }
    public double ChargePowerWatts { get; set; }
    public double VoltageV { get; set; }
    public double CurrentMa { get; set; }
    public double CurrentA => CurrentMa / 1000.0;
    public TimeSpan? TimeTo80Percent { get; set; }
    public TimeSpan? TimeTo100Percent { get; set; }
    public string PowerTierLabel { get; set; } = string.Empty;
    public string ChargerNote { get; set; } = string.Empty;
}

public static class ChargerInfoService
{
    /// <summary>
    /// Computes detailed live charger and charging telemetry from Win32 ACPI battery status.
    /// Note: Standard Windows ACPI/IOCTL does not expose the raw USB-PD contract or wall-brick serial,
    /// so charger wattage tier is classified transparently from measured net power into the battery.
    /// </summary>
    public static ChargerTelemetryInfo Analyze(SystemPowerSummary summary)
    {
        var info = new ChargerTelemetryInfo
        {
            IsConnected = summary.IsOnAcPower,
            IsCharging = summary.IsOnAcPower && summary.TotalRateMw > 250,
            VoltageV = summary.AverageVoltageV ?? 0.0,
            ChargePowerWatts = Math.Abs(summary.TotalRateMw) / 1000.0
        };

        if (info.VoltageV > 1.0 && info.ChargePowerWatts > 0.05)
        {
            info.CurrentMa = info.ChargePowerWatts * 1000.0 / info.VoltageV;
        }

        if (!info.IsConnected)
        {
            info.PowerTierLabel = LocalizationService.T("DcSource");
            info.ChargerNote = "Windows ACPI";
            return info;
        }

        if (info.IsCharging)
        {
            // Classify observed battery charging rate (excludes live laptop consumption)
            if (info.ChargePowerWatts >= 45.0)
                info.PowerTierLabel = LocalizationService.IsEnglish ? "Fast Charge (65W+ class)" : "Szybkie ładowanie (klasa 65W+)";
            else if (info.ChargePowerWatts >= 25.0)
                info.PowerTierLabel = LocalizationService.IsEnglish ? "Fast / Standard (45–65W class)" : "Szybkie / Standard (klasa 45–65W)";
            else if (info.ChargePowerWatts >= 12.0)
                info.PowerTierLabel = LocalizationService.IsEnglish ? "Standard Charge" : "Standardowe ładowanie";
            else
                info.PowerTierLabel = LocalizationService.IsEnglish ? "Slow / Trickle Charge" : "Wolne / podtrzymujące";

            // Time to 80% (linear CC phase)
            double target80Mwh = summary.TotalFullChargedCapacityMwh * 0.80;
            if (summary.TotalRemainingCapacityMwh < target80Mwh && summary.TotalRateMw > 500)
            {
                double missingWh80 = (target80Mwh - summary.TotalRemainingCapacityMwh) / 1000.0;
                info.TimeTo80Percent = TimeSpan.FromHours(missingWh80 / info.ChargePowerWatts * 1.05);
            }

            // Time to 100% (with CC/CV taper above 80%)
            if (summary.TotalRemainingCapacityMwh < summary.TotalFullChargedCapacityMwh && summary.TotalRateMw > 500)
            {
                double missingWh100 = (summary.TotalFullChargedCapacityMwh - summary.TotalRemainingCapacityMwh) / 1000.0;
                double taper = summary.OverallChargePercent > 80 ? 1.38 : 1.15;
                info.TimeTo100Percent = TimeSpan.FromHours(missingWh100 / info.ChargePowerWatts * taper);
            }

            info.ChargerNote = LocalizationService.IsEnglish
                ? "Net power into battery (Windows ACPI does not expose wall adapter wattage directly)"
                : "Moc netto trafiająca do baterii (ACPI Windows nie udostępnia bezpośrednio mocy zasilacza)";
        }
        else
        {
            info.PowerTierLabel = LocalizationService.IsEnglish
                ? "AC Connected (Full / Maintenance)"
                : "Zasilacz podłączony (pełna / podtrzymanie)";
            info.ChargerNote = LocalizationService.IsEnglish
                ? "Battery is full or charge-limited by OEM firmware"
                : "Bateria jest pełna lub ma aktywny limit ładowania (OEM)";
        }

        return info;
    }
}
