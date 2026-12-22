> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# TidyVault

![License: GPL-3.0](https://img.shields.io/badge/License-GPL--3.0-blue.svg)
![Platform: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6.svg)
![Size: ~236 KB](https://img.shields.io/badge/Portable%20Size-~236%20KB-brightgreen.svg)

> **[⬇ Download TidyVault.exe (Portable, ~236 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)** — **100% Free**, **Open Source (`GPL-3.0`)**, zero installer, runs on Windows 10/11 built-in **`.NET Framework 4.8`**.  
> 📘 **[Complete User Guide (EN)](../docs/TidyVault-Guide.md)** • **[Pełna instrukcja (PL)](../docs/TidyVault-Guide.pl.md)**

![TidyVault Animated Preview](screenshots/preview.gif)

## Highlights

- **Deep Cleaner** — Windows/System Temp, Thumbnail Cache, Crash Dumps, Shader Cache, Browser Caches (Chrome, Edge, Brave, Firefox — strictly cache only), Windows Update (`Admin`), Prefetch (`Caution`), Recycle Bin (`Caution`), Developer caches (`npm`/`pip`/`NuGet`), **Old Installers (>30d)**, and **DISM Cleanup**. Proportional category breakdown bar, risk pills, and mini size bars.
- **Duplicate Finder + `🌍 Everywhere`** — fast 3-stage pipeline (`Size → 4 KB Hash → Full SHA-256`) on one folder **or across all local fixed drives** (automatically skipping `Windows`, `Program Files`, `AppData`, `node_modules`, `.git`), plus **Similar Photos (`dHash`)**, **Quarantine + Restore**, and live filtering.
- **Smart Organizer & Content-Aware Auto-Rename** — category sorting + EXIF `YYYY/MM` photo organizer with **`Undo Last`** journal. Peeks inside `TXT/MD/HTML`, `DOCX/XLSX/PPTX`, `PDF /Title`, and `JPG/PNG EXIF` to rename generic files (`image1`, `scan1`, `document1`). Includes **Batch Rename** and safe **Image Shrinker**.
- **Backup & Restore Vault** — user folders + auto-discovered app configs + browser bookmarks to OneDrive/USB/network, incremental mode, junk exclusions, `manifest.csv` integrity verification, **AES-256 (`.tvenc`) encryption/decryption**, Windows settings export, HTML migration checklist, and one-click Restore.
- **Apps & Space** — Registry app inventory, CSV & **`winget` export/import**, **Top 50 largest files**, **Top 20 heaviest folders**, **Orphaned AppData detector** with age & safety advice, **Guided Folder Content Inspector**, empty folder cleaner, broken `.lnk` cleaner, and 2-pass **Secure File Shredder**.
- **macOS-Style Quick Look (`Space`)** — instant preview of images, PDFs, text/code files, and folder contents (`Space` / `Esc` closes immediately).
- **Theme-Aware Right-Click Context Menus** on all 7 tables, **Toast notifications**, **Drag & Drop**, **keyboard shortcuts** (`F5`, `Ctrl+F`, `Ctrl+1..5`, `Space`, `Delete`, `Esc`), **`⏹ Cancel`** support, **10 languages** (+ custom `lang/*.lang`), **Dark / Light theme**, and **window memory**.

## Build From Source (Portable)
```powershell
dotnet build TidyVault.csproj -c Release -o publish\ultra-portable
```

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
