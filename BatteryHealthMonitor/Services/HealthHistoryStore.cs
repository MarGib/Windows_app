using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BatteryHealthMonitor.Models;

namespace BatteryHealthMonitor.Services;

/// <summary>
/// Persists a lightweight daily CSV log of battery health (next to the exe if writable,
/// otherwise in %LocalAppData%\BatteryHealthMonitor\history.csv).
/// </summary>
public static class HealthHistoryStore
{
    private static DateTime _lastSavedDate = DateTime.MinValue;

    public static string GetHistoryFilePath()
    {
        try
        {
            string besideExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "battery_history.csv");
            string testDir = AppDomain.CurrentDomain.BaseDirectory;
            if (File.Exists(besideExe))
                return besideExe;

            // Check write permission
            string probe = Path.Combine(testDir, $".write_probe_{Guid.NewGuid():N}");
            File.WriteAllText(probe, "1");
            File.Delete(probe);
            return besideExe;
        }
        catch
        {
            string fallbackDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BatteryHealthMonitor");
            Directory.CreateDirectory(fallbackDir);
            return Path.Combine(fallbackDir, "battery_history.csv");
        }
    }

    public static void RecordDailySnapshot(SystemPowerSummary summary)
    {
        if (summary.IsSimulated || !summary.HasPhysicalBattery || summary.TotalDesignCapacityMwh == 0)
            return;

        if (_lastSavedDate.Date == DateTime.Today)
            return;

        try
        {
            string path = GetHistoryFilePath();
            bool exists = File.Exists(path);
            string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (exists)
            {
                string lastLine = File.ReadLines(path, Encoding.UTF8).LastOrDefault() ?? string.Empty;
                if (lastLine.StartsWith(today, StringComparison.Ordinal))
                {
                    _lastSavedDate = DateTime.Today;
                    return;
                }
            }

            var sb = new StringBuilder();
            if (!exists)
                sb.AppendLine("Date;FullChargeCapacityMwh;DesignCapacityMwh;HealthPercent;CycleCount");

            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0};{1};{2};{3:0.00};{4}",
                today,
                summary.TotalFullChargedCapacityMwh,
                summary.TotalDesignCapacityMwh,
                summary.OverallHealthPercent,
                summary.MaxCycleCount));

            File.AppendAllText(path, sb.ToString(), new UTF8Encoding(true));
            _lastSavedDate = DateTime.Today;
        }
        catch { }
    }

    public static List<BatteryHistoryPoint> LoadLocalHistory()
    {
        var result = new List<BatteryHistoryPoint>();
        try
        {
            string path = GetHistoryFilePath();
            if (!File.Exists(path)) return result;

            foreach (string raw in File.ReadLines(path, Encoding.UTF8).Skip(1))
            {
                string[] parts = raw.Split(';');
                if (parts.Length < 3) continue;
                if (!DateTime.TryParseExact(parts[0].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    continue;
                if (!uint.TryParse(parts[1].Trim(), out uint full)) continue;
                if (!uint.TryParse(parts[2].Trim(), out uint design) || design == 0) continue;

                result.Add(new BatteryHistoryPoint
                {
                    Date = date,
                    FullChargeCapacityMwh = full,
                    DesignCapacityMwh = design
                });
            }
        }
        catch { }
        return result;
    }
}
