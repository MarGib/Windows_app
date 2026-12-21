using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using BatteryHealthMonitor.Models;

namespace BatteryHealthMonitor.Services;

public sealed class BatteryReportService
{
    public async Task<BatteryReportData> LoadSystemReportAsync()
    {
        var data = new BatteryReportData();
        string tempXml = Path.Combine(Path.GetTempPath(), $"battery_report_{Guid.NewGuid():N}.xml");

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = $"/batteryreport /xml /output \"{tempXml}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = Process.Start(psi);
            if (process == null)
            {
                data.ErrorMessage = "Nie udało się uruchomić narzędzia powercfg.exe.";
                return data;
            }

            string stderr = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsyncCompat();

            if (process.ExitCode != 0 || !File.Exists(tempXml))
            {
                data.ErrorMessage = string.IsNullOrWhiteSpace(stderr)
                    ? "System nie wygenerował raportu baterii (brak fizycznej baterii lub brak uprawnień)."
                    : stderr.Trim();
                return data;
            }

            string xml = File.ReadAllText(tempXml);
            ParseReportXml(xml, data);
            data.IsLoaded = true;
            return data;
        }
        catch (Exception ex)
        {
            data.ErrorMessage = $"Błąd odczytu raportu powercfg: {ex.Message}";
            return data;
        }
        finally
        {
            try
            {
                if (File.Exists(tempXml))
                    File.Delete(tempXml);
            }
            catch { }
        }
    }

    public async Task<string> ExportHtmlReportAsync(string destinationPath)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "powercfg.exe",
            Arguments = $"/batteryreport /output \"{destinationPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Nie udało się uruchomić powercfg.exe.");

        string stderr = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsyncCompat();

        if (process.ExitCode != 0 || !File.Exists(destinationPath))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? "Nie udało się wygenerować raportu HTML." : stderr.Trim());

        return destinationPath;
    }

    public void ExportCsvSummary(string destinationPath, SystemPowerSummary summary, BatteryReportData report, HealthAssessment assessment)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Sekcja;Parametr;Wartość");
        var id = summary.DeviceIdentity;
        sb.AppendLine($"Urządzenie;Producent;{id.Manufacturer}");
        sb.AppendLine($"Urządzenie;Model;{id.ProductName}");
        sb.AppendLine($"Urządzenie;Rodzina / Seria;{id.SystemFamily}");
        sb.AppendLine($"Urządzenie;SKU;{id.SystemSku}");
        sb.AppendLine($"Urządzenie;Numer seryjny;{id.SystemSerialNumber}");
        sb.AppendLine($"Urządzenie;Typ obudowy;{id.ChassisType}");
        sb.AppendLine($"Urządzenie;Płyta główna;{id.BaseBoardManufacturer} {id.BaseBoardProduct}");
        sb.AppendLine($"Urządzenie;BIOS;{id.BiosVendor} {id.BiosVersion} ({id.BiosReleaseDate})");
        foreach (var b in summary.Batteries)
        {
            sb.AppendLine($"Bateria;Model baterii;{b.BestModelIdentifier}");
            sb.AppendLine($"Bateria;Model baterii (ACPI);{b.DeviceName}");
            if (!string.IsNullOrWhiteSpace(b.CompatiblePartNumber))
                sb.AppendLine($"Bateria;Model z bazy zgodności;{b.CompatiblePartNumber} ({b.CompatibilityNote})");
            sb.AppendLine($"Bateria;Producent baterii;{b.Manufacturer}");
            sb.AppendLine($"Bateria;Numer seryjny baterii;{b.SerialNumber}");
            sb.AppendLine($"Bateria;Unique ID;{b.UniqueId}");
            sb.AppendLine($"Bateria;Chemia;{b.Chemistry}");
        }
        sb.AppendLine($"Ogólne;Data raportu;{summary.CapturedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Ogólne;Źródło zasilania;{summary.AcLineDisplay}");
        sb.AppendLine($"Ogólne;Plan zasilania;{summary.ActivePowerSchemeName}");
        sb.AppendLine($"Ogólne;Ocena zdrowia;{assessment.Score:0.0} / 100 ({assessment.Grade})");
        sb.AppendLine($"Ogólne;Zdrowie baterii (%);{summary.OverallHealthPercent:0.00}");
        sb.AppendLine($"Ogólne;Zużycie baterii (%);{summary.OverallWearPercent:0.00}");
        sb.AppendLine($"Ogólne;Zysk z nowej baterii (%);+{summary.NewBatteryRuntimeGainPercent:0.0}");
        sb.AppendLine($"Ogólne;Porównanie z nową baterią;{summary.NewBatteryComparisonText}");
        sb.AppendLine($"Ogólne;Poziom naładowania (%);{summary.OverallChargePercent:0.00}");
        sb.AppendLine($"Ogólne;Pojemność projektowa (mWh);{summary.TotalDesignCapacityMwh}");
        sb.AppendLine($"Ogólne;Maksymalna aktualna pojemność (mWh);{summary.TotalFullChargedCapacityMwh}");
        sb.AppendLine($"Ogólne;Pozostała energia (mWh);{summary.TotalRemainingCapacityMwh}");
        sb.AppendLine($"Ogólne;Moc bieżąca (W);{Math.Abs(summary.TotalRateMw) / 1000.0:0.00}");
        sb.AppendLine($"Ogólne;Liczba cykli;{summary.MaxCycleCount}");

        foreach (var est in assessment.RuntimeEstimates)
            sb.AppendLine($"Prognoza czasu pracy;{est.Scenario} ({est.PowerLabel});{est.RemainingLabel} (z 100%: {est.FromFullLabel})");

        if (report.CapacityHistory.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Historia pojemności;Data;Pełna pojemność (mWh);Projektowa (mWh);Zdrowie (%)");
            foreach (var h in report.CapacityHistory)
                sb.AppendLine($"Historia;{h.Date:yyyy-MM-dd};{h.FullChargeCapacityMwh};{h.DesignCapacityMwh};{h.HealthPercent:0.0}");
        }

        File.WriteAllText(destinationPath, sb.ToString(), new UTF8Encoding(true));
    }

    public BatteryReportData CreateDemoReport()
    {
        var report = new BatteryReportData
        {
            IsLoaded = true,
            IsSimulated = true,
            ReportTime = DateTime.Now,
            ComputerName = Environment.MachineName,
            SystemProductName = "Laptop Demonstracyjny (ProBook / ThinkPad)",
            BiosVersion = "1.42.0 (2025-11-18)",
            OsBuild = Environment.OSVersion.VersionString,
            ConnectedStandby = "Obsługiwany (S0 Low Power Idle)",
            EstimatedActiveRuntimeFull = TimeSpan.FromMinutes(286),
            EstimatedActiveRuntimeDesign = TimeSpan.FromMinutes(338),
            EstimatedStandbyRuntimeFull = TimeSpan.FromHours(19.4),
            EstimatedStandbyRuntimeDesign = TimeSpan.FromHours(23.0)
        };

        var start = DateTime.Today.AddMonths(-14);
        uint design = 57000;
        double currentFull = 56900;
        var rng = new Random(42);

        for (int i = 0; i <= 28; i++)
        {
            var date = start.AddDays(i * 15);
            if (date > DateTime.Today) break;
            currentFull -= 260 + rng.Next(0, 140);
            report.CapacityHistory.Add(new BatteryHistoryPoint
            {
                Date = date,
                DesignCapacityMwh = design,
                FullChargeCapacityMwh = (uint)Math.Max(42000, currentFull)
            });
        }
        if (report.CapacityHistory.Count > 0)
            report.CapacityHistory[report.CapacityHistory.Count - 1].FullChargeCapacityMwh = 48160;

        var now = DateTime.Now;
        report.RecentUsage.AddRange(new[]
        {
            new PowerUsageEntry { Timestamp = now.AddMinutes(-35), Duration = TimeSpan.FromMinutes(35), State = "Aktywny", PowerSource = "Bateria", StartCapacityPercent = 76, EnergyMwh = 4120 },
            new PowerUsageEntry { Timestamp = now.AddHours(-2), Duration = TimeSpan.FromMinutes(85), State = "Wstrzymany", PowerSource = "Bateria", StartCapacityPercent = 78, EnergyMwh = 610 },
            new PowerUsageEntry { Timestamp = now.AddHours(-4), Duration = TimeSpan.FromMinutes(120), State = "Aktywny", PowerSource = "Zasilacz AC", StartCapacityPercent = 41, EnergyMwh = 18300 },
            new PowerUsageEntry { Timestamp = now.AddHours(-6.5), Duration = TimeSpan.FromMinutes(150), State = "Aktywny", PowerSource = "Bateria", StartCapacityPercent = 89, EnergyMwh = 23100 },
            new PowerUsageEntry { Timestamp = now.AddHours(-9), Duration = TimeSpan.FromMinutes(140), State = "Połączony stan wstrzymania", PowerSource = "Bateria", StartCapacityPercent = 91, EnergyMwh = 940 },
            new PowerUsageEntry { Timestamp = now.AddHours(-12), Duration = TimeSpan.FromMinutes(180), State = "Aktywny", PowerSource = "Zasilacz AC", StartCapacityPercent = 58, EnergyMwh = 15900 }
        });

        return report;
    }

    private static void ParseReportXml(string xml, BatteryReportData data)
    {
        var doc = XDocument.Parse(xml);
        var root = doc.Root;
        if (root == null) return;

        XNamespace ns = root.Name.Namespace;

        var reportInfo = root.Element(ns + "ReportInformation");
        if (reportInfo != null)
        {
            if (DateTime.TryParse(reportInfo.Element(ns + "ScanTime")?.Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var scanTime))
                data.ReportTime = scanTime;
        }

        var sysInfo = root.Element(ns + "SystemInformation");
        if (sysInfo != null)
        {
            data.ComputerName = sysInfo.Element(ns + "ComputerName")?.Value ?? data.ComputerName;
            data.SystemProductName = sysInfo.Element(ns + "SystemProductName")?.Value ?? string.Empty;
            data.BiosVersion = sysInfo.Element(ns + "BIOSVersion")?.Value ?? string.Empty;
            data.OsBuild = sysInfo.Element(ns + "OSBuild")?.Value ?? data.OsBuild;
            string cs = sysInfo.Element(ns + "ConnectedStandby")?.Value ?? string.Empty;
            data.ConnectedStandby = cs == "1" ? "Obsługiwany" : cs == "0" ? "Nieobsługiwany" : "Nieznane";
        }

        // Capacity History
        var history = root.Element(ns + "History");
        if (history != null)
        {
            foreach (var entry in history.Elements(ns + "HistoryEntry"))
            {
                string? endDateStr = entry.Attribute("EndDate")?.Value ?? entry.Attribute("StartDate")?.Value;
                if (!DateTime.TryParse(endDateStr, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var date))
                    continue;

                if (uint.TryParse(entry.Attribute("FullChargeCapacity")?.Value, out uint fullCap) &&
                    uint.TryParse(entry.Attribute("DesignCapacity")?.Value, out uint designCap) &&
                    designCap > 0 && fullCap > 0)
                {
                    data.CapacityHistory.Add(new BatteryHistoryPoint
                    {
                        Date = date,
                        FullChargeCapacityMwh = fullCap,
                        DesignCapacityMwh = designCap
                    });
                }
            }
        }

        // Runtime Estimates
        var runtimeEstimates = root.Element(ns + "RuntimeEstimates");
        if (runtimeEstimates != null)
        {
            var fullCap = runtimeEstimates.Element(ns + "FullChargeCapacity");
            if (fullCap != null)
            {
                data.EstimatedActiveRuntimeFull = ParseIsoDuration(fullCap.Element(ns + "ActiveRuntime")?.Value);
                data.EstimatedStandbyRuntimeFull = ParseIsoDuration(fullCap.Element(ns + "ConnectedStandbyRuntime")?.Value);
            }

            var designCap = runtimeEstimates.Element(ns + "DesignCapacity");
            if (designCap != null)
            {
                data.EstimatedActiveRuntimeDesign = ParseIsoDuration(designCap.Element(ns + "ActiveRuntime")?.Value);
                data.EstimatedStandbyRuntimeDesign = ParseIsoDuration(designCap.Element(ns + "ConnectedStandbyRuntime")?.Value);
            }
        }

        // Recent Usage
        var recentUsage = root.Element(ns + "RecentUsage");
        if (recentUsage != null)
        {
            var entries = recentUsage.Elements(ns + "UsageEntry")
                .OrderByDescending(e => e.Attribute("Timestamp")?.Value)
                .Take(40);

            foreach (var entry in entries)
            {
                if (!DateTime.TryParse(entry.Attribute("Timestamp")?.Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var ts))
                    continue;

                TimeSpan dur = TimeSpan.Zero;
                if (long.TryParse(entry.Attribute("Duration")?.Value, out long durTicks))
                    dur = TimeSpan.FromTicks(durTicks);
                else if (TimeSpan.TryParse(entry.Attribute("Duration")?.Value, out var parsedTs))
                    dur = parsedTs;

                string stateRaw = entry.Attribute("EntryType")?.Value ?? "Nieznany";
                string statePl = stateRaw switch
                {
                    "Active" => "Aktywny",
                    "ConnectedStandby" => "Połączony stan wstrzymania",
                    "Suspend" => "Uśpiony",
                    "ReportGenerated" => "Wygenerowano raport",
                    "BatteryChanged" => "Zmiana baterii",
                    _ => stateRaw
                };

                string acRaw = entry.Attribute("Ac")?.Value ?? string.Empty;
                string sourcePl = acRaw == "1" ? "Zasilacz AC" : acRaw == "0" ? "Bateria" : "—";

                double cap = 0;
                double.TryParse(entry.Attribute("ChargeCapacity")?.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out cap);

                double full = 1;
                double.TryParse(entry.Attribute("FullChargeCapacity")?.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out full);

                double discharge = 0;
                double.TryParse(entry.Attribute("Discharge")?.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out discharge);

                data.RecentUsage.Add(new PowerUsageEntry
                {
                    Timestamp = ts,
                    Duration = dur,
                    State = statePl,
                    PowerSource = sourcePl,
                    StartCapacityPercent = full > 0 ? Compat.Clamp(cap / full * 100.0, 0, 100) : 0,
                    EnergyMwh = Math.Abs(discharge)
                });
            }
        }
    }

    private static TimeSpan? ParseIsoDuration(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try
        {
            return XmlConvert.ToTimeSpan(value);
        }
        catch
        {
            return TimeSpan.TryParse(value, out var ts) ? ts : null;
        }
    }
}
