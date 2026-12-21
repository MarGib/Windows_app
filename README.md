# Windows_app

Kolekcja lekkich, nowoczesnych aplikacji narzędziowych dla systemu **Windows 10/11 (x64)**. Każda aplikacja znajduje się we własnym katalogu i jest docelowo budowana jako samodzielny plik **portable (`.exe`)** niewymagający instalowania dodatkowych środowisk.

## Aplikacje w repozytorium

| Katalog | Opis | Technologia | Wersja portable |
|---|---|---|---|
| [BatteryHealthMonitor](BatteryHealthMonitor/) | Ocena zdrowia baterii, zużycie %, prognoza czasu pracy, wykresy na żywo, identyfikacja urządzenia i baterii do zakupu zamiennika, ikona w zasobniku systemowym (tray). | C# / WPF (.NET 9) | `BatteryHealthMonitor/publish/portable/BatteryHealthMonitor.exe` |

## Jak zbudować wersję portable (dowolnej aplikacji)

```powershell
dotnet publish <NazwaKatalogu>\<NazwaProjektu>.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o <NazwaKatalogu>\publish\portable
```
