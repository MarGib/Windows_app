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

    public static void ExportHtml(string path, HardwareSnapshot s)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'>");
        sb.AppendLine($"<title>System Inspector — {Esc(s.ComputerName)}</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,system-ui,sans-serif;background:#0b1120;color:#e2e8f0;margin:0;padding:24px}");
        sb.AppendLine("h1{margin:0 0 4px;font-size:24px}.sub{color:#94a3b8;font-size:13px;margin-bottom:18px}");
        sb.AppendLine("input{width:100%;max-width:520px;padding:10px 14px;border-radius:8px;border:1px solid #334155;background:#131c2e;color:#f8fafc;margin-bottom:16px;font-size:14px}");
        sb.AppendLine("table{width:100%;border-collapse:collapse;background:#131c2e;border-radius:10px;overflow:hidden}");
        sb.AppendLine("th,td{padding:9px 12px;border-bottom:1px solid #1e2d45;text-align:left;font-size:13px}");
        sb.AppendLine("th{background:#0f172a;color:#94a3b8;font-size:11px;text-transform:uppercase;letter-spacing:.05em}");
        sb.AppendLine("tr:hover td{background:#19253b}.foot{margin-top:16px;color:#64748b;font-size:12px}</style></head><body>");
        sb.AppendLine($"<h1>System Inspector — {Esc(s.Manufacturer)} {Esc(s.ProductName)}</h1>");
        sb.AppendLine($"<div class='sub'>Host: {Esc(s.ComputerName)} • S/N: {Esc(s.SystemSerial)} • Scanned: {s.CapturedAt:yyyy-MM-dd HH:mm:ss} ({s.ScanDuration.TotalMilliseconds:0} ms) • {s.AllRows.Count} properties</div>");
        sb.AppendLine("<input id='q' placeholder='Search RAM, NVMe, BIOS, driver, MAC, serial...' oninput='f()'>");
        sb.AppendLine("<table id='t'><thead><tr><th>Category</th><th>Component</th><th>Property</th><th>Value</th></tr></thead><tbody>");
        foreach (var r in s.AllRows)
            sb.AppendLine($"<tr><td>{Esc(r.Category)}</td><td>{Esc(r.Component)}</td><td>{Esc(r.Name)}</td><td>{Esc(r.Value)}</td></tr>");
        sb.AppendLine("</tbody></table>");
        sb.AppendLine("<div class='foot'>System Inspector • Author: Mariusz Gibki (MarGib) • <a style='color:#38bdf8' href='https://github.com/MarGib/Windows_app'>GitHub</a> • <a style='color:#38bdf8' href='https://margib.blogspot.com'>margib.blogspot.com</a></div>");
        sb.AppendLine("<script>function f(){var v=document.getElementById('q').value.toLowerCase();var rows=document.querySelectorAll('#t tbody tr');rows.forEach(function(r){r.style.display=r.innerText.toLowerCase().indexOf(v)>=0?'':'none';});}</script>");
        sb.AppendLine("</body></html>");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string Esc(string v) => System.Net.WebUtility.HtmlEncode(v ?? string.Empty);

    private static string Csv(string value) =>
        value.Replace(";", ",").Replace("\r", " ").Replace("\n", " ");
}
