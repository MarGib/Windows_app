using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using WifiBluetoothRadar.Models;

namespace WifiBluetoothRadar.Services;

public static class ProExpansionService
{
    private static string AppDataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WifiBluetoothRadar");

    public static string AliasesPath => Path.Combine(AppDataDir, "device_aliases.ini");
    public static string MonitorLogPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "monitor_log.csv");

    // #2 Optimal Router / Repeater Placement Advisor
    public static string AnalyzeRepeaterPlacement(List<WalkCheckpoint> checkpoints)
    {
        if (checkpoints == null || checkpoints.Count < 2)
            return "Record at least 2 room checkpoints in Live Walk Test to get a Mesh/Repeater placement recommendation.";

        var weakest = checkpoints.OrderBy(c => c.RssiDbm).First();
        var strongest = checkpoints.OrderByDescending(c => c.RssiDbm).First();

        if (weakest.RssiDbm >= -67)
            return $"All measured spots have strong Wi-Fi (weakest: '{weakest.Room}' at {weakest.RssiDbm} dBm / {weakest.SignalPercent}%). No repeater needed!";

        return $"Weakest spot: '{weakest.Room}' ({weakest.SignalPercent}%, {weakest.RssiDbm} dBm) vs Strongest: '{strongest.Room}' ({strongest.SignalPercent}%, {strongest.RssiDbm} dBm).\n" +
               $"Recommendation: Place a Mesh node or Wi-Fi repeater roughly halfway between '{strongest.Room}' and '{weakest.Room}' where signal stays above -65 dBm.";
    }

    // #4 Live Download Speed Test (Cloudflare Edge TLS 1.2)
    public static async Task<(bool Ok, double Mbps, double MbSec, string Message)> RunQuickSpeedTestAsync()
    {
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            const string url = "https://speed.cloudflare.com/__down?bytes=8000000";
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 12000;
            req.ReadWriteTimeout = 12000;
            req.UserAgent = "WifiBluetoothRadar/1.0";

            var sw = Stopwatch.StartNew();
            long total = 0;
            byte[] buf = new byte[65536];
            using (var resp = (HttpWebResponse)await req.GetResponseAsync())
            using (var stream = resp.GetResponseStream())
            {
                if (stream == null) return (false, 0, 0, "Empty response");
                int read;
                while ((read = await stream.ReadAsync(buf, 0, buf.Length)) > 0) total += read;
            }
            sw.Stop();
            double sec = Math.Max(0.01, sw.Elapsed.TotalSeconds);
            double mbps = (total * 8.0) / sec / 1_000_000.0;
            double mbSec = (total / (1024.0 * 1024.0)) / sec;
            return (true, mbps, mbSec, $"{mbps:0.0} Mbps ({mbSec:0.0} MB/s) in {sec:0.0} s");
        }
        catch (Exception ex)
        {
            return (false, 0, 0, $"Offline / Error: {ex.Message}");
        }
    }

    // #5 Device Custom Aliases (MAC -> Friendly Name)
    public static Dictionary<string, string> LoadAliases()
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(AliasesPath)) return dict;
            foreach (var line in File.ReadAllLines(AliasesPath, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) dict[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
        }
        catch { }
        return dict;
    }

    public static void SaveAlias(string mac, string alias)
    {
        if (string.IsNullOrWhiteSpace(mac)) return;
        try
        {
            Directory.CreateDirectory(AppDataDir);
            var dict = LoadAliases();
            if (string.IsNullOrWhiteSpace(alias)) dict.Remove(mac.Trim());
            else dict[mac.Trim().ToUpperInvariant()] = alias.Trim();
            File.WriteAllLines(AliasesPath, dict.Select(kv => $"{kv.Key}={kv.Value}"), Encoding.UTF8);
        }
        catch { }
    }

    // #10 Background Quiet Monitor CSV Logger
    public static void AppendMonitorSample(CurrentConnectionInfo conn, int apCount, int btCount)
    {
        try
        {
            if (!File.Exists(MonitorLogPath))
                File.WriteAllText(MonitorLogPath, "Timestamp,SSID,Band,Channel,SignalPct,RSSI_dBm,RxMbps,TxMbps,ApCount,BtCount\n", Encoding.UTF8);
            File.AppendAllText(MonitorLogPath,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},\"{conn.Ssid}\",\"{conn.Band}\",{conn.Channel},{conn.SignalPercent},{conn.RssiDbm},{conn.RxRateMbps},{conn.TxRateMbps},{apCount},{btCount}\n",
                Encoding.UTF8);
        }
        catch { }
    }
}
