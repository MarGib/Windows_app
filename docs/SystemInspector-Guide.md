> 🇬🇧 **English** | [🇵🇱 Polski](SystemInspector-Guide.pl.md)

# System Inspector — Complete User Manual

> **[⬇ Download SystemInspector.exe (~224 KB, Portable)](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** — **100% Free**, **Open Source (`GPL-3.0`)**, zero installer, runs on Windows 10/11 built-in **`.NET Framework 4.8`**.

## Table of Contents
1. [Quick Start & Requirements](#1-quick-start--requirements)
2. [Header Bar & Global Actions](#2-header-bar--global-actions)
3. [Global Search Bar](#3-global-search-bar)
4. [Tab 1 — Summary](#4-tab-1--summary)
5. [Tab 2 — All Specs (Search)](#5-tab-2--all-specs-search)
6. [Tab 3 — RAM & Board](#6-tab-3--ram--board)
7. [Tab 4 — Storage & GPU](#7-tab-4--storage--gpu)
8. [Tab 5 — Drivers](#8-tab-5--drivers)
9. [Tab 6 — Processes Manager](#9-tab-6--processes-manager)
10. [Tab 7 — Diagnostics (Disk, RAM, Speed)](#10-tab-7--diagnostics-disk-ram-speed)
11. [Tab 8 — Network & Open TCP Ports](#11-tab-8--network--open-tcp-ports)
12. [Tab 9 — Tools & Wi-Fi](#12-tab-9--tools--wi-fi)
13. [System Tray, Theme, Languages & Settings](#13-system-tray-theme-languages--settings)
14. [Command-Line Options](#14-command-line-options)
15. [Common Troubleshooting & Service Workflows](#15-common-troubleshooting--service-workflows)
16. [FAQ & Privacy](#16-faq--privacy)

---

## 1. Quick Start & Requirements

- **OS:** Windows 10 or Windows 11 (64-bit recommended; works on 32-bit too).
- **Runtime:** Built-in **`.NET Framework 4.8`** (already pre-installed on Windows 10/11).
- **Disk footprint:** **~224 KB** single executable — runs cleanly from Desktop, Downloads, or a USB drive.
- **Permissions:** Works without Administrator rights. Run **as Administrator** only when you want:
  - SMART disk temperature and wear % in **Diagnostics**.
  - Terminating protected/elevated processes in **Processes**.
  - Launching elevated repair tools (`sfc`, `DISM`, `chkdsk`).

---

## 2. Header Bar & Global Actions

![System Inspector Summary](../SystemInspector/screenshots/01-summary.png)

| Element | How to Use / What It Does |
|---|---|
| **Scan Badge** (`⚡ 151 ms • 174 fields`) | Shows how fast the last full hardware scan completed and how many fields were collected. |
| **Live Badge** (`CPU % • RAM %`) | Updates every **2.5 seconds** with current processor and memory usage. |
| **Language Dropdown** (`🌐 PL / EN / ...`) | Switches the UI between **10 built-in languages** (`EN`, `PL`, `DE`, `FR`, `IT`, `ES`, `NL`, `PT`, `CS`, `UK`). Auto-detects Windows language at startup. Supports custom `lang/*.lang` files. |
| **Theme Toggle** (`◐` / `☾`) | Switches between **Dark** and **Light** mode immediately. Preference is saved automatically. |
| **`⚡ Bench`** | Runs a fast **~2-second CPU + Disk mini-benchmark** and displays the score summary. |
| **`PNG`** | Exports a shareable **`1200×630` hardware spec card** as a `.png` image (great for forums, support tickets, or resale listings). |
| **`HTML`** | Saves a styled interactive **HTML report** and opens it in your default browser. |
| **`TXT`** | Saves a clean plain-text report of every collected hardware property. |
| **`CSV`** | Exports all collected fields as a structured `.csv` file (also used for **Compare CSV** later to detect hardware/driver changes). |
| **`Tray`** | Minimizes the window to the Windows notification area (system tray) while keeping live CPU/RAM monitoring active. |
| **`Copy All`** | Copies the entire hardware inventory (`[Category] Component — Name: Value`) to the clipboard. |
| **`↻ Rescan`** | Re-runs the full hardware, firmware, driver, and storage scan on demand. |

---

## 3. Global Search Bar

![Global Search](../SystemInspector/screenshots/10-global-search.png)

Located directly under the header — always visible regardless of the active tab.

- **Instant multi-word filtering:** Type one or more terms separated by spaces (e.g., `micron 4267`, `nvme sn730`, `bios date`, `tpm`, `mac`). All terms must match (**AND** logic).
- **Auto-switch:** Starting to type automatically switches to **Tab 2 — All Specs (Search)** so you see matching rows right away.
- **Match counter:** Shows how many fields match your query (e.g., `174 items`).
- **`Copy Value`:** Copies the `Value` of the selected table row (or the search text itself if no row is selected).
- **`🔍 Search Google`:** Opens Google in your default browser for the selected property value (ideal for looking up part numbers, SKUs, or driver models).

---

## 4. Tab 1 — Summary

Six at-a-glance overview cards:
1. **COMPUTER & IDENTITY** — Manufacturer, exact model, family/series, SKU, serial number, chassis type.
2. **PROCESSOR (CPU)** — Full name, physical cores / logical threads, socket, base & max clock (MHz), L1/L2/L3 cache sizes.
3. **MEMORY (RAM)** — Total GB, live usage progress bar, used GB (%), populated/total slots, and per-stick summary (`size, type @ speed`).
4. **MOTHERBOARD / BIOS / CMOS** — Board vendor & model, BIOS vendor/version/date, SMBIOS version, board S/N, and ACPI voltage probes (transparently notes when OEM firmware does not expose CMOS battery voltage).
5. **STORAGE & GRAPHICS** — GPU adapter names, physical disk models/buses, and first 3 logical volume capacities/free space.
6. **OS / SECURITY / BATTERY** — Windows edition & build, Secure Boot status, TPM status, and live laptop battery health/wear/capacity (or AC desktop notice).

---

## 5. Tab 2 — All Specs (Search)

![All Specs](../SystemInspector/screenshots/02-all-specs.png)

A flat, sortable, searchable inventory of **170+ hardware, firmware, OS, and driver properties**.

- **Columns:** `Category`, `Component`, `Property`, `Value`.
- **How to use:** Click a column header to sort; click a row and use **`Copy Value`** or **`🔍 Search Google`** in the top bar.

---

## 6. Tab 3 — RAM & Board

![RAM & Board](../SystemInspector/screenshots/03-ram-board.png)

Designed specifically to answer **"Can I upgrade my RAM, and which exact stick should I buy?"**

- **Top table — Physical Memory Modules (SMBIOS Type 17):**
  - Lists every slot (`Slot`, `Size (GB)`, `Type`, `Form`, `Speed (MT/s)`, `Manufacturer`, `Part Number`, `Serial`).
  - Automatically decodes `FF #11` / row-of-chips as **Soldered (Row of chips)**.
- **Upgradeability banner (top-right):**
  - Warns clearly if RAM is **soldered onto the motherboard** (not upgradeable).
  - Or reports how many **empty slots** are free and the **maximum supported capacity**.
- **Bottom table — Expansion Slots & Motherboard Info:**
  - Shows **SMBIOS Type 9** PCIe / M.2 expansion slots when provided by firmware.
  - If the OEM firmware leaves Type 9 empty, automatically displays a **Motherboard & Firmware Details** fallback summary (Board, BIOS/UEFI, Memory Controller, Storage Interface).

---

## 7. Tab 4 — Storage & GPU

![Storage & GPU](../SystemInspector/screenshots/09-storage-gpu.png)

- **Logical Volumes:** Lists every mounted drive (`Drive`, `Label`, `FS`, `Total (GB)`, `Free (GB)`, `Used %`).
- **Graphics Adapters (GPU):** Lists integrated and dedicated GPUs (`GPU Name`, `Vendor`, `VRAM (GB)`, `Driver Version`, `Driver Date`).

---

## 8. Tab 5 — Drivers

![Drivers](../SystemInspector/screenshots/04-drivers.png)

- **Filter box:** Search instantaneously by device name, class, provider, version, or `.inf` filename.
- **Columns:** `Class`, `Device`, `Provider`, `Version`, `Date`, `INF File`.
- **`📂 Open Folder`:** Opens Windows Explorer with the selected driver `.inf` file highlighted (falls back to `C:\Windows\INF` if unavailable).
- **`🔍 Search Update`:** Searches Google for `<Provider> <DeviceName> driver download Windows 11`.

---

## 9. Tab 6 — Processes Manager

![Processes](../SystemInspector/screenshots/06-processes.png)

A fast, lightweight alternative to Task Manager focused on **process hierarchy and quick troubleshooting**.

- **Top live counters:** Total running processes, threads, handles, and working set memory (`GB WS`).
- **Filter box:** Filter by process name, PID, parent name/PID, window title, or executable path.
- **Columns:** `PID`, `Process Name`, `CPU %`, `RAM (MB)`, `IO (KB/s)`, `Thr` (threads), `Hnd` (handles), `Kids` (child process count), `Parent (PID)`, `Window Title`.
- **Toolbar buttons:**
  - **`● Live` / `⏸ Paused`:** Toggles automatic 2.5-second refresh while this tab is open.
  - **`↑ Parent`:** Selects and scrolls directly to the **parent process** that spawned the highlighted row.
  - **`📂 Path`:** Opens Explorer and selects the process `.exe` (shows a status note for protected system processes).
  - **`⚠ End`:** Terminates the selected process (with confirmation prompt).
  - **`☠ End Tree`:** Terminates the selected process **and all its descendant child processes** (with confirmation showing child count).
- **Right-click Context Menu:**
  - `Select Parent Process`
  - `Open File Location`
  - `Copy PID`
  - `Search Google` (`<name>.exe process windows`)
  - `Set Priority` → `High`, `Above Normal`, `Normal`, `Below Normal`, `Idle`
  - `End Process` / `End Process Tree`

---

## 10. Tab 7 — Diagnostics (Disk, RAM, Speed)

![Diagnostics](../SystemInspector/screenshots/08-diagnostics.png)

Three built-in health tests requiring **zero external tools**:

### RAM Health & Integrity Test
- Shows live `Used / Total GB (%)` bar.
- **`▶ Quick RAM Test (64 MB)`:** Allocates a 64 MB buffer, writes and verifies **3 deterministic bit patterns**:
  1. Checkerboard `0xAA`
  2. Inverted `0x55`
  3. Address-dependent XOR pattern `(i * 31) ^ 0xA5`
  - Reports **PASS / FAIL**, error count, duration (`ms`), and effective throughput (`MB/s`).
- **`Windows Memory Diag.`:** Launches built-in **`mdsched.exe`** for a full boot-time memory check.

### Network Speed Test
- **`▶ Run Speed Test (10 MB)`:**
  1. Pings `1.1.1.1` (fallback `8.8.8.8`) 3 times to calculate average **Ping (`ms`)**.
  2. Downloads a **10 MB** test payload over **TLS 1.2** from **Cloudflare Edge** and displays live progress, **Download `Mbps`**, and **`MB/s`**.
- Fails gracefully with an `Offline` status if there is no internet connection.

### Disk Health & Volume Status
- **`↻ Check Disks`:** Queries Windows Storage (`Get-PhysicalDisk` + `Get-StorageReliabilityCounter`) and combines results with logical volume free space.
- **Columns:** `ID`, `Disk / Volume`, `Type / Bus`, `Health`, `Status`, `Size (GB)`, `Temp`, `Wear`, `Note / Details`.
- *Tip:* Run `SystemInspector.exe` **as Administrator** to populate **`Temp`** (`°C`) and **`Wear`** (`%`) from NVMe/SATA SMART counters.
- Automatically flags volumes under **20% free** (`Notice`) or **10% free** (`Low Space`).

---

## 11. Tab 8 — Network & Open TCP Ports

![Network & Ports](../SystemInspector/screenshots/07-network-ports.png)

- **Network Adapters:** Lists every physical and virtual interface (`Interface`, `Description`, `Status`, `MAC Address`, `Speed (Mbps)`, `IP Address`, `Gateway / DNS`).
- **Active TCP Connections & Open Ports:** Click **`↻ Scan Ports`** to list live TCP sockets via `GetExtendedTcpTable`, showing `Proto`, `Local Endpoint`, `Remote Endpoint`, `State` (`Listen`, `Established`, etc.), `PID`, and **`Process`** name.

---

## 12. Tab 9 — Tools & Wi-Fi

![Tools & Wi-Fi](../SystemInspector/screenshots/05-tools-wifi.png)

### PowerToys-Style Windows Tools Launcher (24 Shortcuts)

| SYSTEM & DIAGNOSTICS | DISKS, POWER & TERMINAL | NETWORK & SETTINGS |
|---|---|---|
| Registry Editor (`regedit.exe`) | Disk Mgmt (`diskmgmt.msc`) | Net Adapters (`ncpa.cpl`) |
| Device Manager (`devmgmt.msc`) | Defrag / Trim (`dfrgui.exe`) | Firewall (`wf.msc`) |
| Task Manager (`taskmgr.exe`) | Disk Cleanup (`cleanmgr.exe`) | Windows Update (`ms-settings:`) |
| System Info (`msinfo32.exe`) | Power Options (`powercfg.cpl`) | Installed Apps (`ms-settings:`) |
| Event Viewer (`eventvwr.msc`) | Terminal / CMD (`cmd.exe`) | System Props (`sysdm.cpl`) |
| Services (`services.msc`) | **Copy OEM Key** (MSDM BIOS) | Control Panel (`control.exe`) |
| Resource Mon. (`resmon.exe`) | Perf Monitor (`perfmon.msc`) | Sound Settings (`mmsys.cpl`) |
| Group Policy (`gpedit.msc`) | Disk Explorer (`explorer.exe`) | Date & Time (`timedate.cpl`) |

### Repair Commands (Run as Admin) & Utilities
Clicking any repair button opens an **elevated Command Prompt** (`cmd.exe /k ...`):
- **`sfc /scannow`** — scans and repairs corrupted Windows system files.
- **`DISM /RestoreHealth`** — repairs the Windows component store image.
- **`chkdsk /scan`** — performs an online filesystem integrity check.
- **`Flush DNS`** — runs `ipconfig /flushdns` to clear stale DNS cache entries.
- **`powercfg /energy`** — generates a 60-second power efficiency & battery diagnostics report.
- **`🧹 Clean Temp`** — safely deletes unused temporary files, skips locked files, and reports how many MB were freed.
- **`🔀 Compare CSV`** — pick a previously exported `SystemInspector` `.csv` snapshot to list every hardware, BIOS, RAM, disk, or OS change since then.

### Wi-Fi Scanner & Startup Programs
- **Available Wi-Fi Networks (`↻ Scan Wi-Fi`):** Lists nearby SSIDs, signal %, radio type (Wi-Fi 6 / 5 / 4), channel, and authentication method.
- **Startup Programs (Run):** Lists auto-start entries from Windows registry (`Scope`, `Name`, `Command`). Select any entry and click **`📂 Open Location`** to inspect its file.

---

## 13. System Tray, Theme, Languages & Settings

![Light Theme Preview](../SystemInspector/screenshots/11-summary-light.png)

- **Minimize to Tray:** Clicking **`Tray`** or the window close button (`×`) hides the app to the notification area with a live `CPU % • RAM %` tooltip. Right-click the tray icon to **Restore** or **Exit** completely.
- **Saved Settings:** Theme preference (`dark` / `light`) is stored in `%LocalAppData%\SystemInspector\settings.ini`.
- **Adding Your Own Language:** Place a UTF-8 `<code >.lang` file inside a `lang\` folder next to `SystemInspector.exe` using `key=value` lines (and `# Name: Language Name` header). It appears automatically in the language dropdown.

---

## 14. Command-Line Options

| Flag | Description |
|---|---|
| `--capture-screenshots <outputDir>` | Scans hardware, cycles through all tabs, saves PNG screenshots (`01-summary.png` … `08-diagnostics.png`) to `<outputDir>`, and exits cleanly (`ExitCode: 0`). |

---

## 15. Common Troubleshooting & Service Workflows

- **Check if RAM can be upgraded before buying:** Open **RAM & Board** → read the top-right upgrade banner and check `Form`, `Speed (MT/s)`, and `Part Number`.
- **Audit a used laptop before purchase:** Check **Summary** (serial, battery health/wear), **Diagnostics** (`Check Disks` + `Quick RAM Test`), and **Export PNG/HTML** for the record.
- **Find which app is holding a port:** Open **Network** → **`↻ Scan Ports`** → check the `Local Endpoint` and `Process` column.
- **Track down a misbehaving child process:** Open **Processes** → select it → **`↑ Parent`** → right-click → **`End Process Tree`**.
- **Verify Windows health after crashes:** Open **Tools & Wi-Fi** → run **`DISM /RestoreHealth`**, then **`sfc /scannow`**, then **`chkdsk /scan`**.
- **Detect hardware changes after service repair:** Export a **`CSV`** before repair; afterwards run **`🔀 Compare CSV`**.

---

## 16. FAQ & Privacy

- **Is it really free?** Yes — 100% free and open source under **`GPL-3.0`**.
- **Does it send telemetry or data anywhere?** No. All scans run locally. Network connections are made **only** when you explicitly click **`▶ Run Speed Test`** (connects to `1.1.1.1`/`8.8.8.8` and `speed.cloudflare.com`) or **`🔍 Search Google`** / **`🔍 Search Update`**.
- **Why does `SystemInspector.exe` weigh only ~224 KB?** It targets `.NET Framework 4.8`, which is already built into Windows 10 and Windows 11, eliminating 70–200 MB of bundled runtime files.

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
