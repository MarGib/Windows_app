using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using WifiBluetoothRadar.Models;

namespace WifiBluetoothRadar.Services;

public sealed class WifiHistoryRecord
{
    public string Bssid { get; set; } = string.Empty;
    public string Ssid { get; set; } = string.Empty;
    public string Vendor { get; set; } = "—";
    public string Band { get; set; } = string.Empty;
    public int Channel { get; set; }
    public int BestRssi { get; set; } = -100;
    public int LastRssi { get; set; } = -100;
    public string Security { get; set; } = "—";
    public DateTime FirstSeen { get; set; } = DateTime.Now;
    public DateTime LastSeen { get; set; } = DateTime.Now;
    public int SeenCount { get; set; } = 1;
}

public static class HistoryPersistenceService
{
    public static string WifiHistoryPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wifi_history.csv");
    public static string EventsLogPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "presence_events.csv");

    public static Dictionary<string, WifiHistoryRecord> LoadWifiHistory()
    {
        var dict = new Dictionary<string, WifiHistoryRecord>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(WifiHistoryPath)) return dict;
            var lines = File.ReadAllLines(WifiHistoryPath, Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                var c = ParseCsvLine(lines[i]);
                if (c.Count < 11) continue;
                var r = new WifiHistoryRecord
                {
                    Bssid = c[0],
                    Ssid = c[1],
                    Vendor = c[2],
                    Band = c[3],
                    Channel = int.TryParse(c[4], out var ch) ? ch : 0,
                    BestRssi = int.TryParse(c[5], out var br) ? br : -100,
                    LastRssi = int.TryParse(c[6], out var lr) ? lr : -100,
                    Security = c[7],
                    FirstSeen = DateTime.TryParse(c[8], out var fs) ? fs : DateTime.Now,
                    LastSeen = DateTime.TryParse(c[9], out var ls) ? ls : DateTime.Now,
                    SeenCount = int.TryParse(c[10], out var sc) ? sc : 1
                };
                if (!string.IsNullOrWhiteSpace(r.Bssid)) dict[r.Bssid] = r;
            }
        }
        catch { }
        return dict;
    }

    public static void MergeAndSaveWifiHistory(Dictionary<string, WifiHistoryRecord> history, List<WifiNetworkEntry> nets)
    {
        foreach (var n in nets)
        {
            string key = string.IsNullOrWhiteSpace(n.Bssid) ? $"{n.Ssid}_{n.Channel}" : n.Bssid.ToUpperInvariant();
            if (history.TryGetValue(key, out var ex))
            {
                ex.LastSeen = DateTime.Now;
                ex.SeenCount++;
                ex.LastRssi = n.RssiDbm;
                if (n.RssiDbm > ex.BestRssi) ex.BestRssi = n.RssiDbm;
                ex.Channel = n.Channel;
                ex.Band = n.Band;
                if (ex.Ssid == "(Hidden)" && n.Ssid != "(Hidden)") ex.Ssid = n.Ssid;
            }
            else
            {
                history[key] = new WifiHistoryRecord
                {
                    Bssid = key, Ssid = n.Ssid, Vendor = n.Vendor, Band = n.Band,
                    Channel = n.Channel, BestRssi = n.RssiDbm, LastRssi = n.RssiDbm,
                    Security = n.Security, FirstSeen = DateTime.Now, LastSeen = DateTime.Now, SeenCount = 1
                };
            }
        }
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("BSSID,SSID,Vendor,Band,Channel,BestRSSI,LastRSSI,Security,FirstSeen,LastSeen,SeenCount");
            foreach (var r in history.Values.OrderByDescending(x => x.LastSeen))
                sb.AppendLine($"{Esc(r.Bssid)},{Esc(r.Ssid)},{Esc(r.Vendor)},{Esc(r.Band)},{r.Channel},{r.BestRssi},{r.LastRssi},{Esc(r.Security)},{r.FirstSeen:yyyy-MM-dd HH:mm:ss},{r.LastSeen:yyyy-MM-dd HH:mm:ss},{r.SeenCount}");
            File.WriteAllText(WifiHistoryPath, sb.ToString(), Encoding.UTF8);
        }
        catch { }
    }

    public static List<PresenceEventEntry> LoadRecentEvents(int max = 250)
    {
        var list = new List<PresenceEventEntry>();
        try
        {
            if (!File.Exists(EventsLogPath)) return list;
            var lines = File.ReadAllLines(EventsLogPath, Encoding.UTF8);
            for (int i = lines.Length - 1; i >= 1 && list.Count < max; i--)
            {
                var c = ParseCsvLine(lines[i]);
                if (c.Count < 6) continue;
                list.Add(new PresenceEventEntry
                {
                    Time = c[0], Source = c[1], EventType = c[2],
                    Name = c[3], Identifier = c[4], Details = c[5]
                });
            }
        }
        catch { }
        return list;
    }

    public static void AppendEvent(PresenceEventEntry ev)
    {
        try
        {
            if (!File.Exists(EventsLogPath))
                File.WriteAllText(EventsLogPath, "Timestamp,Radio,Event,Name,Identifier,Details\n", Encoding.UTF8);
            File.AppendAllText(EventsLogPath,
                $"{Esc(ev.Time)},{Esc(ev.Source)},{Esc(ev.EventType)},{Esc(ev.Name)},{Esc(ev.Identifier)},{Esc(ev.Details)}\n",
                Encoding.UTF8);
        }
        catch { }
    }

    public static void ClearEventsFile()
    {
        try { if (File.Exists(EventsLogPath)) File.Delete(EventsLogPath); } catch { }
    }

    private static string Esc(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes) { result.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        result.Add(sb.ToString());
        return result;
    }
}
