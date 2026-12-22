> [🇬🇧 English](README.md) | 🇵🇱 **Polski**

# TidyVault

> **[⬇ Pobierz TidyVault.exe (Portable, ~97 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)** — **100% za darmo**, **Open Source (`GPL-3.0`)**, zero instalatora, działa na wbudowanym w Windows 10/11 **`.NET Framework 4.8`**.  
> 📘 **[Poradnik (PL)](../docs/TidyVault-Guide.pl.md)** • **[User Guide (EN)](../docs/TidyVault-Guide.md)**

![TidyVault — animowany podgląd](screenshots/preview.gif)

## Funkcje (v1.0)
- **Czyszczenie systemu (`Deep Cleaner`)** — skanuje Temp użytkownika i systemu, miniatury, Crash Dumps, Shader Cache, kesze przeglądarek (Chrome, Edge, Brave, Firefox — bez usuwania haseł/ciasteczek), cache Windows Update (`Admin`), Prefetch (`Caution`) i Kosz (`Caution`). Jasne oznaczenia ryzyka + wybór użytkownika + pasek postępu.
- **Wyszukiwarka duplikatów** — szybki 3-etapowy algorytm (`Rozmiar → Hash 4 KB → Pełny SHA-256`). Automatycznie zachowuje najnowszą kopię i usuwa duplikaty bezpiecznie do **Kosza**.
- **Porządkowanie i inteligentne zmiany nazw** — segreguje luźne pliki z Pulpitu/Pobranych/Dokumentów do katalogów (`Documents`, `Images`, `Audio`, `Video`, `Archives`, `Installers`, `Code_Data`) z możliwością **Cofnij (`Undo Last`)**. Potrafi zajrzeć do środka plików `TXT/MD/HTML`, `DOCX/XLSX/PPTX`, `PDF /Title` oraz `JPG/PNG EXIF`, żeby zaproponować czytelne nazwy dla `image1`, `scan1`, `document1`.
- **Backup i przywracanie (`Vault`)** — kopia zapasowa folderów użytkownika + zakładek przeglądarek na dysk zewnętrzny, udział sieciowy lub **OneDrive** (z `manifest.csv`) oraz przywracanie jednym kliknięciem na czystym Windowsie.
- **10 języków** (+ własne `lang/*.lang`), **motyw ciemny / jasny**, **pasek postępu na żywo**, rozmiar **poniżej 100 KB**!

## Budowanie (Portable)
```powershell
dotnet build TidyVault.csproj -c Release -o publish\ultra-portable
```

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
