using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using WifiBluetoothRadar.Models;

namespace WifiBluetoothRadar.Services;

public static class BleAdvertisementService
{
    public static Task<List<BluetoothDeviceEntry>> ScanBeaconsAsync(int durationSeconds = 4)
    {
        return Task.Run(() =>
        {
            var results = new List<BluetoothDeviceEntry>();
            try
            {
                int sec = Math.Max(2, Math.Min(8, durationSeconds));
                string ps = $@"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
try {{
    Add-Type -AssemblyName System.Runtime.WindowsRuntime
    $null = [Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementWatcher, Windows.Devices.Bluetooth.Advertisement, ContentType=WindowsRuntime]
    $watcher = New-Object Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementWatcher
    $watcher.ScanningMode = [Windows.Devices.Bluetooth.Advertisement.BluetoothLEScanningMode]::Active
    $global:bleMap = @{{}}
    $handler = [Windows.Foundation.TypedEventHandler[Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementWatcher, Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementReceivedEventArgs]]{{
        param($sender, $args)
        $addr = '{{0:X12}}' -f $args.BluetoothAddress
        $mac = ($addr -replace '(..)(?!$)', '$1:')
        $rssi = $args.RawSignalStrengthInDBm
        $name = $args.Advertisement.LocalName
        $mfgList = $args.Advertisement.ManufacturerData
        $tag = 'BLE Beacon'
        $cidHex = ''
        if ($mfgList.Count -gt 0) {{
            $m = $mfgList[0]
            $cid = $m.CompanyId
            $cidHex = '0x' + $cid.ToString('X4')
            $bytes = New-Object byte[] $m.Data.Length
            $reader = [Windows.Storage.Streams.DataReader]::FromBuffer($m.Data)
            $reader.ReadBytes($bytes)
            if ($cid -eq 0x004C) {{
                if ($bytes.Length -gt 0 -and $bytes[0] -eq 0x12) {{ $tag = 'Apple AirTag / Find My' }}
                elseif ($bytes.Length -gt 0 -and $bytes[0] -eq 0x02) {{ $tag = 'Apple iBeacon' }}
                else {{ $tag = 'Apple BLE Device' }}
            }}
            elseif ($cid -eq 0x0075) {{ $tag = 'Samsung SmartTag / BLE' }}
            elseif ($cid -eq 0x0006) {{ $tag = 'Microsoft BLE' }}
            elseif ($cid -eq 0x00E0) {{ $tag = 'Google Fast Pair / BLE' }}
            elseif ($cid -eq 0x01DA) {{ $tag = 'Logitech BLE' }}
            elseif ($cid -eq 0x004D) {{ $tag = 'Tile / Tracker BLE' }}
        }}
        $global:bleMap[$mac] = ""$mac|$rssi|$name|$tag|$cidHex""
    }}
    $null = $watcher.add_Received($handler)
    $watcher.Start()
    Start-Sleep -Seconds {sec}
    $watcher.Stop()
    foreach ($v in $global:bleMap.Values) {{ Write-Output $v }}
}} catch {{
}}";

                string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };

                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    string output = proc.StandardOutput.ReadToEnd();
                    if (!proc.WaitForExit((sec + 6) * 1000)) { try { proc.Kill(); } catch { } }

                    foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = raw.Split('|');
                        if (parts.Length < 5) continue;
                        string mac = parts[0].Trim();
                        int rssi = int.TryParse(parts[1].Trim(), out int r) ? r : -99;
                        string localName = parts[2].Trim();
                        string tag = parts[3].Trim();
                        string cid = parts[4].Trim();

                        string displayName = !string.IsNullOrWhiteSpace(localName) ? localName : tag;
                        string dist = EstimateDistance(rssi);

                        results.Add(new BluetoothDeviceEntry
                        {
                            Address = mac,
                            Name = displayName,
                            DeviceType = tag.Contains("AirTag") || tag.Contains("SmartTag") || tag.Contains("Tile") ? "TRACKER" : "BLE Adv",
                            DeviceClass = tag,
                            IsConnected = false,
                            IsPaired = false,
                            Status = "Broadcasting",
                            RssiDisplay = $"{rssi} dBm ({dist})",
                            FirstSeen = DateTime.Now,
                            LastSeen = DateTime.Now,
                            SeenCount = 1,
                            ExtraInfo = $"RSSI: {rssi} dBm • ~{dist}" + (!string.IsNullOrWhiteSpace(cid) ? $" • Mfg: {cid}" : "")
                        });
                    }
                }
            }
            catch { }
            return results;
        });
    }

    public static string EstimateDistance(int rssiDbm)
    {
        if (rssiDbm >= -55) return "< 1 m";
        if (rssiDbm >= -67) return "1–3 m";
        if (rssiDbm >= -78) return "3–6 m";
        if (rssiDbm >= -88) return "6–12 m";
        return "> 12 m";
    }
}
