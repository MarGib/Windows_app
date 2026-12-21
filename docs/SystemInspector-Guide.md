> 🇬🇧 **English** | [🇵🇱 Polski](SystemInspector-Guide.pl.md)

# System Inspector — User Guide

## What Is This App & Why Use It?

**System Inspector** is a **100% free, open-source, ultra-portable** PC hardware collector, diagnostics suite, and service toolbox for **Windows 10/11**. It scans **170+ hardware, firmware, and driver fields in ~150 ms** and packs 9 full tabs into a single **~224 KB** executable.

| Benefit | Details |
|---|---|
| **Ultra-tiny size** | **~224 KB** single `.exe` — smaller than a single smartphone photo |
| **Blazing fast** | Full system scan in **~150 ms** (no slow WMI delays) |
| **100% Free & Open Source** | Licensed under **GPL-3.0** — no ads, no paywalls, no tracking |
| **Zero installation** | Uses built-in **`.NET Framework 4.8`** on every Windows 10/11 PC |
| **Service-ready** | Built for PC technicians, upgrades, troubleshooting, and quick audits |

## How to Use

1. Download **[`SystemInspector.exe`](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** (~224 KB).
2. Double-click to launch. *(Optional: Run as Administrator to unlock SMART disk temperature and wear %.)*
3. Use the top **Global Search bar** to filter any component, serial number, SKU, part number, or driver instantly.

## All 9 Tabs Explained

1. **Summary** — overview cards for Computer Identity, CPU, RAM usage, Motherboard/BIOS/CMOS, Storage & GPU, OS/Security/Battery.
2. **All Specs (Search)** — searchable flat table of all 170+ collected hardware and firmware fields with **Copy Value** and **Search Google**.
3. **RAM & Board** — every physical memory module from SMBIOS Type 17 (Slot, Capacity, Type, Form Factor, Speed MT/s, Manufacturer, Part Number, Serial Number). Automatically detects **soldered RAM** (`Row of chips`) vs **empty upgradeable slots** and shows motherboard/BIOS info.
4. **Storage & GPU** — logical volumes (size/free/used/FS) and graphics adapters (VRAM, driver version & date).
5. **Drivers** — full list of installed device drivers with instant filter, **Open Folder** (jumps straight to the `.inf` file), and **Search Update**.
6. **Processes** — live Process Manager showing `PID`, `CPU %`, `RAM (MB)`, `IO (KB/s)`, `Threads`, `Handles`, `Children`, and `Parent (PID)`. Includes **↑ Parent** highlight, **End**, **End Tree**, **Priority** menu, **Live / Pause** toggle, and file location launcher.
7. **Diagnostics** — three built-in health checks:
   - **Disk Health & Volume Status** — physical disk health (`Healthy` / warnings), bus/media type, firmware, optional SMART temperature & wear % (as Admin), and free-space checks.
   - **RAM Health & Integrity Test** — fast 64 MB test writing and verifying 3 bit patterns (`0xAA`, `0x55`, XOR) + throughput (MB/s), plus one-click **Windows Memory Diagnostic (`mdsched.exe`)**.
   - **Network Speed Test** — measures **Ping (ms)** (`1.1.1.1` / `8.8.8.8`) and **Download speed (Mbps / MB/s)** over TLS 1.2 via Cloudflare Edge.
8. **Network** — network adapters (MAC, speed, IP, gateway/DNS) and **Active TCP Connections & Open Ports** scanner with PID and process name.
9. **Tools & Wi-Fi** — PowerToys-style launcher for 24 Windows utilities (Registry Editor, Device Manager, Disk Management, Defrag/Trim, Services, Event Viewer, Group Policy, Power Options, etc.), **Copy OEM BIOS Key**, **Admin Repair shortcuts** (`sfc /scannow`, `DISM`, `chkdsk`, `Flush DNS`, `powercfg /energy`), **Temp Cleaner**, **Compare CSV**, **Wi-Fi Scanner**, and **Startup Programs**.

## Header Quick Actions

- **Language Selector (10 languages)** — auto-detects OS language; supports custom `lang/*.lang` files.
- **◐ Theme Toggle** — Dark / Light mode saved between sessions.
- **⚡ Bench** — fast 2-second CPU + Disk mini-benchmark.
- **PNG / HTML / TXT / CSV** — export a shareable `1200×630` hardware spec card (`PNG`) or full inventory reports.
- **Tray** — minimizes to the system tray showing live `CPU %` and `RAM %`.

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
