using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WifiBluetoothRadar.Models;

namespace WifiBluetoothRadar.Services;

public sealed class SecurityFinding
{
    public string Status { get; set; } = "INFO"; // PASS, WARN, FAIL, INFO
    public string Check { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class LanDeviceEntry
{
    public string IpAddress { get; set; } = string.Empty;
    public string MacAddress { get; set; } = string.Empty;
    public string Vendor { get; set; } = "—";
    public string Alias { get; set; } = string.Empty;
    public string Type { get; set; } = "Dynamic";
}

public sealed class SecurityAuditResult
{
    public int Score { get; set; }
    public string Grade { get; set; } = "—";
    public string Summary { get; set; } = string.Empty;
    public List<SecurityFinding> Findings { get; set; } = new();
}

public static class SecurityAuditService
{
    private static readonly string[] CommonWeakPasswords =
    {
        "12345678", "123456789", "1234567890", "password", "qwerty", "qwerty123",
        "admin123", "wifi1234", "internet", "haslo123", "letmein", "00000000", "11111111"
    };

    public static SecurityAuditResult RunAudit(
        CurrentConnectionInfo conn,
        List<WifiNetworkEntry> nets,
        WifiProfileDetails? activeProfile,
        List<string> rogueWarnings)
    {
        var result = new SecurityAuditResult();
        int score = 100;

        // 1. Connection encryption check
        if (!conn.IsConnected)
        {
            result.Findings.Add(new SecurityFinding
            {
                Status = "INFO",
                Check = "Wi-Fi Connection",
                Detail = "Not currently connected to a Wi-Fi network.",
                Recommendation = "Connect to your home Wi-Fi to audit its encryption and settings."
            });
            score = 0;
        }
        else
        {
            string auth = activeProfile?.Authentication ?? "";
            string cipher = activeProfile?.Cipher ?? "";

            if (auth.IndexOf("Open", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                score -= 45;
                result.Findings.Add(new SecurityFinding
                {
                    Status = "FAIL",
                    Check = "Wi-Fi Encryption",
                    Detail = $"Connected to an OPEN (unencrypted) network: {conn.Ssid}",
                    Recommendation = "Enable WPA2-AES or WPA3 immediately on your router."
                });
            }
            else if (auth.IndexOf("WEP", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                score -= 40;
                result.Findings.Add(new SecurityFinding
                {
                    Status = "FAIL",
                    Check = "Legacy WEP Encryption",
                    Detail = $"{conn.Ssid} uses WEP, which is completely obsolete.",
                    Recommendation = "Switch router security to WPA2-Personal (AES/CCMP) or WPA3."
                });
            }
            else if (auth.IndexOf("WPA3", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                result.Findings.Add(new SecurityFinding
                {
                    Status = "PASS",
                    Check = "Modern WPA3 Encryption",
                    Detail = $"{conn.Ssid} uses {auth} ({cipher}).",
                    Recommendation = "Excellent! Keep router firmware updated."
                });
            }
            else if (auth.IndexOf("WPA2", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (cipher.IndexOf("TKIP", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    score -= 15;
                    result.Findings.Add(new SecurityFinding
                    {
                        Status = "WARN",
                        Check = "Legacy TKIP Cipher",
                        Detail = $"{conn.Ssid} uses {auth} with TKIP instead of AES/CCMP.",
                        Recommendation = "Change router cipher setting from TKIP/Auto to AES (CCMP) only."
                    });
                }
                else
                {
                    result.Findings.Add(new SecurityFinding
                    {
                        Status = "PASS",
                        Check = "Strong WPA2-AES Encryption",
                        Detail = $"{conn.Ssid} uses {auth} ({(string.IsNullOrWhiteSpace(cipher) ? "CCMP" : cipher)}).",
                        Recommendation = "Consider enabling WPA3-Transition or WPA3 if your router supports it."
                    });
                }
            }
            else if (auth.IndexOf("WPA", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                score -= 25;
                result.Findings.Add(new SecurityFinding
                {
                    Status = "WARN",
                    Check = "Legacy WPA1 Encryption",
                    Detail = $"{conn.Ssid} uses older WPA1 ({cipher}).",
                    Recommendation = "Upgrade router security to WPA2-AES or WPA3."
                });
            }
            else
            {
                result.Findings.Add(new SecurityFinding
                {
                    Status = "INFO",
                    Check = "Active Network Encryption",
                    Detail = $"Connected to {conn.Ssid} ({conn.RadioType}).",
                    Recommendation = "Select your active SSID in Wi-Fi Tools to inspect exact auth/cipher."
                });
            }

            // 2. Password strength audit (local only, never transmitted)
            if (activeProfile != null && activeProfile.HasPassword)
            {
                var (pwStatus, pwScoreDelta, pwDetail, pwRec) = AuditPasswordStrength(activeProfile.Password);
                score += pwScoreDelta;
                result.Findings.Add(new SecurityFinding
                {
                    Status = pwStatus,
                    Check = "Saved Wi-Fi Password Strength",
                    Detail = pwDetail,
                    Recommendation = pwRec
                });
            }

            // 3. DNS privacy check
            string dns = conn.DnsServers ?? "";
            if (dns.Contains("1.1.1.1") || dns.Contains("9.9.9.9") || dns.Contains("8.8.8.8") || dns.Contains("1.0.0.1"))
            {
                result.Findings.Add(new SecurityFinding
                {
                    Status = "PASS",
                    Check = "DNS Configuration",
                    Detail = $"Using known public DNS ({dns}).",
                    Recommendation = "Good! Consider DNS-over-HTTPS (DoH) in Windows settings for extra privacy."
                });
            }
            else if (!string.IsNullOrWhiteSpace(dns) && dns != "—")
            {
                result.Findings.Add(new SecurityFinding
                {
                    Status = "INFO",
                    Check = "DNS Configuration",
                    Detail = $"Using router/ISP default DNS ({dns}).",
                    Recommendation = "Optionally switch to Quad9 (9.9.9.9) or Cloudflare (1.1.1.1) for malware filtering/privacy."
                });
            }

            // 4. Signal quality check
            if (conn.RssiDbm < -78 && conn.RssiDbm > -100)
            {
                score -= 5;
                result.Findings.Add(new SecurityFinding
                {
                    Status = "WARN",
                    Check = "Weak Signal / Stability",
                    Detail = $"Current signal is weak ({conn.RssiDbm} dBm).",
                    Recommendation = "Move closer to the router or switch channel using Channel Radar."
                });
            }
        }

        // 5. Rogue AP / Evil Twin check
        if (rogueWarnings.Count > 0)
        {
            score -= 25;
            result.Findings.Add(new SecurityFinding
            {
                Status = "FAIL",
                Check = "Rogue AP / Evil Twin Check",
                Detail = string.Join(" | ", rogueWarnings.Take(2)),
                Recommendation = "Verify whether you own all APs broadcasting this SSID. Do not enter credentials on unknown APs."
            });
        }
        else
        {
            result.Findings.Add(new SecurityFinding
            {
                Status = "PASS",
                Check = "Rogue AP / Evil Twin Check",
                Detail = "No duplicate SSIDs with conflicting encryption or vendors detected.",
                Recommendation = "Keep monitoring when connecting in public locations."
            });
        }

        // 6. Nearby Open networks awareness
        int openCount = nets.Count(n => n.Security.Equals("Open", StringComparison.OrdinalIgnoreCase));
        if (openCount > 0)
        {
            result.Findings.Add(new SecurityFinding
            {
                Status = "INFO",
                Check = "Nearby Open Networks",
                Detail = $"{openCount} unencrypted (Open) network(s) detected in range.",
                Recommendation = "Disable auto-connect for public/open networks to avoid accidental connections."
            });
        }

        // 7. Standard router hardening reminders
        result.Findings.Add(new SecurityFinding
        {
            Status = "INFO",
            Check = "Router Hardening Checklist",
            Detail = "Essential settings Windows cannot verify remotely.",
            Recommendation = "Disable WPS • Change default router admin password • Enable Guest Wi-Fi for IoT • Turn off WAN remote management • Update firmware."
        });

        result.Score = Math.Max(0, Math.Min(100, score));
        result.Grade = !conn.IsConnected ? "N/A"
            : result.Score >= 90 ? "A (Excellent)"
            : result.Score >= 75 ? "B (Good)"
            : result.Score >= 55 ? "C (Fair)"
            : "D (Needs Action)";
        result.Summary = !conn.IsConnected
            ? "Connect to Wi-Fi to run a full security audit."
            : $"{result.Findings.Count(f => f.Status == "PASS")} passed • {result.Findings.Count(f => f.Status == "WARN")} warning(s) • {result.Findings.Count(f => f.Status == "FAIL")} critical";

        return result;
    }

    private static (string Status, int Delta, string Detail, string Rec) AuditPasswordStrength(string pw)
    {
        if (CommonWeakPasswords.Contains(pw.ToLowerInvariant()))
            return ("FAIL", -30, $"Length {pw.Length} — matches a very common weak password!", "Change your Wi-Fi password immediately to 12+ random characters.");

        int classes = 0;
        if (pw.Any(char.IsLower)) classes++;
        if (pw.Any(char.IsUpper)) classes++;
        if (pw.Any(char.IsDigit)) classes++;
        if (pw.Any(c => !char.IsLetterOrDigit(c))) classes++;

        if (pw.Length < 10)
            return ("WARN", -15, $"Short password ({pw.Length} chars, {classes}/4 character types).", "Use at least 12–16 characters mixing letters, numbers, and symbols.");

        if (pw.Length >= 14 && classes >= 3)
            return ("PASS", 0, $"Strong password ({pw.Length} chars, {classes}/4 character types). Checked locally only.", "Great passphrase strength — keep it unique to this router.");

        return ("PASS", 0, $"Acceptable password ({pw.Length} chars, {classes}/4 character types). Checked locally only.", "For maximum protection, consider 14+ characters with mixed character types.");
    }

    public static Task<List<LanDeviceEntry>> GetLanArpDevicesAsync()
    {
        return Task.Run(() =>
        {
            var list = new List<LanDeviceEntry>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "arp.exe",
                    Arguments = "-a",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.ASCII
                };
                using var proc = Process.Start(psi);
                if (proc == null) return list;
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(3000);

                var rx = new Regex(@"^\s*(\d+\.\d+\.\d+\.\d+)\s+([0-9a-fA-F-]{17})\s+(\S+)", RegexOptions.Multiline);
                foreach (Match m in rx.Matches(output))
                {
                    string ip = m.Groups[1].Value;
                    string mac = m.Groups[2].Value.Replace('-', ':').ToUpperInvariant();
                    string type = m.Groups[3].Value;

                    // Filter out broadcast/multicast noise
                    if (ip.EndsWith(".255") || mac == "FF:FF:FF:FF:FF:FF" || ip.StartsWith("224.") || ip.StartsWith("239."))
                        continue;

                    list.Add(new LanDeviceEntry
                    {
                        IpAddress = ip,
                        MacAddress = mac,
                        Vendor = WifiScannerService.LookupVendorPublic(mac),
                        Type = type
                    });
                }
            }
            catch { }
            return list
                .GroupBy(x => x.IpAddress)
                .Select(g => g.First())
                .OrderBy(x => x.IpAddress)
                .ToList();
        });
    }
}
