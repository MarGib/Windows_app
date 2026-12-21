> 🇬🇧 **English** | [🇵🇱 Polski](BatteryHealthMonitor-Guide.pl.md)

# Battery Health Monitor — User Guide

## What Is This App & Why Use It?

**Battery Health Monitor** is a **100% free, open-source, ultra-portable** Windows 10/11 utility that tells you the exact condition of your laptop battery in seconds — without installing anything and without background bloat.

| Benefit | Details |
|---|---|
| **Ultra-tiny size** | **~260 KB** single `.exe` (compared to 70–200 MB typical modern apps) |
| **100% Free & Open Source** | Released under **GPL-3.0** — no ads, no trials, no telemetry |
| **Zero installation** | Runs directly on built-in **`.NET Framework 4.8`** (included in Windows 10/11) |
| **Offline & Private** | All battery readings stay on your computer (internet is only opened if you click *Search Google*) |

## How to Use

1. Download **[`BatteryHealthMonitor.exe`](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe)** (~260 KB).
2. Double-click the file to launch. No installer, no admin rights required.
3. Read your battery health immediately from the main **Overview** screen.

## Features Explained

- **Battery Health & Wear (%)** — compares current *Full Charge Capacity* vs original *Design Capacity* (e.g. `48.8 / 67.3 Wh` → `72.5% health`, `27.5% wear`).
- **New Battery Runtime Gain (%)** — shows clearly how much longer a brand-new battery would run compared to your worn battery (e.g. `+38% longer`).
- **Runtime & Degradation Forecast** — live power draw / charge rate (W), voltage (V), estimated time remaining, and charging ETA.
- **Charger & Power Details** — current charge current, AC/battery state, cycle count, chemistry, and Windows power plan.
- **Device & Battery Replacement Lookup** — identifies your laptop model, serial number, and resolves generic ACPI battery names via the compatibility database (e.g. `ASUS Battery` → `C41N1904`). One click copies the query or searches Google for a replacement.
- **Live History & CSV Export** — tracks health over time locally and lets you export reports.
- **System Tray Mode** — minimizes to the notification area with a live hover tooltip showing charge %, health %, and power draw.
- **10 Languages & Custom Translations** — auto-detects your Windows OS language (EN, PL, DE, FR, IT, ES, NL, PT, CS, UK). You can add your own `.lang` file inside `lang/` — see [`BatteryHealthMonitor/lang/README.md`](../BatteryHealthMonitor/lang/README.md).
- **Dark / Light Theme** — instant toggle with saved preference.

## FAQ

**Why does it say "ASUS Battery" plus another code like "C41N1904"?**
Some manufacturers report a generic label over ACPI. The built-in compatibility database matches your laptop model to the exact replacement part number.

**Does it work on desktops or VMs without a battery?**
Yes — it launches cleanly and displays a notice that no battery is present.

**Can I run it from a USB stick?**
Yes. Copy the single `.exe` anywhere and run it.

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
