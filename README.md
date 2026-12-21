> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# Windows_app

> **[⬇ Download BatteryHealthMonitor.exe (Portable, ~260 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe)** — Windows 10/11, no installation required.

A collection of lightweight, modern portable utilities for **Windows 10/11**. Each application lives in its own folder and runs **portably out of the box** on the built-in **`.NET Framework 4.8`** — no installer, no extra runtimes, instant startup.

## Applications

| App | Description | Size | Runtime |
|---|---|---|---|
| **[BatteryHealthMonitor](BatteryHealthMonitor/)** | Battery health & wear (%), **how much longer a brand-new battery would last (%)**, runtime & degradation forecasts, live power charts, **battery compatibility lookup** (e.g. `ASUS Battery` → `C41N1904`), full device/battery identity, one-click Google replacement search, **system tray icon**, **EN / PL** (auto-detected from OS). | **~208 KB** *(base 163 KB; includes custom `.ico` & EN/PL)* | `.NET Framework 4.8` *(built into Windows 10/11)* |

### Preview — BatteryHealthMonitor

![BatteryHealthMonitor Overview](BatteryHealthMonitor/screenshots/en/01-przeglad.png)

## Build the portable executable

```powershell
dotnet build BatteryHealthMonitor\BatteryHealthMonitor.csproj -c Release -o BatteryHealthMonitor\publish\ultra-portable
```

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
