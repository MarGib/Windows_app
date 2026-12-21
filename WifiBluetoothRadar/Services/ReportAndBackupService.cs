using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using WifiBluetoothRadar.Models;

namespace WifiBluetoothRadar.Services;

public static class ReportAndBackupService
{
    public static List<string> DetectRogueAps(List<WifiNetworkEntry> nets)
    {
        var warnings = new List<string>();
        foreach (var group in nets.Where(n => !string.IsNullOrWhiteSpace(n.Ssid) && n.Ssid != "(Hidden)").GroupBy(n => n.Ssid, StringComparer.OrdinalIgnoreCase))
        {
            var items = group.ToList();
            if (items.Count < 2) continue;

            bool hasOpen = items.Any(x => x.Security.Equals("Open", StringComparison.OrdinalIgnoreCase));
            bool hasSecure = items.Any(x => !x.Security.Equals("Open", StringComparison.OrdinalIgnoreCase));
            if (hasOpen && hasSecure)
                warnings.Add($"EVIL TWIN WARNING: '{group.Key}' has BOTH Open and encrypted APs!");

            var knownVendors = items.Select(x => x.Vendor).Where(v => v != "—" && v != "Randomized / LAA").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (knownVendors.Count >= 2)
                warnings.Add($"ROGUE AP CHECK: '{group.Key}' broadcast by different vendors ({string.Join(" vs ", knownVendors)})");
        }
        return warnings;
    }

    public static void ExportHtmlReport(string path, CurrentConnectionInfo conn, List<WifiNetworkEntry> nets, List<WalkCheckpoint> checkpoints, List<BluetoothDeviceEntry> btDevices, string best24, string best5, List<string> rogueWarnings)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'><title>Wi-Fi & Bluetooth Radar Report</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,sans-serif;background:#0f172a;color:#f8fafc;margin:28px;line-height:1.5}h1,h2{color:#38bdf8}table{width:100%;border-collapse:collapse;margin:14px 0 26px;background:#1e293b}th,td{padding:8px 10px;border-bottom:1px solid #334155;text-align:left;font-size:13px}th{background:#0b1120;color:#94a3b8}.card{background:#1e293b;padding:14px;border-radius:10px;margin:10px 0}.warn{background:#7f1d1d;color:#fecaca;padding:10px;border-radius:8px;margin:8px 0}</style></head><body>");
        sb.AppendLine($"<h1>Wi-Fi &amp; Bluetooth Radar — Site Survey Report</h1><p>Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss} • Author: Mariusz Gibki (MarGib)</p>");
        sb.AppendLine($"<div class='card'><b>Connected:</b> {WebUtility.HtmlEncode(conn.Ssid)} ({conn.Band} Ch {conn.Channel}) • <b>Signal:</b> {conn.SignalPercent}% ({conn.RssiDbm} dBm) • <b>Speed:</b> Rx {conn.RxRateMbps} / Tx {conn.TxRateMbps} Mbps<br/><b>Best 2.4 GHz:</b> {WebUtility.HtmlEncode(best24)} • <b>Best 5 GHz:</b> {WebUtility.HtmlEncode(best5)}</div>");

        foreach (var w in rogueWarnings)
            sb.AppendLine($"<div class='warn'>⚠ {WebUtility.HtmlEncode(w)}</div>");

        if (checkpoints.Count > 0)
        {
            sb.AppendLine("<h2>Walk-Test Room Checkpoints</h2><table><tr><th>Room</th><th>Time</th><th>SSID</th><th>Ch</th><th>Signal</th><th>RSSI</th><th>Rx/Tx Mbps</th><th>Quality</th></tr>");
            foreach (var c in checkpoints)
                sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(c.Room)}</td><td>{c.Timestamp}</td><td>{WebUtility.HtmlEncode(c.Ssid)}</td><td>{c.Channel}</td><td>{c.SignalPercent}%</td><td>{c.RssiDbm} dBm</td><td>{c.RxMbps}/{c.TxMbps}</td><td>{c.Quality}</td></tr>");
            sb.AppendLine("</table>");
        }

        sb.AppendLine($"<h2>Detected Wi-Fi Networks ({nets.Count})</h2><table><tr><th>SSID</th><th>Signal</th><th>RSSI</th><th>Band/Ch</th><th>Radio</th><th>Security</th><th>Vendor</th><th>BSSID</th></tr>");
        foreach (var n in nets)
            sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(n.Ssid)}</td><td>{n.SignalPercent}%</td><td>{n.RssiDbm} dBm</td><td>{n.Band} / {n.Channel}</td><td>{WebUtility.HtmlEncode(n.RadioType)}</td><td>{n.Security}</td><td>{WebUtility.HtmlEncode(n.Vendor)}</td><td>{n.Bssid}</td></tr>");
        sb.AppendLine("</table>");

        sb.AppendLine($"<h2>Detected Bluetooth &amp; BLE Devices ({btDevices.Count})</h2><table><tr><th>Name</th><th>Address</th><th>Type</th><th>Class</th><th>RSSI / Distance</th><th>Last Seen</th></tr>");
        foreach (var b in btDevices.OrderByDescending(x => x.LastSeen))
            sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(b.Name)}</td><td>{WebUtility.HtmlEncode(b.Address)}</td><td>{WebUtility.HtmlEncode(b.DeviceType)}</td><td>{WebUtility.HtmlEncode(b.DeviceClass)}</td><td>{WebUtility.HtmlEncode(b.RssiDisplay)}</td><td>{b.LastSeenText}</td></tr>");
        sb.AppendLine("</table></body></html>");

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    public static int BackupAllWifiProfiles(string folder)
    {
        Directory.CreateDirectory(folder);
        var psi = new ProcessStartInfo
        {
            FileName = "netsh.exe",
            Arguments = $"wlan export profile key=clear folder=\"{folder}\"",
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi);
        proc?.WaitForExit(6000);
        return Directory.GetFiles(folder, "*.xml").Length;
    }

    public static bool RestoreWifiProfile(string xmlPath)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = $"wlan add profile filename=\"{xmlPath}\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            proc?.WaitForExit(4000);
            return proc?.ExitCode == 0;
        }
        catch { return false; }
    }
}
