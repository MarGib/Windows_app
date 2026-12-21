using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using WifiBluetoothRadar.Models;

namespace WifiBluetoothRadar.Services;

public static class SecurityProService
{
    private static string AppDataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WifiBluetoothRadar");

    public static string TrustedLanPath => Path.Combine(AppDataDir, "trusted_lan.txt");
    public static string GatewayMacPath => Path.Combine(AppDataDir, "gateway_mac.txt");
    public static string ScoreHistoryPath => Path.Combine(AppDataDir, "security_history.csv");

    // #1 Safe Gateway Port Audit (own router/gateway only)
    public static async Task<List<SecurityFinding>> AuditGatewayPortsAsync(string gatewayIp)
    {
        var findings = new List<SecurityFinding>();
        if (string.IsNullOrWhiteSpace(gatewayIp) || gatewayIp == "—") return findings;

        var checks = new (int Port, string Name, bool HighRisk)[]
        {
            (21, "FTP", true),
            (23, "Telnet", true),
            (80, "HTTP Admin", false),
            (443, "HTTPS Admin", false),
            (445, "SMB File Share", true),
            (3389, "RDP", true),
            (8080, "Alt HTTP Admin", false)
        };

        var openHighRisk = new List<string>();
        var openInfo = new List<string>();

        foreach (var (port, name, highRisk) in checks)
        {
            bool open = await CheckTcpPortAsync(gatewayIp, port, 350);
            if (open)
            {
                if (highRisk) openHighRisk.Add($"{port} ({name})");
                else openInfo.Add($"{port} ({name})");
            }
        }

        if (openHighRisk.Count > 0)
        {
            findings.Add(new SecurityFinding
            {
                Status = "WARN",
                Check = "Gateway Open Ports",
                Detail = $"High-risk port(s) open on {gatewayIp}: {string.Join(", ", openHighRisk)}",
                Recommendation = "Disable Telnet/FTP/SMB/RDP on your router unless explicitly required."
            });
        }
        else
        {
            findings.Add(new SecurityFinding
            {
                Status = "PASS",
                Check = "Gateway Open Ports",
                Detail = $"No risky ports (21, 23, 445, 3389) open on {gatewayIp}." + (openInfo.Count > 0 ? $" Standard: {string.Join(", ", openInfo)}" : ""),
                Recommendation = "Good! Ensure remote WAN admin access is disabled on your router."
            });
        }
        return findings;
    }

    private static async Task<bool> CheckTcpPortAsync(string host, int port, int timeoutMs)
    {
        try
        {
            using var client = new TcpClient();
            var connectTask = client.ConnectAsync(host, port);
            var completed = await Task.WhenAny(connectTask, Task.Delay(timeoutMs));
            return completed == connectTask && client.Connected;
        }
        catch { return false; }
    }

