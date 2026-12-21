> [🇬🇧 English](README.md) | 🇵🇱 **Polski**

# Windows_app

> **[⬇ Pobierz BatteryHealthMonitor.exe (~260 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe)** • **[⬇ Pobierz SystemInspector.exe (~120 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** — Windows 10/11, bez instalacji.

Kolekcja lekkich, nowoczesnych aplikacji narzędziowych dla systemu **Windows 10/11**. Każda aplikacja znajduje się we własnym katalogu i działa **portable od pierwszego kliknięcia** — na fabrycznie wbudowanym w Windows środowisku **`.NET Framework 4.8`**, bez instalowania czegokolwiek i bez wielomegabajtowych paczek.

## Aplikacje w repozytorium

| Aplikacja | Opis | Rozmiar | Środowisko |
|---|---|---|---|
| **[BatteryHealthMonitor](BatteryHealthMonitor/README.pl.md)** | Ocena zdrowia i zużycia baterii (%), wyliczenie **o ile % dłużej działałaby nowa bateria**, prognoza czasu pracy i degradacji, wykresy na żywo, **baza zgodności baterii** (np. `ASUS Battery` → `C41N1904`), identyfikacja urządzenia, wyszukiwanie zamiennika w Google, **ikona w zasobniku (tray)**, **10 języków** (auto z OS). | **~260 KB** | `.NET Framework 4.8` |
| **[SystemInspector](SystemInspector/README.pl.md)** | Ultraszybki inspektor całego komputera (~180 ms): SMBIOS, BIOS/UEFI/EC/CMOS, płyta główna, każda kość RAM (Part Number, S/N), CPU, dyski NVMe/partycje, GPU, sieć, bateria, wyszukiwarka globalna, eksport TXT/CSV. | **~120 KB** | `.NET Framework 4.8` |

### Podgląd — BatteryHealthMonitor

![Przegląd — BatteryHealthMonitor](BatteryHealthMonitor/screenshots/01-przeglad.png)

## Gotowe pliki portable (`releases/`)

Skompilowane, samodzielne pliki `.exe` znajdują się w katalogu **[`releases/`](releases/)** oraz automatycznie w sekcji **[Releases](https://github.com/MarGib/Windows_app/releases/latest)** po prawej stronie repozytorium. Wystarczy pobrać i uruchomić — bez instalacji.

## Budowanie wersji portable

```powershell
dotnet build BatteryHealthMonitor\BatteryHealthMonitor.csproj -c Release -o BatteryHealthMonitor\publish\ultra-portable
```

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
