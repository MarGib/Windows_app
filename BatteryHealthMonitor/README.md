# Monitor Zdrowia Baterii (BatteryHealthMonitor)

Natywna aplikacja desktopowa **WPF (.NET 9)** do oceny zdrowia baterii, procentowego zużycia, prognozowania czasu pracy oraz pełnej identyfikacji urządzenia i baterii w systemie Windows.

## Funkcje
- **Ocena zdrowia i zużycia baterii (%)** z płynnie animowanymi wskaźnikami pierścieniowymi.
- **Responsywny widok bez przewijania** dopasowujący się do rozmiaru okna.
- **Identyfikacja urządzenia i baterii (do zakupu zamiennika)**: dokładny model baterii, producent, numer seryjny, `Unique ID`, chemia ogniwa, pojemność (mWh / Wh), napięcie, model komputera, seria/rodzina, SKU, płyta główna, BIOS (odczyt przez **SMBIOS `RSMB`**, **Rejestr Windows** oraz **Win32 `IOCTL_BATTERY_*`**).
- **Szybkie wyszukiwanie zamiennika**: jedno edytowalne pole z nazwą urządzenia, modelem i modelem baterii + przyciski **Kopiuj pole**, **Kopiuj wszystko** oraz **Szukaj w Google**.
- **Ikona w zasobniku systemowym (tray)** z dynamicznym procentem naładowania i chmurką po najechaniu myszką.
- **Prognozowanie czasu pracy**: scenariusze użycia, czas do pełnego naładowania (CC/CV) oraz trend degradacji (%/rok, czas do progu 80%).
- **Raport i historia**: integracja z `powercfg /batteryreport /xml`, wykres krzywej degradacji, ostatnie sesje zasilania, raport HTML oraz eksport CSV.
- **Tryb Demo** dla komputerów stacjonarnych i maszyn wirtualnych bez fizycznej baterii.

## Budowanie i wersja portable

```powershell
# Uruchomienie deweloperskie
dotnet run --project BatteryHealthMonitor.csproj

# Publikacja samodzielnego pliku portable (.exe)
dotnet publish BatteryHealthMonitor.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish\portable
```

Gotowy plik przenośny: `publish\portable\BatteryHealthMonitor.exe` (nie wymaga instalowania .NET na komputerze docelowym).
