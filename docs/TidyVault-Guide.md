> 🇬🇧 **English** | [🇵🇱 Polski](TidyVault-Guide.pl.md)

# TidyVault — Complete User Guide

> **[⬇ Download TidyVault.exe (Portable, ~236 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)**  
> **100% Free** • **Open Source (`GPL-3.0`)** • **Portable (no installer)** • **Windows 10/11 (`.NET Framework 4.8` built-in)**

![TidyVault Animated Tour](../TidyVault/screenshots/preview.gif)

---

## Table of Contents

1. [First Launch & Quick Start](#1-first-launch--quick-start)
2. [Tab 1: Deep Cleaner](#2-tab-1-deep-cleaner)
3. [Tab 2: Duplicates (incl. Everywhere Scan)](#3-tab-2-duplicates-incl-everywhere-scan)
4. [Tab 3: Smart Organizer & Auto-Rename](#4-tab-3-smart-organizer--auto-rename)
5. [Tab 4: Backup & Restore Vault (incl. AES-256)](#5-tab-4-backup--restore-vault-incl-aes-256)
6. [Tab 5: Apps & Space (Migration, AppData & Shredder)](#6-tab-5-apps--space-migration-appdata--shredder)
7. [macOS-Style Quick Look (`Space`) & Folder Inspector](#7-macos-style-quick-look-space--folder-inspector)
8. [Right-Click Context Menus](#8-right-click-context-menus)
9. [Keyboard Shortcuts & Drag-and-Drop](#9-keyboard-shortcuts--drag-and-drop)
10. [Languages, Themes & Window Memory](#10-languages-themes--window-memory)
11. [Safety Rules & FAQ](#11-safety-rules--faq)

---

## 1. First Launch & Quick Start

1. Download **[TidyVault.exe](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)** (~236 KB).
2. Double-click it — **no installation required**. You can even run it directly from a USB flash drive.
3. On startup, TidyVault automatically detects your Windows language (10 languages built-in) and scans safe temporary/cache categories.
4. At the top right you have:
   - **Language selector (`🌐`)** — switch anytime between 10 languages (+ custom `.lang` files).
   - **Theme toggle (`◐` / `☾`)** — switch between **Dark** and **Light** mode.
   - **Tray** — minimize to the Windows notification area (system tray).
   - **Scan System (`F5`)** — refresh the cleaner scan.
   - **Clean Selected** — clean checked categories after confirmation.

> **Tip:** Press **`Esc`** or click **`⏹ Cancel`** on the progress bar at any time to stop a long scan cleanly.

---

## 2. Tab 1: Deep Cleaner

![Deep Cleaner](../TidyVault/screenshots/01-cleaner.png)

Finds safe-to-remove clutter across Windows, browsers, and developer tools:

- **Proportional Category Bar** above the table shows which category consumes the most space at a glance (hover for exact MB and percentage).
- **Color-coded Risk Pills:**
  - 🟢 **Safe** — pre-selected caches and temp files (passwords, cookies, and bookmarks are **never** touched).
  - 🟡 **Caution** — e.g. Recycle Bin (permanent deletion) or Prefetch. Always requires your explicit checkmark.
  - 🟣 **Admin** — e.g. Windows Update Download Cache or `Windows.old`. Requires Administrator privileges.
- **Mini Size Bars** inside the `Size` column highlight the heaviest entries instantly.
- **Buttons:**
  - **Select Safe** / **Select All** / **Clear Selection** — quick checkbox presets.
  - **📦 Installers >30d** — finds old `.exe` / `.msi` installers in `Downloads` older than 30 days and moves them safely to the Recycle Bin.
  - **DISM Cleanup** — runs Windows' built-in `DISM /StartComponentCleanup` as Administrator to remove superseded system update components.

---

## 3. Tab 2: Duplicates (incl. Everywhere Scan)

![Duplicates](../TidyVault/screenshots/02-duplicates.png)

Uses a fast, accurate 3-stage pipeline: **File Size → 4 KB Partial Hash → Full SHA-256 Hash**.

- **↻ Find Duplicates** — scans the selected folder (`FOLDER:` box or **📂 Browse**).
- **🌍 Everywhere** — scans **all local fixed drives (`C:\`, `D:\`, `E:\`, ...)** at once! For speed and safety, system and developer folders (`Windows`, `Program Files`, `Program Files (x86)`, `ProgramData`, `AppData`, `$Recycle.Bin`, `System Volume Information`, `Recovery`, `Windows.old`, `WinSxS`, `node_modules`, `.git`) are automatically skipped.
- **🖼 Similar Photos** — uses perceptual hashing (`dHash`) to catch resized or slightly recompressed duplicate photos.
- **Automatic Safety:** in every group, the **newest copy** is marked 🟢 **Keep (Newest)** and unchecked automatically; extra copies are marked 🟠 **Duplicate**.
- **Live Filter (`Ctrl+F`)** — type part of a file name or folder path to filter results instantly.
- **Actions:**
  - **👁 Preview (`Space`)** — open macOS-style Quick Look on the selected file.
  - **🛡 Quarantine** — soft-move selected duplicates to a recoverable quarantine folder instead of deleting them (**↶ Restore Q.** restores the latest batch).
  - **🗑 Move to Recycle Bin (`Delete`)** — safe, recoverable deletion.

---

## 4. Tab 3: Smart Organizer & Auto-Rename

![Smart Organizer](../TidyVault/screenshots/03-organizer.png)

Organizes messy folders like `Desktop`, `Downloads`, or `Documents` with a full **preview before moving anything**.

- **Quick Buttons:** `Desktop`, `Downloads`, `Documents`, or **📂** to pick any folder.
- **↻ Preview Plan** — shows how files will be sorted into `Documents`, `Images`, `Audio`, `Video`, `Archives`, `Installers`, and `Code_Data`.
- **📅 YYYY/MM** — organizes photos into `Year/Year-Month/` folders using real EXIF capture dates.
- **✓ Apply Folder Sort** — moves checked files and saves an **undo journal** (toast notification includes a one-click **Undo** button!).
- **↶ Undo Last** — reverts the last organization action back to original locations.
- **Content-Aware Smart Rename:** detects generic filenames (`image1`, `scan1`, `document1`, `untitled`, etc.) and peeks inside:
  - `TXT / MD / HTML` (first heading or line),
  - `DOCX / XLSX / PPTX` (document title / first words),
  - `PDF` (`/Title` metadata & invoice/contract/receipt keywords),
  - `JPG / PNG` (EXIF date taken).
  - You can also **edit any suggested name** inline or via right-click → *Edit suggested name...*.
- **🔢 Batch** — generates sequential names (`YYYY-MM-DD_Folder_001.ext`).
- **🖼 Shrink** — creates resized, web-friendly JPEG copies inside a new `Shrunk_Images/` subfolder (originals are **never** overwritten).

---

## 5. Tab 4: Backup & Restore Vault (incl. AES-256)

![Backup & Restore](../TidyVault/screenshots/04-backup-vault.png)

Create portable backups for a USB drive, network share, or **OneDrive** — ideal before reinstalling Windows or migrating to a new PC.

- **Select Folders & App Configs:** standard user folders (`Desktop`, `Documents`, `Pictures`, `Downloads`, `Music`, `Videos`) plus auto-discovered app configs (Git, SSH, VS Code, etc.). Use **➕ Add Folder** to include any folder on any drive.
- **↻ Calculate Sizes** — calculates folder sizes on demand (never slows down app startup).
- **Options:**
  - **Browser Bookmarks** — backs up Chrome, Edge, and Brave bookmarks (`JSON`).
  - **Incremental** — skips unchanged files to make repeat backups blazing fast.
  - **Exclude junk** — skips `node_modules`, `bin`, `obj`, `.git`, and `*.tmp`.
- **Actions:**
  - **💾 Run Backup** — copies everything into a structured backup folder with `manifest.csv`.
  - **🗜 Save ZIP** — creates a compressed `.zip` backup archive.
  - **🔐 AES-256 / 🔓 Decrypt** — encrypts any `.zip` backup into a password-protected `.tvenc` file using streaming AES-256 encryption (and decrypts it back anytime).
  - **⚙ Settings** — exports a snapshot of Windows user settings (`PATH`, wallpaper, light/dark theme).
  - **✓ Verify** — verifies every backed-up file against `manifest.csv` (checks missing files and size mismatches).
  - **📄 HTML Report** — generates a clean migration checklist combining backed-up folders and installed applications.
  - **↻ Restore Backup** — restores a `TidyVault_Backup_*` folder on a fresh Windows installation without overwriting newer existing files.

---

## 6. Tab 5: Apps & Space (Migration, AppData & Shredder)

![Apps & Space](../TidyVault/screenshots/06-apps-space.png)

### Installed Applications (Top Panel)
- **↻ Scan Apps** — reads installed applications from Windows Registry (`HKLM x64`, `HKLM x86`, `User`).
- **Live Filter (`Ctrl+F`)** — search by app name or publisher instantly.
- **CSV List** — exports the full app inventory to `.csv`.
- **💾 Export Winget / 📥 Import Winget** — saves and reinstalls your software list on a new Windows PC via `winget`.

### Largest Files & Space Analyzer (Bottom Panel)
- **📂 Pick Folder/Drive** & **↻ Find Top 50** — finds the 50 largest files (`≥ 1 MB`) with proportional size bars and age-colored badges.
- **📁 Top Folders** — finds the 20 heaviest subfolders.
- **🧩 Orphan AppData** — finds leftover folders in `AppData\Roaming` whose parent application is no longer installed.
- **Guided Safety Advice Bar** below the table tells you the folder/file **age** and whether it looks like an old leftover (🟢), needs review (🟡), or was recently used (⚠).
- **👁 Inspect (`Space` or double-click)** — opens the **Folder Content Inspector** showing file count, breakdown by file type, and top 30 largest files inside.
- **🗑 Recycle Bin (`Delete`)** — moves files **or entire folders** safely to the Recycle Bin.
- **🔍 What is this?** — searches Google for the folder/app name to confirm if it's safe to remove.
- **⋯ More** menu:
  - **🧹 Clean empty folders**
  - **🔗 Clean broken `.lnk` shortcuts**
  - **🛡 Quarantine selected item**
  - **🔥 Secure Shred selected file** (permanent 2-pass CSPRNG + zero overwrite — cannot be undone!)

---

## 7. macOS-Style Quick Look (`Space`) & Folder Inspector

Select any item and press **`Space`**:
- **Images** (`.jpg`, `.png`, `.bmp`, `.gif`, `.tif`, `.ico`) — full preview with resolution (`px`) and size.
- **PDF documents** (`.pdf`) — embedded live PDF viewer (with a fallback button to open externally).
- **Text & Code** (`.txt`, `.md`, `.csv`, `.json`, `.xml`, `.log`, `.ini`, `.cs`, `.py`, `.js`, `.html`, `.css`, `.bat`, `.ps1`) — fast monospace preview.
- **Folders** (in *Apps & Space*) — lists file count, extension breakdown, and top 30 largest files inside.
- Press **`Space`** or **`Esc`** again to close immediately!

---

## 8. Right-Click Context Menus

Every table in TidyVault has its own theme-aware right-click menu:

| Table | Right-Click Actions |
|---|---|
| **Deep Cleaner** | Toggle selection, Clean only this category, Open category folder, Copy details |
| **Duplicates** | Preview (`Space`), Open folder, Select all duplicates in group, Copy path, Quarantine, Move to Recycle Bin |
| **Organizer (Sort)** | Preview (`Space`), Open source folder, Toggle skip/include, Copy source path |
| **Smart Rename** | Preview (`Space`), Edit suggested name..., Open folder, Toggle skip/include |
| **Backup Folders** | Open folder, Calculate size of this folder, Copy path, Remove from list |
| **Installed Apps** | Open install location, Search on Google, Copy name & version, Uninstall application |
| **Largest Files / AppData** | Inspect contents (`Space`), Open in Explorer, What is this? (Google), Copy full path, Quarantine, Move to Recycle Bin, Secure Shred |

---

## 9. Keyboard Shortcuts & Drag-and-Drop

| Shortcut | Action |
|---|---|
| **`F5`** | Scan / refresh active tab |
| **`Ctrl + F`** | Focus live filter box |
| **`Ctrl + 1` … `Ctrl + 5`** | Switch directly between tabs |
| **`Space`** | Quick Look preview (files/folders) or toggle checkbox (Cleaner) |
| **`Delete`** | Move selected item(s) to Recycle Bin |
| **`Esc`** | Cancel running scan / close preview / dismiss toast |

**Drag & Drop:** drag any folder or file onto the TidyVault window:
- On **Duplicates** → immediately scans duplicates in that folder.
- On **Smart Organizer** → generates a sort & rename preview.
- On **Backup & Restore** → adds the folder to the backup list.
- On any other tab → opens *Apps & Space* and scans Top 50 largest files.

---

## 10. Languages, Themes & Window Memory

- **10 built-in languages:** English, Polski, Deutsch, Français, Italiano, Español, Nederlands, Português, Čeština, Українська.
- **Custom translations:** drop any `*.lang` file into a `lang/` folder next to `TidyVault.exe` (see [Custom Language Packs Guide](../BatteryHealthMonitor/lang/README.md)).
- **Dark / Light themes:** instant switch with full palette adaptation (`ContextMenu`, pills, mini bars, grids, popups).
  ![TidyVault Light Theme](../TidyVault/screenshots/05-cleaner-light.png)
- **Window memory:** saves your theme, window size, maximized state, and last active tab in `%LOCALAPPDATA%\TidyVault\settings.ini`.

---

## 11. Safety Rules & FAQ

- **Are my passwords or bookmarks deleted by Deep Cleaner?**  
  No. Browser cleaning strictly targets cache folders (`Cache`, `Code Cache`, `GPUCache`, Firefox `cache2`).
- **Can I recover deleted duplicates or leftover AppData folders?**  
  Yes — **Move to Recycle Bin** and **Quarantine** are both fully recoverable. Only **Secure Shredder** and **Empty Recycle Bin** are permanent.
- **Is TidyVault completely safe to carry on a USB stick?**  
  Yes. It is a single ~236 KB `.exe` that needs no installer and leaves no heavy files behind.

---
**Author:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com) • License: [GPL-3.0](../LICENSE)
