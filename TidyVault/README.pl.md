> [🇬🇧 English](README.md) | 🇵🇱 **Polski**

# TidyVault

![Licencja: GPL-3.0](https://img.shields.io/badge/Licencja-GPL--3.0-blue.svg)
![System: Windows 10/11](https://img.shields.io/badge/System-Windows%2010%2F11-0078D6.svg)
![Rozmiar: ~236 KB](https://img.shields.io/badge/Rozmiar%20portable-~236%20KB-brightgreen.svg)

> **[⬇ Pobierz TidyVault.exe (Portable, ~236 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)** — **100% za darmo**, **Open Source (`GPL-3.0`)**, zero instalatora, działa na wbudowanym w Windows 10/11 **`.NET Framework 4.8`**.  
> 📘 **[Pełna instrukcja (PL)](../docs/TidyVault-Guide.pl.md)** • **[Complete User Guide (EN)](../docs/TidyVault-Guide.md)**

![TidyVault — animowany podgląd](screenshots/preview.gif)

## Najważniejsze funkcje

- **Czyszczenie systemu (`Deep Cleaner`)** — Temp użytkownika i systemu, miniatury, Crash Dumps, Shader Cache, kesze przeglądarek (Chrome, Edge, Brave, Firefox — bez usuwania haseł i ciasteczek), Windows Update (`Admin`), Prefetch (`Ostrożnie`), Kosz (`Ostrożnie`), cache `npm`/`pip`/`NuGet`, **stare instalatory (>30 dni)** i **DISM Cleanup**. Zbiorczy pasek udziału kategorii, kolorowe pigułki ryzyka i mini-paski w kolumnie rozmiaru.
- **Wyszukiwarka duplikatów + `🌍 Wszędzie`** — szybki 3-etapowy algorytm (`Rozmiar → Hash 4 KB → Pełny SHA-256`) dla jednego folderu **lub wszystkich lokalnych dysków stałych** (automatycznie pomija `Windows`, `Program Files`, `AppData`, `node_modules`, `.git`), plus **podobne zdjęcia (`dHash`)**, **Kwarantanna + Przywróć** oraz filtrowanie na żywo.
- **Porządkowanie i inteligentne zmiany nazw** — segregacja kategorii + układanie zdjęć wg daty EXIF (`Rok/Miesiąc`) z funkcją **Cofnij**. Zagląda do `TXT/MD/HTML`, `DOCX/XLSX/PPTX`, `PDF /Title` i `JPG/PNG EXIF`, aby proponować czytelne nazwy dla `image1`, `scan1`, `document1`. Dodatkowo **masowa zmiana nazw** i bezpieczne **zmniejszanie zdjęć**.
- **Backup i przywracanie (`Vault`)** — foldery użytkownika + wykrywane konfiguracje programów + zakładki przeglądarek na OneDrive/USB/sieć, tryb przyrostowy, wykluczenia śmieci, weryfikacja `manifest.csv`, **szyfrowanie AES-256 (`.tvenc`)**, eksport ustawień Windows, raport HTML migracji i przywracanie jednym kliknięciem.
- **Aplikacje i miejsce** — lista programów z rejestru, eksport CSV oraz **`winget` eksport/import**, **Top 50 największych plików**, **Top 20 najcięższych folderów**, **Resztki AppData** z oceną wieku i bezpieczeństwa, **inspektor zawartości folderu**, usuwanie pustych folderów, uszkodzonych skrótów `.lnk` i 2-przebiegowa **Niszczarka plików**.
- **Szybki podgląd jak w macOS (`Spacja`)** — natychmiastowy podgląd zdjęć, plików PDF, tekstu/kodu i zawartości folderów (`Spacja` / `Esc` zamyka podgląd).
- **Menu kontekstowe pod prawym przyciskiem** we wszystkich 7 tabelach (dopasowane do motywu), **powiadomienia Toast**, **Drag & Drop**, **skróty klawiaturowe** (`F5`, `Ctrl+F`, `Ctrl+1..5`, `Spacja`, `Delete`, `Esc`), przycisk **`⏹ Anuluj`**, **10 języków** (+ własne `lang/*.lang`), **motyw ciemny / jasny** i **pamięć okna**.

## Budowanie ze źródeł (Portable)
```powershell
dotnet build TidyVault.csproj -c Release -o publish\ultra-portable
```

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
