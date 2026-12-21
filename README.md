> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# Windows_app

> **[⬇ Download BatteryHealthMonitor.exe (~260 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe)** • **[⬇ Download SystemInspector.exe (~120 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** — Windows 10/11, no installation required.

A collection of lightweight, modern portable utilities for **Windows 10/11**. Each application lives in its own folder and runs **portably out of the box** on the built-in **`.NET Framework 4.8`** — no installer, no extra runtimes, instant startup.

## Applications

| App | Description | Size | Runtime |
|---|---|---|---|
| **[BatteryHealthMonitor](BatteryHealthMonitor/)** | Battery health & wear (%), **how much longer a brand-new battery would last (%)**, runtime & degradation forecasts, live power charts, **battery compatibility lookup** (e.g. `ASUS Battery` → `C41N1904`), full device/battery identity, one-click Google replacement search, **system tray icon**, **10 languages** (auto-detected from OS). | **~260 KB** | `.NET Framework 4.8` |
| **[SystemInspector](SystemInspector/)** | Ultra-fast PC & laptop hardware inspector (~180 ms scan): SMBIOS, BIOS/UEFI/EC/CMOS probes, motherboard, per-module RAM (Part Number & S/N), CPU, NVMe/volumes, GPU, network, battery, instant global search, TXT/CSV export. | **~120 KB** | `.NET Framework 4.8` |

### Preview — BatteryHealthMonitor

![BatteryHealthMonitor Overview](BatteryHealthMonitor/screenshots/en/01-przeglad.png)

## Ready-to-Run Portable Builds (`releases/`)

Pre-built, standalone `.exe` files are kept in the **[`releases/`](releases/)** folder and automatically published under **[Releases](https://github.com/MarGib/Windows_app/releases/latest)** on the right sidebar. Just download and run — no installation needed.

## Build the portable executable

```powershell
dotnet build BatteryHealthMonitor\BatteryHealthMonitor.csproj -c Release -o BatteryHealthMonitor\publish\ultra-portable
```

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
