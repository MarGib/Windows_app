using System;
using System.Collections.Generic;
using System.Linq;
using BatteryHealthMonitor.Models;

namespace BatteryHealthMonitor.Services;

public sealed class CompatibilityEntry
{
    public string Brand { get; set; } = string.Empty;
    public string[] ModelPatterns { get; set; } = Array.Empty<string>();
    public string PartNumber { get; set; } = string.Empty;
    public double? TypicalWh { get; set; }
    public string Note { get; set; } = string.Empty;
}

public static class BatteryCompatibilityService
{
    private static readonly string[] GenericNames =
    {
        "asus battery",
        "battery",
        "bat",
        "bat0",
        "bat1",
        "primary",
        "secondary",
        "internal battery",
        "system battery",
        "notebook battery",
        "standard",
        "li-ion",
        "smart battery",
        "nieznany"
    };

    private static readonly List<CompatibilityEntry> Database = new()
    {
        // ASUS ROG / TUF / ZenBook / VivoBook popular batteries
        new CompatibilityEntry
        {
            Brand = "ASUS",
            ModelPatterns = new[] { "G512", "G531", "G532", "G712", "G731", "G732", "GU502", "GX502", "FX505", "FX506", "FA506", "A15", "F15", "S532", "UX534", "B9450" },
            PartNumber = "C41N1904",
            TypicalWh = 66.0,
            Note = "Popularny zamiennik 15,48 V / 66 Wh (4-ogniwowy)"
        },
        new CompatibilityEntry
        {
            Brand = "ASUS",
            ModelPatterns = new[] { "G513", "G533", "G713", "G733", "GU603", "GX551", "GA401", "GA503", "G614", "FX507", "FA507" },
            PartNumber = "C41N2013",
            TypicalWh = 90.0,
            Note = "Zamiennik 15,4 V / 90 Wh (ROG / TUF 2021–2024)"
        },
        new CompatibilityEntry
        {
            Brand = "ASUS",
            ModelPatterns = new[] { "FX504", "FX505DT", "FX505DY", "FX705", "TUF505", "TUF705" },
            PartNumber = "B31N1726",
            TypicalWh = 48.0,
            Note = "Zamiennik 11,4 V / 48 Wh (TUF Gaming)"
        },
        new CompatibilityEntry
        {
            Brand = "ASUS",
            ModelPatterns = new[] { "UX425", "UX325", "UM425", "UM325", "UX435" },
            PartNumber = "C41N1904",
            TypicalWh = 67.0,
            Note = "ZenBook 13/14 — 15,48 V / 67 Wh"
        },
        new CompatibilityEntry
        {
            Brand = "ASUS",
            ModelPatterns = new[] { "UX433", "UX434", "UX463", "UM433", "RX433" },
            PartNumber = "C31N1811",
            TypicalWh = 50.0,
            Note = "ZenBook 14 — 11,55 V / 50 Wh"
        },
        new CompatibilityEntry
        {
            Brand = "ASUS",
            ModelPatterns = new[] { "X515", "X415", "M515", "F515", "A515" },
            PartNumber = "C21N1818",
            TypicalWh = 37.0,
            Note = "VivoBook 14/15 — 7,7 V / 37 Wh"
        },
        new CompatibilityEntry
        {
            Brand = "ASUS",
            ModelPatterns = new[] { "S513", "M513", "K513", "X513", "F513" },
            PartNumber = "B31N1912",
            TypicalWh = 42.0,
            Note = "VivoBook S15 / 15 — 11,55 V / 42 Wh"
        },
        // Fallback for ASUS laptops with ~66-67 Wh design capacity when model SKU is generic
        new CompatibilityEntry
        {
            Brand = "ASUS",
            ModelPatterns = Array.Empty<string>(),
            PartNumber = "C41N1904",
            TypicalWh = 67.0,
            Note = "Dopasowano po producencie ASUS i pojemności ~66–67 Wh (potwierdź wizualnie przed zakupem)"
        },

        // Dell popular series
        new CompatibilityEntry
        {
            Brand = "DELL",
            ModelPatterns = new[] { "XPS 15 9500", "XPS 15 9510", "XPS 15 9520", "PRECISION 5550", "PRECISION 5560", "PRECISION 5570" },
            PartNumber = "69KF2",
            TypicalWh = 86.0,
            Note = "Dell XPS 15 / Precision — 11,4 V / 86 Wh"
        },
        new CompatibilityEntry
        {
            Brand = "DELL",
            ModelPatterns = new[] { "LATITUDE 5420", "LATITUDE 5520", "LATITUDE 5430", "LATITUDE 5530", "PRECISION 3560" },
            PartNumber = "WY9DX",
            TypicalWh = 42.0,
            Note = "Dell Latitude 5420/5520 — 11,4 V / 42 Wh"
        },
        new CompatibilityEntry
        {
            Brand = "DELL",
            ModelPatterns = new[] { "LATITUDE 5420", "LATITUDE 5520", "LATITUDE 5430", "LATITUDE 5530", "PRECISION 3561" },
            PartNumber = "RJ40G",
            TypicalWh = 63.0,
            Note = "Dell Latitude 5420/5520 — 15,2 V / 63 Wh"
        },

        // Lenovo ThinkPad popular series
        new CompatibilityEntry
        {
            Brand = "LENOVO",
            ModelPatterns = new[] { "X1 CARBON GEN 9", "X1 CARBON GEN 10", "X1 CARBON GEN 11", "20XW", "20XX", "21CB", "21CC" },
            PartNumber = "L20M4P71",
            TypicalWh = 57.0,
            Note = "ThinkPad X1 Carbon Gen 9–11 — 15,44 V / 57 Wh"
        },
        new CompatibilityEntry
        {
            Brand = "LENOVO",
            ModelPatterns = new[] { "T14 GEN 1", "T14 GEN 2", "P14S", "20S0", "20S1", "20W0", "20W1" },
            PartNumber = "L19M3P71",
            TypicalWh = 50.0,
            Note = "ThinkPad T14 / P14s — 11,55 V / 50 Wh"
        },

        // HP popular series
        new CompatibilityEntry
        {
            Brand = "HP",
            ModelPatterns = new[] { "ELITEBOOK 840 G7", "ELITEBOOK 840 G8", "ELITEBOOK 830 G7", "ELITEBOOK 830 G8" },
            PartNumber = "CC03XL",
            TypicalWh = 53.0,
            Note = "HP EliteBook 830/840 G7–G8 — 11,55 V / 53 Wh"
        },
        new CompatibilityEntry
        {
            Brand = "HP",
            ModelPatterns = new[] { "PROBOOK 450 G8", "PROBOOK 440 G8", "PROBOOK 450 G9", "PROBOOK 440 G9" },
            PartNumber = "RH03XL",
            TypicalWh = 45.0,
            Note = "HP ProBook 440/450 G8–G9 — 11,4 V / 45 Wh"
        }
    };

