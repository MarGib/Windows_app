> 🇬🇧 **English** | [🇵🇱 Polski](README.pl.md)

# NovaCommander

![License: GPL-3.0](https://img.shields.io/badge/License-GPL--3.0-blue.svg)
![Platform: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6.svg)
![Size: ~211 KB](https://img.shields.io/badge/Portable%20Size-~211%20KB-brightgreen.svg)
![Dependencies: ZERO Paid](https://img.shields.io/badge/Dependencies-100%25%20Open%20Source%20%2F%20Built--in-success.svg)

> **[⬇ Download NovaCommander.exe (Portable, ~211 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/NovaCommander.exe)** — **100% Free**, **Open Source (`GPL-3.0`)**, zero installer, zero paid libraries, runs instantaneously on Windows 10/11 built-in **`.NET Framework 4.8`**.  
> 📘 **[User Guide (EN)](../docs/NovaCommander-Guide.md)** • **[Pełna instrukcja (PL)](../docs/NovaCommander-Guide.pl.md)**

![NovaCommander Animated Preview](screenshots/preview.gif)

## Flagship Features (v2.0)

- **Modern Dual-Pane Interface** with draggable `GridSplitter`, glowing active-panel border, proportional mini size bars, **multiple tabs per panel (`+`)**, **Back/Forward history (`←` `→`)**, **clickable breadcrumbs**, **drive chips**, **favorites/bookmarks (`★`)**, and **`=`** sync opposite panel.
- **Live Inline Preview Pane (`Ctrl+Q` / `◫ Preview`)** — instant image/text preview right beside the panels as you arrow through files.
- **macOS-Style Quick Look (`Space`)** — full preview of images (`px`), PDFs, text/code files, and folder contents (`Space` / `Esc` closes).
- **Built-In Fast Text/Code Editor (`F4`)** — `Consolas`, `Ctrl+S` save, `Ctrl+F` find, wrap toggle, line/column status bar, unsaved warning (`Shift+F4` creates a new file).
- **Real Background Transfer Queue (`F5` Copy / `F6` Move)** — non-blocking streaming copy/move with animated progress bar, live `MB/s` speed, cancel button (`⏹`), and **Drag & Drop** (Left ↔ Right and from Windows Explorer; hold `Shift` to move).
- **FTP / FTPS / SFTP Site Manager (`🌐 FTP/SFTP`)** — native zero-bloat FTP/FTPS browsing/upload/download + Windows built-in **OpenSSH `sftp.exe`** (BSD license). Passwords are session-only (never saved to disk).
- **Power Tools:**
  - **`🔍 Search` (`Ctrl+Shift+F`)** — recursive search by name & text content + **`Feed to Panel`**!
  - **`⇄ Sync`** — visual Left ↔ Right directory synchronization dialog.
  - **`≠ Compare`** — theme-aware highlighting of unique, newer, and changed files.
  - **`⇄ Rename`** — Multi-Rename tool (`Find/Replace`, prefix with `[C]` counter, live preview).
  - **`◔ Sizes`** — background folder size calculation.
  - **`# Hash`** — SHA-256 & MD5 checksum calculator.
  - **`📦 ZIP` / `📂 Unzip`** — fast built-in archive pack/unpack.
  - **`.*` Hidden Files (`Ctrl+H`)**, **`Ctrl+D` Duplicate**, **`>_` PowerShell Here**, **10 languages**, **Dark / Light themes**, and **session persistence**.

## 100% Open-Source & Zero-Bloat License Audit

| Feature | Implementation | License |
|---|---|---|
| Core Runtime / UI | Windows built-in `.NET Framework 4.8` / WPF | OS component (no bundled runtime) |
| ZIP Pack / Unpack | `System.IO.Compression` / `FileSystem` | Built-in .NET (MIT ref assemblies) |
| FTP / FTPS | `System.Net.FtpWebRequest` | Built-in .NET |
| SFTP | Windows built-in `OpenSSH\sftp.exe` | **BSD License** (OpenSSH) |
| Hashing (SHA-256/MD5) | `System.Security.Cryptography` | Built-in .NET |
| Recycle Bin | `Microsoft.VisualBasic.FileIO` | Built-in .NET |
| NovaCommander Source | This repository | **GPL-3.0** |

## Build From Source (Portable)
```powershell
dotnet build NovaCommander.csproj -c Release -o publish\ultra-portable
```

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
