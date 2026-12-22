> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# Windows_app

![License: GPL-3.0](https://img.shields.io/badge/License-GPL--3.0-blue.svg)
![Platform: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6.svg)
![Runtime: .NET Framework 4.8](https://img.shields.io/badge/Runtime-.NET%204.8%20(Built--in)-success.svg)
![Free & Portable](https://img.shields.io/badge/Price-100%25%20Free%20%26%20Portable-brightgreen.svg)

> **[⬇ BatteryHealthMonitor (~260 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe)** • **[⬇ SystemInspector (~224 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** • **[⬇ WifiBluetoothRadar (~216 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/WifiBluetoothRadar.exe)** • **[⬇ TidyVault (~236 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)**  
> **100% free, open-source, ultra-tiny portable utilities for Windows 10/11** — zero installer, zero ads, zero extra runtimes.

Each application lives in its own folder and runs **directly out of the box** on the built-in **`.NET Framework 4.8`** that ships with every Windows 10/11 PC. **All four tools together take less than 1 MB!**

## Applications

| App | What It Does | Size | Guide | Download |
|---|---|---|---|---|
| **[BatteryHealthMonitor](BatteryHealthMonitor/)** | Battery health & wear (%), **how much longer a new battery would last (%)**, runtime & degradation forecasts, charger details, live power chart, **compatibility lookup** (e.g. `ASUS Battery` → `C41N1904`), Google replacement search, **system tray icon**, **10 languages**. | **~260 KB** | [User Guide](docs/BatteryHealthMonitor-Guide.md) | [⬇ .exe](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe) |
| **[SystemInspector](SystemInspector/)** | Ultra-fast hardware inspector (**~150 ms scan**, 170+ fields): SMBIOS, BIOS/UEFI/CMOS, RAM per module (**soldered vs upgradeable**), Drivers (+ Open Folder), **Processes Manager** (CPU%, IO, Parent, End Tree), **Diagnostics** (Disk Health/SMART, RAM test, Speed Test), **TCP Ports**, PowerToys-style **Tools & Wi-Fi**, **PNG/HTML/TXT/CSV** export. | **~224 KB** | [User Guide](docs/SystemInspector-Guide.md) | [⬇ .exe](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe) |
| **[WifiBluetoothRadar](WifiBluetoothRadar/)** | Native **Wi-Fi analyzer** (`wlanapi.dll`), **channel overlap spectrum & best free channel**, **live walk-test signal meter** (dBm, Rx/Tx Mbps, Geiger audio, floorplan heatmap), **Bluetooth/BLE & AirTag radar** with live presence log, **Security Audit** (saved profile audit, Gateway MAC guard, DNS bench, HTML report), **custom aliases**, **10 languages**. | **~216 KB** | [User Guide](docs/WifiBluetoothRadar-Guide.md) | [⬇ .exe](https://github.com/MarGib/Windows_app/raw/main/releases/WifiBluetoothRadar.exe) |
| **[TidyVault](TidyVault/)** | **Deep Windows & browser cache cleaner** (risk pills, mini bars, DISM, old installers), **SHA-256 duplicate finder + `🌍 Everywhere` all-drive scan**, **similar photos (`dHash`)**, **smart organizer + content/EXIF auto-rename (`Undo`)**, **Backup & Restore Vault** (`AES-256`, OneDrive/USB, `manifest.csv`), **Apps/Winget migration**, **Orphan AppData inspector**, **macOS-style Quick Look (`Space`)**, **right-click menus on all 7 tables**, **Toast**, **Drag & Drop**, **10 languages**. | **~236 KB** | [User Guide](docs/TidyVault-Guide.md) | [⬇ .exe](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe) |

### Preview — Battery Health Monitor (Animated Tour)
![BatteryHealthMonitor Preview](BatteryHealthMonitor/screenshots/preview.gif)

### Preview — System Inspector (Animated Tour)
![SystemInspector Preview](SystemInspector/screenshots/preview.gif)

### Preview — Wi-Fi & Bluetooth Radar (Animated Tour)
![WifiBluetoothRadar Preview](WifiBluetoothRadar/screenshots/preview.gif)

### Preview — TidyVault (Animated Tour)
![TidyVault Preview](TidyVault/screenshots/preview.gif)

## Documentation & Guides

- **[Battery Health Monitor — User Guide (EN)](docs/BatteryHealthMonitor-Guide.md)** • **[Poradnik (PL)](docs/BatteryHealthMonitor-Guide.pl.md)**
- **[System Inspector — User Guide (EN)](docs/SystemInspector-Guide.md)** • **[Poradnik (PL)](docs/SystemInspector-Guide.pl.md)**
- **[Wi-Fi & Bluetooth Radar — User Guide (EN)](docs/WifiBluetoothRadar-Guide.md)** • **[Poradnik (PL)](docs/WifiBluetoothRadar-Guide.pl.md)**
- **[TidyVault — User Guide (EN)](docs/TidyVault-Guide.md)** • **[Poradnik (PL)](docs/TidyVault-Guide.pl.md)**
- **[Custom Language Packs Guide](BatteryHealthMonitor/lang/README.md)** — add your own translation with a simple `.lang` file.
- **[Ready-to-Run Portable Builds (`releases/`)](releases/README.md)** — direct `.exe` downloads, also published under **[Releases](https://github.com/MarGib/Windows_app/releases/latest)**.

## Carry Them Everywhere on a USB Stick

Because every app is a **standalone, zero-install portable `.exe`** (~216–260 KB each — **all four together are under 1 MB!**), you can simply copy them onto a **USB flash drive / pendrive** and carry your entire Windows toolkit everywhere. Plug it into any Windows 10/11 PC, double-click, and they launch **immediately** — no installer, no admin rights required, no traces left behind.

## Why So Small?

Most modern desktop utilities bundle a 70–200 MB runtime with every download. These apps target **`.NET Framework 4.8`**, which is already pre-installed on Windows 10 and Windows 11, so the compiled executables are only **~216–260 KB**, launch instantaneously, and leave no clutter behind.

## Build From Source

```powershell
dotnet build BatteryHealthMonitor\BatteryHealthMonitor.csproj -c Release -o BatteryHealthMonitor\publish\ultra-portable
dotnet build SystemInspector\SystemInspector.csproj -c Release -o SystemInspector\publish\ultra-portable
dotnet build WifiBluetoothRadar\WifiBluetoothRadar.csproj -c Release -o WifiBluetoothRadar\publish\ultra-portable
dotnet build TidyVault\TidyVault.csproj -c Release -o TidyVault\publish\ultra-portable
```

## License

Licensed under the **[GNU General Public License v3.0 (GPL-3.0)](LICENSE)**.

**Why GPL-3.0?**
- ✅ **100% free** to download, use, share, and modify for personal or commercial use.
- ✅ **Always stays free & open** — any modified version redistributed to others must also remain open source under GPL-3.0.
- ✅ **No warranty ("AS IS")** — standard open-source protection for the author.

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