    static BatteryCompatibilityService()
    {
        LoadExternalDatabase();
    }

    /// <summary>
    /// Loads optional user/contributor compatibility entries from compatibility.db beside the exe.
    /// Format (UTF-8, one entry per line): Brand|Pattern1,Pattern2|PartNumber|TypicalWh|Note
    /// </summary>
    public static void LoadExternalDatabase()
    {
        try
        {
            string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "compatibility.db");
            if (!System.IO.File.Exists(path)) return;

            foreach (string raw in System.IO.File.ReadAllLines(path, System.Text.Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                string[] parts = line.Split('|');
                if (parts.Length < 3) continue;

                string brand = parts[0].Trim().ToUpperInvariant();
                string[] patterns = parts[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
                string partNumber = parts[2].Trim();
                double? typicalWh = null;
                if (parts.Length >= 4 && double.TryParse(parts[3].Trim().Replace(',', '.'),
                        System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out double wh))
                {
                    typicalWh = wh;
                }
                string note = parts.Length >= 5 ? parts[4].Trim() : string.Empty;

                if (!string.IsNullOrEmpty(brand) && !string.IsNullOrEmpty(partNumber))
                {
                    Database.Insert(0, new CompatibilityEntry
                    {
                        Brand = brand,
                        ModelPatterns = patterns,
                        PartNumber = partNumber,
                        TypicalWh = typicalWh,
                        Note = note
                    });
                }
            }
        }
        catch { }
    }

    public static bool IsGenericBatteryName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return true;

        string normalized = name.Trim().ToLowerInvariant();
        if (GenericNames.Contains(normalized))
            return true;

        // Treat short placeholders or strings containing only "battery" + brand as generic
        if (normalized.EndsWith(" battery") && normalized.Length <= 18)
            return true;

        return false;
    }

    public static void EnrichBatteryIdentity(BatteryDeviceInfo battery, DeviceIdentityInfo device)
    {
        if (!IsGenericBatteryName(battery.DeviceName))
            return;

        string brandText = $"{device.Manufacturer} {device.SystemFamily} {device.ProductName} {battery.Manufacturer}".ToUpperInvariant();
        string modelText = $"{device.ProductName} {device.SystemFamily} {device.SystemSku} {device.SystemVersion} {device.BaseBoardProduct}".ToUpperInvariant();
        double designWh = battery.DesignCapacityWh;

        // 1. Exact brand + model pattern match (+ optional Wh closeness)
        CompatibilityEntry? match = Database
            .Where(e => brandText.ContainsIgnoreCase(e.Brand) && e.ModelPatterns.Length > 0)
            .Where(e => e.ModelPatterns.Any(p => modelText.ContainsIgnoreCase(p)))
            .OrderBy(e => e.TypicalWh.HasValue && designWh > 0 ? Math.Abs(e.TypicalWh.Value - designWh) : 999)
            .FirstOrDefault(e => !e.TypicalWh.HasValue || designWh <= 0 || Math.Abs(e.TypicalWh.Value - designWh) <= 10.0);

        // 2. Fallback: brand + close design capacity match (for ASUS 66-67 Wh -> C41N1904)
        match ??= Database
            .Where(e => brandText.ContainsIgnoreCase(e.Brand) && e.ModelPatterns.Length == 0)
            .FirstOrDefault(e => e.TypicalWh.HasValue && designWh > 0 && Math.Abs(e.TypicalWh.Value - designWh) <= 3.5);

        if (match != null)
        {
            battery.CompatiblePartNumber = match.PartNumber;
            battery.CompatibilityNote = match.Note;
        }
    }
}
