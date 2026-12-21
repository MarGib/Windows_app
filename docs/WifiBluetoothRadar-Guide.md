> 🇬🇧 **English** | [🇵🇱 Polski](WifiBluetoothRadar-Guide.pl.md)

# Wi-Fi & Bluetooth Radar — User Guide

> **[⬇ Download WifiBluetoothRadar.exe (~115 KB, Portable)](https://github.com/MarGib/Windows_app/raw/main/releases/WifiBluetoothRadar.exe)** — **100% Free**, **Open Source (`GPL-3.0`)**, built on Windows 10/11 built-in **`.NET Framework 4.8`**.

## Why Use It?
- **Ultra-tiny (~115 KB)** single executable — launches instantaneously from anywhere or a USB drive.
- **Native Windows APIs (`wlanapi.dll` & `bthprops.cpl`)** — real RSSI dBm, link speed, and Bluetooth discovery without external drivers or heavy runtimes.
- **Walk-around Wi-Fi testing** — see exact signal strength and Rx/Tx speed live as you move from room to room.
- **Automatic Bluetooth logging** — saves every discovered device and its timestamps to `bt_history.csv`.

## All 5 Tabs Explained
1. **Wi-Fi Scanner** — shows every nearby AP with `Signal %`, `RSSI (dBm)`, `Band`, `Channel`, `Overlap`, `Radio` (Wi-Fi 4/5/6/7), `Security`, `Vendor` (OUI), and `BSSID (MAC)`. Includes text filter, band filter (`All Bands` / `2.4 GHz` / `5 GHz` / `6 GHz`), `● Live` toggle, `Copy BSSID`, `CSV` export, and `🔍 Vendor`.
2. **Channel Radar** — displays the **Best Free 2.4 GHz & 5 GHz Channel** cards, smooth **overlapping spectrum bell curves**, and the **Channel Congestion & Interference Ranking** (`0–100` noise score, direct vs overlapping AP count).
3. **Live Walk Test** — giant **Signal % / dBm** meter, connected AP details, **Rx / Tx Mbps** link speed, live scrolling chart (configurable `0.5 s` / `1.0 s` / `2.0 s` / `3.0 s` interval), and **Room Checkpoints** (`📍 Mark Spot`) so you can record and compare rooms side-by-side.
4. **Bluetooth Live** — live polling scanner combining Classic Bluetooth (`bthprops.cpl`) and Windows BLE/PnP devices. Tracks `First Seen`, `Last Seen`, and `Seen #`, with **Auto-save `bt_history.csv`**, filter, `Export CSV`, and `Clear Log`.
5. **Wi-Fi Tools** — active connection summary (SSID, BSSID, IP, Gateway, DNS, Adapter), live **Gateway & `1.1.1.1` Ping test**, **Saved Wi-Fi Profiles**, `Open Log Folder`, `Flush DNS`, and shortcuts to Network Adapters / Bluetooth Settings.

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
