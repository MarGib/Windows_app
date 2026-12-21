> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# Wi-Fi & Bluetooth Radar (`WifiBluetoothRadar`)

> **[⬇ Download WifiBluetoothRadar.exe (Portable, ~115 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/WifiBluetoothRadar.exe)** — **100% Free**, **Open Source (`GPL-3.0`)**, zero installer, built on Windows 10/11 built-in **`.NET Framework 4.8`**.  
> 📘 **[User Guide (EN)](../docs/WifiBluetoothRadar-Guide.md)** • **[Poradnik (PL)](../docs/WifiBluetoothRadar-Guide.pl.md)**

## Screenshots

### Wi-Fi Scanner (Native `wlanapi.dll` + RSSI dBm + Vendor OUI)
![Wi-Fi Scanner](screenshots/01-wifi-scanner.png)

### Channel Radar & Overlap Spectrum (2.4 / 5 GHz)
![Channel Radar](screenshots/02-channel-radar.png)

### Live Walk-Test Signal Meter & Room Checkpoints
![Live Walk Test](screenshots/03-walk-test.png)

### Bluetooth Live Scanner & Device History Logger
![Bluetooth Live](screenshots/04-bluetooth-live.png)

### Wi-Fi Tools, Ping & Saved Profiles
![Wi-Fi Tools](screenshots/05-wifi-tools.png)

### Light Mode Preview
![Channel Radar Light](screenshots/06-channel-radar-light.png)

## Features
- **Native Wi-Fi Scanner (`wlanapi.dll`)**: SSID, BSSID/MAC, Signal %, real **RSSI (dBm)**, Band (2.4 / 5 / 6 GHz), Channel, Radio type (Wi-Fi 4/5/6/7), Security, Overlap count, Vendor OUI lookup, band filter, live auto-refresh, CSV export.
- **Channel Radar**: smooth overlapping spectrum curves (2.4 GHz & 5 GHz), interference/noise ranking (0–100), and **Best Free Channel recommendations**.
- **Live Walk Test**: large real-time Signal % / dBm meter, Rx/Tx link speed (Mbps), scrolling history chart (0.5 s / 1 s / 2 s / 3 s), and **Room Checkpoint markers** (`Mark Spot`).
- **Bluetooth Live Scanner**: native Classic BT (`bthprops.cpl`) + BLE/PnP discovery, live polling, **auto-logging to `bt_history.csv`** (First Seen, Last Seen, Seen #), search filter, CSV export.
- **Wi-Fi Tools**: active connection details (IP/GW/DNS/Adapter), live Gateway & `1.1.1.1` ping test, saved Wi-Fi profiles, quick shortcuts.
- **10 Languages** (+ custom `lang/*.lang`), Dark / Light theme, System Tray icon with live Wi-Fi & BT tooltip.

## Build (Portable)
```powershell
dotnet build WifiBluetoothRadar.csproj -c Release -o publish\ultra-portable
```

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
