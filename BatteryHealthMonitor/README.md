> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# Battery Health Monitor (BatteryHealthMonitor)

> **[⬇ Download BatteryHealthMonitor.exe (Portable, ~260 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe)** — runs instantly on **Windows 10 & Windows 11** using the built-in **`.NET Framework 4.8`**. Zero installer, zero downloads, instant launch.

## Screenshots

### Overview (Dark Mode)
![Overview Dark](screenshots/en/01-przeglad.png)

### Overview (Light Mode)
![Overview Light](screenshots/en/05-overview-light.png)

### Runtime & Forecast
![Runtime & Forecast](screenshots/en/02-czas-pracy.png)

### History & Report
![History & Report](screenshots/en/03-historia.png)

### Details & Power
![Details & Power](screenshots/en/04-szczegoly.png)

## Key Features
- **Battery health & wear (%)** with smoothly animated glowing ring gauges.
- **New battery runtime gain** — shows exactly **how much longer a brand-new battery would last** (e.g. `48.8 Wh → 67.3 Wh → ~38% longer than now`).
- **Battery compatibility database** — when ACPI firmware only reports a generic string (like `ASUS Battery`), the app automatically resolves common replacement part numbers (e.g. **`C41N1904`**, plus popular ASUS, Dell, Lenovo, and HP series).
- **Full device & battery identity** — reads **SMBIOS (`RSMB`)**, **Windows Registry**, and **Win32 `IOCTL_BATTERY_*`** (manufacturer, model, family, SKU, serial number, motherboard, BIOS, chemistry, voltage, Wh/mWh).
- **One-field replacement lookup** — editable pre-filled search box with device + battery model plus **Copy field**, **Copy all**, and **Search Google** buttons.
- **System tray icon** — dynamic battery percentage icon with color status and hover tooltip.
- **10 built-in languages** (`EN`, `PL`, `DE`, `FR`, `IT`, `ES`, `NL`, `PT`, `CS`, `UK`) — auto-detected from Windows UI language with a live dropdown selector. Contributors can also drop custom UTF-8 `lang/*.lang` files next to the `.exe` without recompiling (see [lang/README.md](lang/README.md)).
- **Live charger & charging telemetry** — charging power (W), actual current (**A / mA**), voltage (V), estimated **time to 80% and 100%** (CC/CV taper), and adapter wattage tier classification.
- **Custom multi-size icon** (`Assets/app.ico`, 16–256 px).
- **Zero-scroll responsive layout** that adapts automatically to the window size.
- **Runtime & degradation forecasts** — usage scenarios (`Current 100%` vs `New 100%`), time to full charge (CC/CV), wear rate (%/year, projected time to 80%).
- **Windows `powercfg /batteryreport /xml` integration** — capacity history curve, recent power sessions, HTML report generator, and CSV export.
- **Demo Mode** — preview all charts and forecasts on desktop PCs or VMs without a physical battery.

## Build (Portable — zero installation)

```powershell
dotnet build BatteryHealthMonitor.csproj -c Release -o publish\ultra-portable
```

Run `publish\ultra-portable\BatteryHealthMonitor.exe` — that's it!  
*(~208 KB including embedded `.ico` and EN/PL localization; earlier minimal build was 163 KB — over 350–445× smaller than a self-contained .NET 9 WPF bundle.)*

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
