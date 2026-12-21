> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# System Inspector (SystemInspector)

> **[⬇ Download SystemInspector.exe (Portable, ~224 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** — runs instantly on **Windows 10 & Windows 11** using the built-in **`.NET Framework 4.8`**. Zero installer, zero WMI lag, scans **170+ hardware & driver properties in ~150 ms**.  
> 📘 **[Read the Complete User Manual (every feature & button)](../docs/SystemInspector-Guide.md)**

## Screenshots

### Summary
![Summary](screenshots/01-summary.png)

### All Specs (Instant Search)
![All Specs](screenshots/02-all-specs.png)

### RAM & Motherboard (SMBIOS Type 17)
![RAM & Board](screenshots/03-ram-board.png)

### Device Drivers (+ Open Folder)
![Drivers](screenshots/04-drivers.png)

### Processes Manager (CPU%, IO KB/s, Parent PID, End Tree, Priority)
![Processes](screenshots/06-processes.png)

### Diagnostics (Disk Health, RAM Test, Network Speed Test)
![Diagnostics](screenshots/08-diagnostics.png)

### Network Adapters & Open TCP Ports
![Network & Ports](screenshots/07-network-ports.png)

### PowerToys-Style Service Tools, Repair Commands, Temp Cleaner & Wi-Fi Scanner
![Tools & Wi-Fi](screenshots/05-tools-wifi.png)

## What It Collects (Draft v0.1)
- **Computer & OS**: Manufacturer, exact Model, Series/Family, SKU, Serial Number, UUID, Chassis Type, Windows edition/build, install date, uptime, Boot Mode, Secure Boot, TPM.
- **BIOS / UEFI / CMOS**: Vendor, Version, Release Date, EC Firmware version, SMBIOS version, and Voltage Probes (notes transparently when OEM ACPI does not expose CMOS battery voltage).
- **CPU**: Full model, Socket, Physical Cores / Threads, Base / Max Clock, L1/L2/L3 Cache sizes.
- **Motherboard**: Manufacturer, Model, Version, Serial Number, Asset Tag, Expansion Slots (PCIe / M.2).
- **RAM (per module)**: Slot locator, Capacity, Type (DDR3/DDR4/DDR5/LPDDR4/LPDDR5), Form Factor, Speed, **Manufacturer**, **Part Number**, **Serial Number**, Voltage.
- **Storage & GPU**: Physical disks, NVMe/SATA/USB bus, volumes (size/free/FS), GPUs (driver version/date/VRAM), connected monitors.
- **Network, Audio & Battery**: Adapters, MAC, speed, IP/GW/DNS, audio controllers, live battery health/wear/capacity.
- **Instant Global Search**: Filter across all collected fields in real time, copy selected values, search Google, or export **TXT / CSV**.
- **Dark / Light Theme**, HiDPI `PerMonitorV2` manifest, auto-fit window.

## Build (Portable)

```powershell
dotnet build SystemInspector.csproj -c Release -o publish\ultra-portable
```

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
