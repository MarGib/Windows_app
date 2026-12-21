using System;
using System.IO;
using System.Text;
using SystemInspector.Models;

namespace SystemInspector.Services;

public static class ExportService
{
    public static void ExportCsv(string path, HardwareSnapshot s)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Category;Component;Property;Value");
        foreach (var r in s.AllRows)
            sb.AppendLine($"{Csv(r.Category)};{Csv(r.Component)};{Csv(r.Name)};{Csv(r.Value)}");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    public static void ExportText(string path, HardwareSnapshot s)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== System Inspector Report — {s.CapturedAt:yyyy-MM-dd HH:mm:ss} ===");
        sb.AppendLine($"Device: {s.Manufacturer} {s.ProductName} | S/N: {s.SystemSerial} | Scan: {s.ScanDuration.TotalMilliseconds:0} ms");
        sb.AppendLine();

        string lastCat = "";
        foreach (var r in s.AllRows)
        {
            if (r.Category != lastCat)
            {
                lastCat = r.Category;
                sb.AppendLine($"--- {lastCat.ToUpperInvariant()} ---");
            }
            sb.AppendLine($"[{r.Component}] {r.Name}: {r.Value}");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string Csv(string value) =>
        value.Replace(";", ",").Replace("\r", " ").Replace("\n", " ");
}
