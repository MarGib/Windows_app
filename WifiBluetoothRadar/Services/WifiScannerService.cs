using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WifiBluetoothRadar.Models;

namespace WifiBluetoothRadar.Services;

public static class WifiScannerService
{
    private const int WLAN_API_VERSION = 2;
    private const int WLAN_INTF_OPCODE_CURRENT_CONNECTION = 7;

    [DllImport("wlanapi.dll")]
    private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanScan(IntPtr hClientHandle, ref Guid pInterfaceGuid, IntPtr pDot11Ssid, IntPtr pIeData, IntPtr pReserved);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanGetNetworkBssList(
        IntPtr hClientHandle,
        ref Guid pInterfaceGuid,
        IntPtr pDot11Ssid,
        int dot11BssType,
        bool bSecurityEnabled,
        IntPtr pReserved,
        out IntPtr ppWlanBssList);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanQueryInterface(
        IntPtr hClientHandle,
        ref Guid pInterfaceGuid,
        int opCode,
        IntPtr pReserved,
        out uint pdwDataSize,
        out IntPtr ppData,
        out int pWlanOpcodeValueType);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr pMemory);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WLAN_INTERFACE_INFO
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strInterfaceDescription;
        public int isState;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DOT11_SSID
    {
        public uint uSSIDLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] ucSSID;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_RATE_SET
    {
        public uint uRateSetLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 126)]
        public ushort[] usRateSet;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_BSS_ENTRY
    {
        public DOT11_SSID dot11Ssid;
        public uint uPhyId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        public byte[] dot11Bssid;
        public int dot11BssType;
        public int dot11BssPhyType;
        public int lRssi;
        public uint uLinkQuality;
        [MarshalAs(UnmanagedType.I1)]
        public bool bInRegDomain;
        public ushort usBeaconPeriod;
        public ulong ullTimestamp;
        public ulong ullHostTimestamp;
        public ushort usCapabilityInformation;
        public uint ulChCenterFrequency;
        public WLAN_RATE_SET wlanRateSet;
        public uint ulIeOffset;
        public uint ulIeSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_ASSOCIATION_ATTRIBUTES
    {
        public DOT11_SSID dot11Ssid;
        public int dot11BssType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        public byte[] dot11Bssid;
        public int dot11PhyType;
        public uint uDot11PhyIndex;
        public uint wlanSignalQuality;
        public uint ulRxRate;
        public uint ulTxRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_SECURITY_ATTRIBUTES
    {
        [MarshalAs(UnmanagedType.I1)]
        public bool bSecurityEnabled;
        [MarshalAs(UnmanagedType.I1)]
        public bool bOneXEnabled;
        public int dot11AuthAlgorithm;
        public int dot11CipherAlgorithm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WLAN_CONNECTION_ATTRIBUTES
    {
        public int isState;
        public int wlanConnectionMode;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strProfileName;
        public WLAN_ASSOCIATION_ATTRIBUTES wlanAssociationAttributes;
        public WLAN_SECURITY_ATTRIBUTES wlanSecurityAttributes;
    }

    public static void TriggerHardwareScan()
    {
        IntPtr handle = IntPtr.Zero;
        IntPtr ifList = IntPtr.Zero;
        try
        {
            if (WlanOpenHandle(WLAN_API_VERSION, IntPtr.Zero, out _, out handle) != 0) return;
            if (WlanEnumInterfaces(handle, IntPtr.Zero, out ifList) != 0) return;
            int count = Marshal.ReadInt32(ifList);
            int size = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));
            IntPtr ptr = IntPtr.Add(ifList, 8);
            for (int i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<WLAN_INTERFACE_INFO>(ptr);
                var guid = info.InterfaceGuid;
                WlanScan(handle, ref guid, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                ptr = IntPtr.Add(ptr, size);
            }
        }
        catch { }
        finally
        {
            if (ifList != IntPtr.Zero) WlanFreeMemory(ifList);
            if (handle != IntPtr.Zero) WlanCloseHandle(handle, IntPtr.Zero);
        }
    }

    public static (CurrentConnectionInfo Connection, List<WifiNetworkEntry> Networks) ScanAll(bool triggerRescan = false)
    {
        if (triggerRescan)
        {
            TriggerHardwareScan();
        }

        var conn = new CurrentConnectionInfo();
        var results = new List<WifiNetworkEntry>();
        IntPtr handle = IntPtr.Zero;
        IntPtr ifList = IntPtr.Zero;

        try
        {
            if (WlanOpenHandle(WLAN_API_VERSION, IntPtr.Zero, out _, out handle) == 0 &&
                WlanEnumInterfaces(handle, IntPtr.Zero, out ifList) == 0)
            {
                int count = Marshal.ReadInt32(ifList);
                int ifSize = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));
                IntPtr ifPtr = IntPtr.Add(ifList, 8);

                for (int i = 0; i < count; i++)
                {
                    var iface = Marshal.PtrToStructure<WLAN_INTERFACE_INFO>(ifPtr);
                    var guid = iface.InterfaceGuid;
                    ifPtr = IntPtr.Add(ifPtr, ifSize);

                    // Current connection attributes
                    if (iface.isState == 1) // connected
                    {
                        if (WlanQueryInterface(handle, ref guid, WLAN_INTF_OPCODE_CURRENT_CONNECTION, IntPtr.Zero, out _, out IntPtr dataPtr, out _) == 0 && dataPtr != IntPtr.Zero)
                        {
                            try
                            {
                                var ca = Marshal.PtrToStructure<WLAN_CONNECTION_ATTRIBUTES>(dataPtr);
                                conn.IsConnected = true;
                                conn.AdapterDescription = iface.strInterfaceDescription;
                                conn.ProfileName = ca.strProfileName;
                                conn.Ssid = DecodeSsid(ca.wlanAssociationAttributes.dot11Ssid);
                                conn.Bssid = FormatMac(ca.wlanAssociationAttributes.dot11Bssid);
                                conn.SignalPercent = (int)Math.Min(100, ca.wlanAssociationAttributes.wlanSignalQuality);
                                conn.RssiDbm = QualityToDbm(conn.SignalPercent);
                                conn.RxRateMbps = ca.wlanAssociationAttributes.ulRxRate / 1000;
                                conn.TxRateMbps = ca.wlanAssociationAttributes.ulTxRate / 1000;
                                conn.RadioType = DecodePhyType(ca.wlanAssociationAttributes.dot11PhyType);
                            }
                            finally
                            {
                                WlanFreeMemory(dataPtr);
                            }
                        }
                    }

                    // BSS list (every individual AP/radio with real RSSI dBm + frequency)
                    if (WlanGetNetworkBssList(handle, ref guid, IntPtr.Zero, 3 /* any */, false, IntPtr.Zero, out IntPtr bssList) == 0 && bssList != IntPtr.Zero)
                    {
                        try
                        {
                            uint numItems = (uint)Marshal.ReadInt32(bssList, 4);
                            int entrySize = Marshal.SizeOf(typeof(WLAN_BSS_ENTRY));
                            IntPtr entryPtr = IntPtr.Add(bssList, 8);

                            for (int j = 0; j < numItems; j++)
                            {
                                var bss = Marshal.PtrToStructure<WLAN_BSS_ENTRY>(entryPtr);
                                entryPtr = IntPtr.Add(entryPtr, entrySize);

                                string ssid = DecodeSsid(bss.dot11Ssid);
                                string bssid = FormatMac(bss.dot11Bssid);
                                int ch = FrequencyToChannel(bss.ulChCenterFrequency);
                                string band = bss.ulChCenterFrequency >= 5925000 ? "6 GHz" : (bss.ulChCenterFrequency >= 4900000 ? "5 GHz" : "2.4 GHz");
                                bool privacy = (bss.usCapabilityInformation & 0x0010) != 0;

                                var item = new WifiNetworkEntry
                                {
                                    Ssid = string.IsNullOrWhiteSpace(ssid) ? "(Hidden)" : ssid,
                                    Bssid = bssid,
                                    Vendor = LookupVendor(bssid),
                                    FrequencyKhz = bss.ulChCenterFrequency,
                                    Channel = ch,
                                    Band = band,
                                    SignalPercent = (int)Math.Min(100, bss.uLinkQuality),
                                    RssiDbm = bss.lRssi,
                                    RadioType = DecodePhyType(bss.dot11BssPhyType),
                                    Security = privacy ? "WPA2/WPA3" : "Open",
                                    ChannelWidthMhz = band == "2.4 GHz" ? 20 : 40,
                                    IsConnected = conn.IsConnected && bssid.Equals(conn.Bssid, StringComparison.OrdinalIgnoreCase),
                                    LastSeen = DateTime.Now
                                };
                                if (item.IsConnected)
                                {
                                    conn.Channel = ch;
                                    conn.Band = band;
                                    conn.RssiDbm = bss.lRssi;
                                }
                                results.Add(item);
                            }
                        }
                        finally
                        {
                            WlanFreeMemory(bssList);
                        }
                    }
                }
            }
        }
        catch { }
        finally
        {
            if (ifList != IntPtr.Zero) WlanFreeMemory(ifList);
            if (handle != IntPtr.Zero) WlanCloseHandle(handle, IntPtr.Zero);
        }

        // Enrich IP / Gateway / DNS from NetworkInterface
        EnrichIpInfo(conn);

        // Fallback to netsh if native BSS returned empty
        if (results.Count == 0)
        {
            results = FallbackNetshScan();
        }

        // Deduplicate by BSSID keeping strongest reading
        var dedup = results
            .GroupBy(n => string.IsNullOrWhiteSpace(n.Bssid) ? $"{n.Ssid}_{n.Channel}" : n.Bssid, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.SignalPercent).First())
            .OrderByDescending(x => x.IsConnected)
            .ThenByDescending(x => x.SignalPercent)
            .ToList();

        ComputeOverlaps(dedup);
        return (conn, dedup);
    }

    private static void ComputeOverlaps(List<WifiNetworkEntry> nets)
    {
        foreach (var n in nets)
        {
            int overlap = 0;
            foreach (var other in nets)
            {
                if (ReferenceEquals(n, other)) continue;
                if (n.Band != other.Band) continue;
                if (n.Band == "2.4 GHz")
                {
                    if (Math.Abs(n.Channel - other.Channel) <= 4) overlap++;
                }
                else
                {
                    if (n.Channel == other.Channel) overlap++;
                }
            }
            n.OverlappingCount = overlap;
        }
    }

    public static (List<ChannelUsageInfo> Channels24, List<ChannelUsageInfo> Channels5, string Best24, string Best5) AnalyzeChannels(List<WifiNetworkEntry> nets)
    {
        var ch24 = new List<ChannelUsageInfo>();
        for (int c = 1; c <= 13; c++)
        {
            var direct = nets.Where(n => n.Band == "2.4 GHz" && n.Channel == c).ToList();
            var overlapping = nets.Where(n => n.Band == "2.4 GHz" && n.Channel != c && Math.Abs(n.Channel - c) <= 4).ToList();
            double score = 0;
            foreach (var a in direct) score += 28.0 * Math.Max(0.25, a.SignalPercent / 100.0);
            foreach (var a in overlapping)
            {
                double distFactor = 1.0 - (Math.Abs(a.Channel - c) * 0.2);
                score += 18.0 * distFactor * Math.Max(0.2, a.SignalPercent / 100.0);
            }
            int finalScore = (int)Math.Min(100, Math.Round(score));
            ch24.Add(new ChannelUsageInfo
            {
                Band = "2.4 GHz",
                Channel = c,
                DirectApCount = direct.Count,
                OverlappingApCount = overlapping.Count,
                StrongestRssi = direct.Count > 0 ? direct.Max(x => x.RssiDbm) : (overlapping.Count > 0 ? overlapping.Max(x => x.RssiDbm) : -100),
                InterferenceScore = finalScore,
                Rating = finalScore <= 15 ? "Best" : finalScore <= 40 ? "Good" : finalScore <= 70 ? "Busy" : "Crowded",
                ApList = string.Join(", ", direct.Select(x => x.Ssid).Take(4))
            });
        }

        int[] std5 = { 36, 40, 44, 48, 52, 56, 60, 64, 100, 104, 108, 112, 116, 120, 124, 128, 132, 136, 140, 149, 153, 157, 161, 165 };
        var ch5 = new List<ChannelUsageInfo>();
        foreach (int c in std5)
        {
            var direct = nets.Where(n => n.Band == "5 GHz" && n.Channel == c).ToList();
            double score = direct.Sum(a => 32.0 * Math.Max(0.25, a.SignalPercent / 100.0));
            int finalScore = (int)Math.Min(100, Math.Round(score));
            ch5.Add(new ChannelUsageInfo
            {
                Band = "5 GHz",
                Channel = c,
                DirectApCount = direct.Count,
                OverlappingApCount = 0,
                StrongestRssi = direct.Count > 0 ? direct.Max(x => x.RssiDbm) : -100,
                InterferenceScore = finalScore,
                Rating = finalScore == 0 ? "Free" : finalScore <= 35 ? "Good" : finalScore <= 70 ? "Busy" : "Crowded",
                ApList = string.Join(", ", direct.Select(x => x.Ssid).Take(4))
            });
        }

        var best24Candidate = ch24.Where(c => c.Channel == 1 || c.Channel == 6 || c.Channel == 11)
            .OrderBy(c => c.InterferenceScore).ThenBy(c => c.DirectApCount).First();
        var best5Candidate = ch5.Where(c => c.Channel <= 48 || c.Channel >= 149)
            .OrderBy(c => c.InterferenceScore).ThenBy(c => c.DirectApCount).First();

        return (
            ch24,
            ch5,
            $"Ch {best24Candidate.Channel} ({best24Candidate.Rating}, {100 - best24Candidate.InterferenceScore}% clear)",
            $"Ch {best5Candidate.Channel} ({best5Candidate.Rating}, {100 - best5Candidate.InterferenceScore}% clear)"
        );
    }

    public static List<SavedWifiProfile> GetSavedProfiles()
    {
        var list = new List<SavedWifiProfile>();
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "wlan show profiles",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using var proc = Process.Start(psi);
            if (proc == null) return list;
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(4000);

            foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!raw.Contains(":")) continue;
                int idx = raw.IndexOf(':');
                string left = raw.Substring(0, idx).Trim();
                string right = raw.Substring(idx + 1).Trim();
                if (string.IsNullOrWhiteSpace(right)) continue;
                if (left.IndexOf("Profile", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    left.IndexOf("Profil", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    left.IndexOf("profil", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (!list.Any(p => p.Name.Equals(right, StringComparison.OrdinalIgnoreCase)))
                        list.Add(new SavedWifiProfile { Name = right, InterfaceName = "Wi-Fi" });
                }
            }
        }
        catch { }
        return list;
    }

    public static WifiProfileDetails GetProfileDetails(string profileName)
    {
        var details = new WifiProfileDetails { Name = profileName };
        if (string.IsNullOrWhiteSpace(profileName)) return details;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = $"wlan show profile name=\"{profileName.Replace("\"", "")}\" key=clear",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.GetEncoding(852)
            };
            using var proc = Process.Start(psi);
            if (proc == null) return details;
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(4000);

            foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int idx = raw.IndexOf(':');
                if (idx <= 0) continue;
                string key = raw.Substring(0, idx).Trim();
                string val = raw.Substring(idx + 1).Trim();
                if (string.IsNullOrWhiteSpace(val)) continue;

                if (key.Equals("Authentication", StringComparison.OrdinalIgnoreCase) ||
                    key.IndexOf("Uwierzytelnianie", StringComparison.OrdinalIgnoreCase) >= 0)
                    details.Authentication = val;
                else if (key.Equals("Cipher", StringComparison.OrdinalIgnoreCase) ||
                         key.IndexOf("Szyfr", StringComparison.OrdinalIgnoreCase) >= 0)
                    details.Cipher = val;
                else if (key.IndexOf("Connection mode", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         key.IndexOf("Tryb po", StringComparison.OrdinalIgnoreCase) >= 0)
                    details.ConnectionMode = val;
                else if (key.IndexOf("Key Content", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         key.IndexOf("Zawarto", StringComparison.OrdinalIgnoreCase) >= 0 && key.IndexOf("klucza", StringComparison.OrdinalIgnoreCase) >= 0)
                    details.Password = val;
            }
        }
        catch { }
        return details;
    }

    public static async Task<double> PingHostAsync(string host)
    {
        if (string.IsNullOrWhiteSpace(host) || host == "—") return -1;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, 1500);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : -1;
        }
        catch { return -1; }
    }

    private static void EnrichIpInfo(CurrentConnectionInfo conn)
    {
        try
        {
            var iface = NetworkInterface.GetAllNetworkInterfaces()
                .FirstOrDefault(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up);
            if (iface == null) return;
            conn.InterfaceName = iface.Name;
            var props = iface.GetIPProperties();
            var ipv4 = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
            if (ipv4 != null) conn.IpAddress = ipv4.Address.ToString();
            var gw = props.GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
            if (gw != null) conn.Gateway = gw.Address.ToString();
            var dns = props.DnsAddresses.Where(d => d.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Select(d => d.ToString()).Take(2);
            string dnsStr = string.Join(", ", dns);
            if (!string.IsNullOrWhiteSpace(dnsStr)) conn.DnsServers = dnsStr;
        }
        catch { }
    }

    private static List<WifiNetworkEntry> FallbackNetshScan()
    {
        var nets = new List<WifiNetworkEntry>();
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "wlan show networks mode=bssid",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using var proc = Process.Start(psi);
            if (proc == null) return nets;
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(5000);

            string curSsid = "(Hidden)";
            string curAuth = "—";
            WifiNetworkEntry? cur = null;

            foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = raw.Trim();
                if (Regex.IsMatch(line, @"^SSID\s+\d+\s*:", RegexOptions.IgnoreCase))
                {
                    string val = line.Substring(line.IndexOf(':') + 1).Trim();
                    curSsid = string.IsNullOrWhiteSpace(val) ? "(Hidden)" : val;
                }
                else if (line.StartsWith("Authentication", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Uwierzytelnianie", StringComparison.OrdinalIgnoreCase))
                {
                    curAuth = line.Substring(line.IndexOf(':') + 1).Trim();
                }
                else if (Regex.IsMatch(line, @"^BSSID\s+\d+\s*:", RegexOptions.IgnoreCase))
                {
                    string bssid = line.Substring(line.IndexOf(':') + 1).Trim().ToUpperInvariant();
                    cur = new WifiNetworkEntry
                    {
                        Ssid = curSsid,
                        Bssid = bssid,
                        Vendor = LookupVendor(bssid),
                        Security = curAuth
                    };
                    nets.Add(cur);
                }
                else if (cur != null && (line.StartsWith("Signal", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Sygna", StringComparison.OrdinalIgnoreCase)))
                {
                    var m = Regex.Match(line, @"(\d+)");
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int pct))
                    {
                        cur.SignalPercent = pct;
                        cur.RssiDbm = QualityToDbm(pct);
                    }
                }
                else if (cur != null && (line.StartsWith("Channel", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Kana", StringComparison.OrdinalIgnoreCase)))
                {
                    var m = Regex.Match(line, @"(\d+)");
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int ch))
                    {
                        cur.Channel = ch;
                        cur.Band = ch > 14 ? "5 GHz" : "2.4 GHz";
                    }
                }
                else if (cur != null && (line.StartsWith("Radio type", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Typ radia", StringComparison.OrdinalIgnoreCase)))
                {
                    cur.RadioType = line.Substring(line.IndexOf(':') + 1).Trim();
                }
            }
        }
        catch { }
        return nets;
    }

    public static int FrequencyToChannel(uint freqKhz)
    {
        int mhz = (int)(freqKhz / 1000);
        if (mhz == 2484) return 14;
        if (mhz >= 2412 && mhz <= 2472) return (mhz - 2407) / 5;
        if (mhz >= 5000 && mhz < 5900) return (mhz - 5000) / 5;
        if (mhz >= 5955 && mhz <= 7115) return (mhz - 5950) / 5;
        return 0;
    }

    public static int QualityToDbm(int quality) => Math.Max(-100, Math.Min(-30, (quality / 2) - 100));

    private static string DecodeSsid(DOT11_SSID ssid)
    {
        if (ssid.ucSSID == null || ssid.uSSIDLength == 0) return string.Empty;
        int len = (int)Math.Min(ssid.uSSIDLength, (uint)ssid.ucSSID.Length);
        return Encoding.UTF8.GetString(ssid.ucSSID, 0, len).TrimEnd('\0');
    }

    private static string FormatMac(byte[]? mac)
    {
        if (mac == null || mac.Length < 6) return "—";
        return string.Join(":", mac.Take(6).Select(b => b.ToString("X2")));
    }

    private static string DecodePhyType(int phy) => phy switch
    {
        4 => "802.11a",
        5 => "802.11b",
        6 => "802.11g",
        7 => "802.11n (Wi-Fi 4)",
        8 => "802.11ac (Wi-Fi 5)",
        9 => "802.11ad",
        10 => "802.11ax (Wi-Fi 6)",
        11 => "802.11be (Wi-Fi 7)",
        _ => $"PHY-{phy}"
    };

    private static readonly Dictionary<string, string> OuiPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["50:C7:BF"] = "TP-Link", ["C0:25:E9"] = "TP-Link", ["EC:08:6B"] = "TP-Link", ["E8:DE:27"] = "TP-Link", ["F4:F2:6D"] = "TP-Link", ["B0:4E:26"] = "TP-Link",
        ["18:D6:C7"] = "TP-Link", ["D8:0D:17"] = "TP-Link", ["98:DA:C4"] = "TP-Link", ["AC:84:C6"] = "TP-Link", ["60:32:B1"] = "TP-Link",
        ["04:D9:F5"] = "ASUS", ["2C:FD:A1"] = "ASUS", ["AC:9E:17"] = "ASUS", ["F0:79:59"] = "ASUS", ["38:D5:47"] = "ASUS", ["08:60:6E"] = "ASUS",
        ["24:A4:3C"] = "Ubiquiti", ["78:8A:20"] = "Ubiquiti", ["F0:9F:C2"] = "Ubiquiti", ["B4:FB:E4"] = "Ubiquiti", ["74:83:C2"] = "Ubiquiti",
        ["CC:2D:E0"] = "MikroTik", ["E4:8D:8C"] = "MikroTik", ["4C:5E:0C"] = "MikroTik", ["D4:CA:6D"] = "MikroTik", ["B8:69:F4"] = "MikroTik",
        ["A0:63:91"] = "Netgear", ["C4:04:15"] = "Netgear", ["28:C6:8E"] = "Netgear", ["E0:91:F5"] = "Netgear",
        ["C8:3A:35"] = "Tenda", ["D8:32:14"] = "Tenda", ["04:95:E6"] = "Tenda",
        ["28:6E:D4"] = "Huawei", ["48:46:FB"] = "Huawei", ["00:E0:FC"] = "Huawei", ["F4:E3:FB"] = "Huawei",
        ["34:CE:00"] = "Xiaomi", ["50:64:2B"] = "Xiaomi", ["7C:1D:D9"] = "Xiaomi", ["28:6C:07"] = "Xiaomi",
        ["38:2C:4A"] = "ASUS", ["BC:EE:7B"] = "ASUS", ["00:1A:2B"] = "Cisco", ["F8:72:EA"] = "Cisco",
        ["DC:A6:32"] = "Raspberry Pi", ["B8:27:EB"] = "Raspberry Pi", ["E4:5F:01"] = "Raspberry Pi",
        ["F0:18:98"] = "Apple", ["A4:83:E7"] = "Apple", ["3C:22:FB"] = "Apple",
        ["00:0C:43"] = "Ralink/MediaTek", ["78:44:76"] = "ZTE", ["60:E3:27"] = "TP-Link", ["14:CC:20"] = "TP-Link",
        ["E8:D2:FF"] = "Orange / Sagemcom", ["3C:17:10"] = "Orange / FunBox", ["70:0B:01"] = "Orange / Sagemcom", ["64:75:DA"] = "Orange / Wi-Fi 7",
        ["00:04:EA"] = "HP Printer", ["8C:DE:F9"] = "Xiaomi / Redmi", ["A0:F3:C1"] = "TP-Link",
        ["34:31:C4"] = "AVM FRITZ!Box", ["5C:49:79"] = "AVM FRITZ!Box", ["9C:C7:A6"] = "AVM FRITZ!Box", ["E0:28:6D"] = "AVM FRITZ!Box",
        ["00:18:E7"] = "D-Link", ["1C:7E:E5"] = "D-Link", ["28:10:7B"] = "D-Link", ["90:94:E4"] = "D-Link",
        ["00:14:BF"] = "Linksys", ["C0:56:27"] = "Linksys", ["58:6D:8F"] = "Linksys", ["68:7F:74"] = "Linksys",
        ["24:0A:C4"] = "Espressif ESP32", ["30:AE:A4"] = "Espressif ESP32", ["84:CC:A8"] = "Espressif ESP32", ["A4:CF:12"] = "Espressif ESP32",
        ["00:17:88"] = "Philips Hue", ["00:0E:58"] = "Sonos", ["94:9F:3E"] = "Sonos", ["B8:E9:37"] = "Sonos",
        ["00:15:5D"] = "Microsoft Hyper-V", ["00:50:56"] = "VMware", ["08:00:27"] = "VirtualBox",
        ["3C:84:6A"] = "TP-Link", ["54:AF:97"] = "TP-Link", ["74:DA:88"] = "TP-Link", ["B4:B0:24"] = "TP-Link",
        ["10:7B:44"] = "ASUS", ["70:8B:CD"] = "ASUS", ["04:42:1A"] = "ASUS", ["2C:4D:54"] = "ASUS",
        ["D4:6E:0E"] = "TP-Link", ["E4:F0:42"] = "Google Nest", ["F4:F5:D8"] = "Google Nest", ["54:60:09"] = "Google Nest",
        ["00:1E:58"] = "D-Link", ["00:24:01"] = "D-Link", ["48:5D:36"] = "Sagemcom", ["E8:F1:B0"] = "Sagemcom",
        ["CC:50:E3"] = "Espressif ESP", ["D8:BF:C0"] = "Espressif ESP", ["24:62:AB"] = "Espressif ESP",
        ["30:B5:C2"] = "TP-Link", ["50:3E:AA"] = "TP-Link", ["98:48:27"] = "TP-Link", ["A4:2B:B0"] = "TP-Link",
        ["00:26:B6"] = "Askey / ISP", ["40:16:7E"] = "ASUS", ["78:24:AF"] = "ASUS", ["9C:5C:8E"] = "ASUS",
        ["18:A6:F7"] = "TP-Link", ["C4:6E:1F"] = "TP-Link", ["F8:1A:67"] = "TP-Link", ["E0:D3:1A"] = "Cisco",
        ["A0:D0:5B"] = "Samsung", ["30:13:8B"] = "HP / Consumer", ["D8:8C:79"] = "Google Nest / Chromecast",
        ["00:1A:11"] = "Google", ["3C:5A:B4"] = "Google", ["F4:F5:E8"] = "Google", ["D4:F5:47"] = "Google",
        ["00:16:6C"] = "Samsung", ["1C:AF:05"] = "Samsung", ["34:23:BA"] = "Samsung", ["5C:0A:5B"] = "Samsung", ["88:32:9B"] = "Samsung",
        ["00:26:AB"] = "Seiko Epson", ["00:25:00"] = "Apple", ["28:CF:E9"] = "Apple", ["38:C9:86"] = "Apple", ["64:B0:A6"] = "Apple",
        ["7C:6D:62"] = "Apple", ["A8:86:DD"] = "Apple", ["BC:92:6B"] = "Apple", ["D0:23:DB"] = "Apple", ["F4:37:B7"] = "Apple",
        ["00:0C:E7"] = "MediaTek", ["00:1E:C2"] = "Apple", ["00:23:DF"] = "Apple", ["18:E7:F4"] = "Apple",
        ["14:98:77"] = "Apple", ["84:38:35"] = "Apple", ["98:01:A7"] = "Apple", ["DC:A9:04"] = "Apple",
        ["00:21:6A"] = "Intel", ["00:24:D6"] = "Intel", ["34:13:E8"] = "Intel", ["5C:51:4F"] = "Intel", ["80:86:F2"] = "Intel",
        ["AC:FD:CE"] = "Intel", ["F8:63:3F"] = "Intel", ["40:EC:99"] = "Intel", ["D0:AB:D5"] = "Intel",
        ["00:0F:E2"] = "H3C / HP", ["00:17:A4"] = "HP", ["3C:D9:2B"] = "HP", ["9C:B6:54"] = "HP", ["E4:11:5B"] = "HP",
        ["00:1C:BF"] = "Intel", ["00:1D:E0"] = "Intel", ["10:BF:48"] = "ASUS", ["74:D0:2B"] = "ASUS", ["D4:5D:64"] = "ASUS",
        ["00:08:9B"] = "QNAP NAS", ["00:11:32"] = "Synology NAS", ["90:09:D0"] = "Synology NAS",
        ["B8:27:EB"] = "Raspberry Pi", ["2C:CF:67"] = "Raspberry Pi 5", ["D8:3A:DD"] = "Raspberry Pi",
        ["00:E0:4C"] = "Realtek", ["54:04:A6"] = "ASUS", ["18:31:BF"] = "ASUS", ["B0:6E:BF"] = "ASUS"
    };

    public static string LookupVendorPublic(string mac) => LookupVendor(mac);

    private static string LookupVendor(string mac)
    {
        if (string.IsNullOrWhiteSpace(mac) || mac.Length < 8) return "—";
        string prefix = mac.Substring(0, 8).ToUpperInvariant();
        if (OuiPrefixes.TryGetValue(prefix, out string? v)) return v;
        if (prefix.Length >= 2)
        {
            byte first = byte.TryParse(prefix.Substring(0, 2), NumberStyles.HexNumber, null, out var b) ? b : (byte)0;
            if ((first & 0x02) != 0) return "Randomized / LAA";
        }
        return "—";
    }
}
