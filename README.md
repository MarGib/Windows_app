# Windows_app

Kolekcja lekkich, nowoczesnych aplikacji narzędziowych dla systemu **Windows 10/11 (x64)**. Każda aplikacja znajduje się we własnym katalogu i jest docelowo budowana jako samodzielny plik **portable (`.exe`)** niewymagający instalowania dodatkowych środowisk.

## Aplikacje w repozytorium

| Katalog | Opis | Technologia | Wersja portable |
|---|---|---|---|
| [BatteryHealthMonitor](BatteryHealthMonitor/) | Ocena zdrowia baterii, zużycie %, zysk z nowej baterii, prognoza czasu pracy, wykresy na żywo, identyfikacja urządzenia i baza zgodności baterii (np. `ASUS Battery` → `C41N1904`), ikona w zasobniku systemowym. | C# / WPF (`.NET Framework 4.8` — wbudowany w Windows 10/11) | **163 KB** (`BatteryHealthMonitor/publish/ultra-portable/BatteryHealthMonitor.exe`) |

### Podgląd — BatteryHealthMonitor

![Przegląd — BatteryHealthMonitor](BatteryHealthMonitor/screenshots/01-przeglad.png)

## Jak zbudować wersję portable (dowolnej aplikacji)

```powershell
dotnet build BatteryHealthMonitor\BatteryHealthMonitor.csproj -c Release -o BatteryHealthMonitor\publish\ultra-portable
```
