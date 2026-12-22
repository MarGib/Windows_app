> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# TidyVault

> **[⬇ Download TidyVault.exe (Portable, ~97 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)** — **100% Free**, **Open Source (`GPL-3.0`)**, zero installer, runs on Windows 10/11 built-in **`.NET Framework 4.8`**.  
> 📘 **[User Guide (EN)](../docs/TidyVault-Guide.md)** • **[Poradnik (PL)](../docs/TidyVault-Guide.pl.md)**

![TidyVault Animated Preview](screenshots/preview.gif)

## Features (v1.0)
- **Deep Cleaner** — scans Windows Temp, System Temp, Thumbnail Cache, Crash Dumps, Shader Cache, Browser Caches (Chrome, Edge, Brave, Firefox — strictly cache only), Windows Update cache (`Admin`), Prefetch (`Caution`), and Recycle Bin (`Caution`). Risk levels + user checkboxes + live progress bar.
- **Duplicate File Finder** — fast 3-stage algorithm (`Size → 4 KB Partial Hash → Full SHA-256`). Auto-keeps newest copy and safely moves duplicates to the **Recycle Bin**.
- **Smart Organizer & Content-Aware Auto-Rename** — sorts loose files on Desktop/Downloads/Documents into clean folders (`Documents`, `Images`, `Audio`, `Video`, `Archives`, `Installers`, `Code_Data`) with **`Undo Last`** journal. Peeks inside `TXT/MD/HTML`, `DOCX/XLSX/PPTX`, `PDF /Title`, and `JPG/PNG EXIF` to suggest readable names for generic files (`image1`, `scan1`, `document1`).
- **Backup & Restore Vault** — backs up selected user folders (`Desktop`, `Documents`, `Pictures`, `Downloads`, `Music`, `Videos`) + browser bookmarks to an external drive, network share, or **OneDrive**, with `manifest.csv` and one-click restore on a fresh Windows install.
- **10 Languages** (+ custom `lang/*.lang`), **Dark / Light theme**, **live progress bar**, under **100 KB**!

## Build (Portable)
```powershell
dotnet build TidyVault.csproj -c Release -o publish\ultra-portable
```

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
