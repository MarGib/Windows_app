using System;
using System.Collections.Generic;

namespace WifiBluetoothRadar.Models;

public sealed class WifiNetworkEntry
{
    public string Ssid { get; set; } = "(Hidden)";
    public string Bssid { get; set; } = string.Empty;
    public string Vendor { get; set; } = "—";
    public string Band { get; set; } = "2.4 GHz";
    public int Channel { get; set; }
    public uint FrequencyKhz { get; set; }
    public int SignalPercent { get; set; }
    public int RssiDbm { get; set; }
    public string RadioType { get; set; } = "—";
    public string Security { get; set; } = "—";
    public int ChannelWidthMhz { get; set; } = 20;
    public int OverlappingCount { get; set; }
    public bool IsConnected { get; set; }
    public DateTime LastSeen { get; set; } = DateTime.Now;

    public string QualityLabel => SignalPercent >= 80 ? "Excellent" : SignalPercent >= 60 ? "Good" : SignalPercent >= 40 ? "Fair" : "Weak";
    public string BandDisplay => FrequencyKhz >= 5925000 ? "6 GHz" : (Channel > 14 ? "5 GHz" : "2.4 GHz");
    public string OverlapDisplay => OverlappingCount > 0 ? $"{OverlappingCount} AP" : "Clear";
    public string SearchableText => $"{Ssid} {Bssid} {Vendor} {Band} {Channel} {RadioType} {Security}".ToLowerInvariant();
}

public sealed class ChannelUsageInfo
{
    public string Band { get; set; } = "2.4 GHz";
    public int Channel { get; set; }
    public int DirectApCount { get; set; }
    public int OverlappingApCount { get; set; }
    public int StrongestRssi { get; set; } = -100;
    public int InterferenceScore { get; set; } // 0 = clean, 100 = congested
    public string Rating { get; set; } = "Free";
    public string ApList { get; set; } = string.Empty;
}

public sealed class CurrentConnectionInfo
{
    public bool IsConnected { get; set; }
    public string InterfaceName { get; set; } = "—";
    public string AdapterDescription { get; set; } = "—";
    public string ProfileName { get; set; } = "—";
    public string Ssid { get; set; } = "Disconnected";
    public string Bssid { get; set; } = "—";
    public string Band { get; set; } = "—";
    public int Channel { get; set; }
    public int SignalPercent { get; set; }
    public int RssiDbm { get; set; } = -100;
    public uint RxRateMbps { get; set; }
    public uint TxRateMbps { get; set; }
    public string RadioType { get; set; } = "—";
    public string IpAddress { get; set; } = "—";
    public string Gateway { get; set; } = "—";
    public string DnsServers { get; set; } = "—";
    public string QualityLabel => !IsConnected ? "Disconnected" : SignalPercent >= 80 ? "Excellent" : SignalPercent >= 60 ? "Good" : SignalPercent >= 40 ? "Fair" : "Weak";
}

public sealed class SignalSample
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public int SignalPercent { get; set; }
    public int RssiDbm { get; set; }
    public uint RxMbps { get; set; }
    public string Label { get; set; } = string.Empty;
}

public sealed class WalkCheckpoint
{
    public string Room { get; set; } = string.Empty;
    public string Timestamp { get; set; } = string.Empty;
    public string Ssid { get; set; } = string.Empty;
    public int Channel { get; set; }
    public int SignalPercent { get; set; }
    public int RssiDbm { get; set; }
    public uint RxMbps { get; set; }
    public uint TxMbps { get; set; }
    public string Quality { get; set; } = string.Empty;
}

public sealed class BluetoothDeviceEntry
{
    public string Address { get; set; } = string.Empty;
    public string Name { get; set; } = "(Unnamed)";
    public string DeviceType { get; set; } = "Classic";
    public string DeviceClass { get; set; } = "Unknown";
    public bool IsConnected { get; set; }
    public bool IsPaired { get; set; }
    public string Status { get; set; } = "Seen";
    public string RssiDisplay { get; set; } = "—";
    public DateTime FirstSeen { get; set; } = DateTime.Now;
    public DateTime LastSeen { get; set; } = DateTime.Now;
    public int SeenCount { get; set; } = 1;
    public string Alias { get; set; } = string.Empty;
    public string ExtraInfo { get; set; } = string.Empty;

    public string FirstSeenText => FirstSeen.ToString("HH:mm:ss");
    public string LastSeenText => LastSeen.ToString("HH:mm:ss");
    public string SearchableText => $"{Name} {Alias} {Address} {DeviceType} {DeviceClass} {Status} {ExtraInfo}".ToLowerInvariant();
}

public sealed class SavedWifiProfile
{
    public string Name { get; set; } = string.Empty;
    public string InterfaceName { get; set; } = string.Empty;
}

public sealed class WifiProfileDetails
{
    public string Name { get; set; } = string.Empty;
    public string Authentication { get; set; } = "—";
    public string Cipher { get; set; } = "—";
    public string ConnectionMode { get; set; } = "—";
    public string Password { get; set; } = string.Empty;
    public bool HasPassword => !string.IsNullOrEmpty(Password);
}

public sealed class PresenceEventEntry
{
    public string Time { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty; // Wi-Fi / BT
    public string EventType { get; set; } = string.Empty; // + NEW / - LOST
    public string Name { get; set; } = string.Empty;
    public string Identifier { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
}