    // #2 Trusted LAN Whitelist
    public static HashSet<string> LoadTrustedMacs()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(TrustedLanPath))
                foreach (var line in File.ReadAllLines(TrustedLanPath))
                {
                    string mac = line.Trim().ToUpperInvariant();
                    if (!string.IsNullOrWhiteSpace(mac)) set.Add(mac);
                }
        }
        catch { }
        return set;
    }

    public static void TrustMac(string mac)
    {
        if (string.IsNullOrWhiteSpace(mac)) return;
        try
        {
            Directory.CreateDirectory(AppDataDir);
            var set = LoadTrustedMacs();
            set.Add(mac.Trim().ToUpperInvariant());
            File.WriteAllLines(TrustedLanPath, set);
        }
        catch { }
    }

    // #3 DNS Speed Benchmark (Current vs 1.1.1.1 vs 9.9.9.9)
    public static async Task<SecurityFinding> BenchmarkDnsAsync(string currentDns)
    {
        string firstDns = (currentDns ?? "").Split(',').FirstOrDefault()?.Trim() ?? "";
        double curMs = !string.IsNullOrWhiteSpace(firstDns) && firstDns != "—" ? await WifiScannerService.PingHostAsync(firstDns) : -1;
        double cfMs = await WifiScannerService.PingHostAsync("1.1.1.1");
        double q9Ms = await WifiScannerService.PingHostAsync("9.9.9.9");

        string Fmt(double v) => v >= 0 ? $"{v:0} ms" : "n/a";
        return new SecurityFinding
        {
            Status = "INFO",
            Check = "DNS Latency Comparison",
            Detail = $"Current ({firstDns}): {Fmt(curMs)} • Cloudflare 1.1.1.1: {Fmt(cfMs)} • Quad9 9.9.9.9: {Fmt(q9Ms)}",
            Recommendation = "Use Quad9 (9.9.9.9) for built-in malware blocking or 1.1.1.1 for fastest resolution."
        };
    }

    // #4 Windows Firewall Status Check
    public static Task<SecurityFinding> CheckWindowsFirewallAsync()
    {
        return Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall show allprofiles state",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using var proc = Process.Start(psi);
                string output = proc?.StandardOutput.ReadToEnd() ?? "";
                proc?.WaitForExit(3000);
                bool anyOff = output.IndexOf("OFF", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              output.IndexOf("WYŁ", StringComparison.OrdinalIgnoreCase) >= 0;
                return new SecurityFinding
                {
                    Status = anyOff ? "WARN" : "PASS",
                    Check = "Windows Firewall Profiles",
                    Detail = anyOff ? "One or more Windows Firewall profiles appear disabled." : "All Windows Firewall profiles are active.",
                    Recommendation = anyOff ? "Enable Windows Defender Firewall for Public and Private networks." : "Good! Keep firewall enabled on public Wi-Fi."
                };
            }
            catch
            {
                return new SecurityFinding { Status = "INFO", Check = "Windows Firewall", Detail = "Unable to query firewall status.", Recommendation = "Verify in Windows Security settings." };
            }
        });
    }

    // #5 Strong Password / Passphrase Generator (CSPRNG)
    public static string GenerateStrongPassword(int length = 20)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789!@#$%&*_-+";
        var bytes = new byte[length];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(bytes);
        var sb = new StringBuilder(length);
        foreach (byte b in bytes) sb.Append(chars[b % chars.Length]);
        return sb.ToString();
    }

    // #6 Gateway MAC / ARP Spoofing Guard
    public static SecurityFinding CheckGatewayMacPin(string gatewayIp, List<LanDeviceEntry> arpList)
    {
        var gw = arpList.FirstOrDefault(x => x.IpAddress == gatewayIp);
        if (gw == null)
            return new SecurityFinding { Status = "INFO", Check = "Gateway MAC Guard", Detail = $"Gateway {gatewayIp} not in current ARP cache.", Recommendation = "Ping the gateway first to populate ARP." };

        try
        {
            Directory.CreateDirectory(AppDataDir);
            if (!File.Exists(GatewayMacPath))
            {
                File.WriteAllText(GatewayMacPath, $"{gatewayIp}|{gw.MacAddress}");
                return new SecurityFinding { Status = "PASS", Check = "Gateway MAC Guard", Detail = $"Pinned router MAC: {gw.MacAddress} ({gw.Vendor})", Recommendation = "You will be alerted if your gateway MAC ever changes." };
            }
            string saved = File.ReadAllText(GatewayMacPath).Trim();
            string[] parts = saved.Split('|');
            if (parts.Length == 2 && parts[0] == gatewayIp && !parts[1].Equals(gw.MacAddress, StringComparison.OrdinalIgnoreCase))
            {
                return new SecurityFinding
                {
                    Status = "FAIL",
                    Check = "Gateway MAC Guard (ARP Alert)",
                    Detail = $"Router MAC CHANGED! Expected {parts[1]}, saw {gw.MacAddress}!",
                    Recommendation = "Possible ARP spoofing or router replacement. Verify your router immediately."
                };
            }
            return new SecurityFinding { Status = "PASS", Check = "Gateway MAC Guard", Detail = $"Router MAC verified: {gw.MacAddress} ({gw.Vendor})", Recommendation = "No ARP spoofing anomaly detected." };
        }
        catch
        {
            return new SecurityFinding { Status = "INFO", Check = "Gateway MAC Guard", Detail = $"Current MAC: {gw.MacAddress}", Recommendation = "Verify router MAC manually." };
        }
    }

    // #7 Router HTTPS / TLS Check
    public static Task<SecurityFinding> CheckRouterTlsAsync(string gatewayIp)
    {
        return Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(gatewayIp) || gatewayIp == "—")
                return new SecurityFinding { Status = "INFO", Check = "Router Admin TLS", Detail = "No gateway IP.", Recommendation = "Connect to Wi-Fi first." };
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                X509Certificate2? cert = null;
                var req = (HttpWebRequest)WebRequest.Create($"https://{gatewayIp}/");
                req.Timeout = 1800;
                req.ServerCertificateValidationCallback = (s, c, ch, err) =>
                {
                    if (c != null) cert = new X509Certificate2(c);
                    return true;
                };
                try { using var resp = req.GetResponse(); } catch { }
                if (cert != null)
                {
                    return new SecurityFinding
                    {
                        Status = "PASS",
                        Check = "Router Admin TLS/HTTPS",
                        Detail = $"HTTPS supported on {gatewayIp} (expires {cert.NotAfter:yyyy-MM-dd}).",
                        Recommendation = "Use https:// when logging into your router admin page."
                    };
                }
                return new SecurityFinding
                {
                    Status = "INFO",
                    Check = "Router Admin TLS/HTTPS",
                    Detail = $"No HTTPS certificate detected on {gatewayIp} (router may use HTTP only on LAN).",
                    Recommendation = "Avoid logging into HTTP-only router panels from untrusted devices."
                };
            }
            catch
            {
                return new SecurityFinding { Status = "INFO", Check = "Router Admin TLS/HTTPS", Detail = "HTTPS check unavailable.", Recommendation = "Prefer HTTPS for admin login if supported." };
            }
        });
    }

    // #8 Security Score History
    public static void RecordScoreHistory(int score, string grade, string ssid)
    {
        try
        {
            Directory.CreateDirectory(AppDataDir);
            if (!File.Exists(ScoreHistoryPath))
                File.WriteAllText(ScoreHistoryPath, "Timestamp,Score,Grade,SSID\n", Encoding.UTF8);
            File.AppendAllText(ScoreHistoryPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},{score},\"{grade}\",\"{ssid}\"\n", Encoding.UTF8);
        }
        catch { }
    }

    // #9 Full Audit of All Saved Wi-Fi Profiles
    public static Task<SecurityFinding> AuditAllSavedProfilesAsync(List<SavedWifiProfile> profiles)
    {
        return Task.Run(() =>
        {
            int risky = 0;
            var riskyNames = new List<string>();
            foreach (var p in profiles.Take(25))
            {
                var d = WifiScannerService.GetProfileDetails(p.Name);
                bool isOpen = d.Authentication.IndexOf("Open", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isWep = d.Authentication.IndexOf("WEP", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isOpen || isWep)
                {
                    risky++;
                    riskyNames.Add($"{p.Name} ({d.Authentication})");
                }
            }
            if (risky > 0)
            {
                return new SecurityFinding
                {
                    Status = "WARN",
                    Check = "Saved Profiles Audit",
                    Detail = $"{risky} risky saved profile(s): {string.Join(", ", riskyNames.Take(3))}",
                    Recommendation = "Forget old Open/WEP Wi-Fi profiles you no longer use."
                };
            }
            return new SecurityFinding
            {
                Status = "PASS",
                Check = "Saved Profiles Audit",
                Detail = $"Checked {Math.Min(25, profiles.Count)} saved profile(s) — none use Open/WEP.",
                Recommendation = "Periodically remove unused public Wi-Fi profiles."
            };
        });
    }

    // #10 Export Security Report HTML
    public static void ExportSecurityReportHtml(string path, SecurityAuditResult audit, CurrentConnectionInfo conn, List<LanDeviceEntry> lan)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'><title>Security Audit Report</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,sans-serif;background:#0f172a;color:#f8fafc;margin:28px}h1,h2{color:#38bdf8}.score{font-size:32px;font-weight:bold;color:#22c55e}table{width:100%;border-collapse:collapse;margin:12px 0;background:#1e293b}th,td{padding:8px 10px;border-bottom:1px solid #334155;text-align:left;font-size:13px}th{background:#0b1120;color:#94a3b8}</style></head><body>");
        sb.AppendLine($"<h1>Wi-Fi &amp; LAN Security Audit Report</h1><p>Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss} • Network: {WebUtility.HtmlEncode(conn.Ssid)}</p>");
        sb.AppendLine($"<div class='score'>{audit.Score} / 100 — {WebUtility.HtmlEncode(audit.Grade)}</div><p>{WebUtility.HtmlEncode(audit.Summary)}</p>");
        sb.AppendLine("<h2>Findings &amp; Recommendations</h2><table><tr><th>Status</th><th>Check</th><th>Details</th><th>Recommendation</th></tr>");
        foreach (var f in audit.Findings)
            sb.AppendLine($"<tr><td><b>{f.Status}</b></td><td>{WebUtility.HtmlEncode(f.Check)}</td><td>{WebUtility.HtmlEncode(f.Detail)}</td><td>{WebUtility.HtmlEncode(f.Recommendation)}</td></tr>");
        sb.AppendLine("</table><h2>LAN Devices (ARP Table)</h2><table><tr><th>IP</th><th>MAC</th><th>Vendor</th><th>Type</th></tr>");
        foreach (var d in lan)
            sb.AppendLine($"<tr><td>{d.IpAddress}</td><td>{d.MacAddress}</td><td>{WebUtility.HtmlEncode(d.Vendor)}</td><td>{WebUtility.HtmlEncode(d.Type)}</td></tr>");
        sb.AppendLine("</table></body></html>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }
}
