> [🇬🇧 English](README.md) | 🇵🇱 **Polski**

# NovaCommander

![Licencja: GPL-3.0](https://img.shields.io/badge/Licencja-GPL--3.0-blue.svg)
![System: Windows 10/11](https://img.shields.io/badge/System-Windows%2010%2F11-0078D6.svg)
![Rozmiar: ~211 KB](https://img.shields.io/badge/Rozmiar%20portable-~211%20KB-brightgreen.svg)
![Biblioteki: 100% Open Source](https://img.shields.io/badge/Biblioteki-100%25%20Open%20Source%20%2F%20Wbudowane-success.svg)

> **[⬇ Pobierz NovaCommander.exe (Portable, ~211 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/NovaCommander.exe)** — **100% za darmo**, **Open Source (`GPL-3.0`)**, zero instalatora, zero płatnych bibliotek, działa błyskawicznie na wbudowanym w Windows 10/11 **`.NET Framework 4.8`**.  
> 📘 **[Pełna instrukcja (PL)](../docs/NovaCommander-Guide.pl.md)** • **[User Guide (EN)](../docs/NovaCommander-Guide.md)**

![NovaCommander — animowany podgląd](screenshots/preview.gif)

## Najważniejsze funkcje (v2.0)

- **Nowoczesne dwa panele** z przeciąganym separatorem (`GridSplitter`), świecącą ramką aktywnego panelu, mini-paskami rozmiaru, **kartami w obu panelach (`+`)**, **historią Wstecz/Dalej (`←` `→`)**, **klikalną ścieżką breadcrumbs**, **paskiem dysków**, **ulubionymi (`★`)** i przyciskiem **`=`** (synchronizacja ścieżki).
- **Boczne okno podglądu na żywo (`Ctrl+Q` / `◫ Podgląd`)** — błyskawiczny podgląd zdjęć i plików tekstowych obok paneli podczas chodzenia strzałkami.
- **Quick Look jak w macOS (`Spacja`)** — pełny podgląd zdjęć (`px`), plików PDF, tekstu/kodu i zawartości folderów (`Spacja` / `Esc` zamyka).
- **Wbudowany edytor tekstu/kodu (`F4`)** — `Consolas`, zapis `Ctrl+S`, szukanie `Ctrl+F`, zawijanie wierszy, licznik linii/kolumn i ostrzeżenie o niezapisanych zmianach (`Shift+F4` tworzy nowy plik).
- **Kolejka transferów w tle (`F5` Kopiuj / `F6` Przenieś)** — nieblokujące kopiowanie/przenoszenie z animowanym paskiem postępu, prędkością `MB/s`, anulowaniem (`⏹`) i **Drag & Drop** (Lewo ↔ Prawo oraz z Eksploratora Windows; przytrzymaj `Shift`, aby przenieść).
- **Menedżer serwerów `FTP / FTPS / SFTP` (`🌐 FTP/SFTP`)** — natywne FTP/FTPS (przeglądanie, pobieranie i wysyłanie między panelami bez zewnętrznych DLL) + mostek SFTP na wbudowanym w Windows **OpenSSH `sftp.exe`** (licencja BSD). Hasła tylko na sesję (niezapisywane na dysku).
- **Narzędzia dla wymagających:**
  - **`🔍 Szukaj` (`Ctrl+Shift+F`)** — rekurencyjne wyszukiwanie po nazwie i treści + **`Wyślij do panelu`**!
  - **`⇄ Sync`** — wizualna synchronizacja katalogów Lewo ↔ Prawo.
  - **`≠ Porównaj`** — podświetlanie unikalnych, nowszych i różnych plików (dopasowane do motywu ciemnego i jasnego).
  - **`⇄ Nazwy`** — masowa zmiana nazw (szukaj/zamień, prefiks z licznikiem `[C]`, podgląd na żywo).
  - **`◔ Rozmiary`** — obliczanie rozmiarów folderów w tle.
  - **`# Hash`** — kalkulator SHA-256 i MD5.
  - **`📦 ZIP` / `📂 Rozpakuj`** — szybkie pakowanie i rozpakowywanie archiwów ZIP.
  - **Pliki ukryte (`Ctrl+H` / `.*`)**, **duplikuj tutaj (`Ctrl+D`)**, **PowerShell tutaj (`>_`)**, **10 języków**, **motyw ciemny / jasny** i **pamięć sesji**.

## Audyt licencji — 100% darmowe i otwarte komponenty

| Funkcja | Implementacja | Licencja |
|---|---|---|
| Środowisko / UI | Wbudowany w Windows `.NET Framework 4.8` / WPF | Składnik systemu (zero dołączanych bibliotek) |
| ZIP | `System.IO.Compression` / `FileSystem` | Wbudowane w .NET (referencje MIT) |
| FTP / FTPS | `System.Net.FtpWebRequest` | Wbudowane w .NET |
| SFTP | Wbudowany w Windows `OpenSSH\sftp.exe` | **BSD License** (OpenSSH) |
| Hashe (SHA-256/MD5) | `System.Security.Cryptography` | Wbudowane w .NET |
| Kosz | `Microsoft.VisualBasic.FileIO` | Wbudowane w .NET |
| Kod NovaCommander | To repozytorium | **GPL-3.0** |

## Budowanie ze źródeł (Portable)
```powershell
dotnet build NovaCommander.csproj -c Release -o publish\ultra-portable
```

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
