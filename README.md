# Monitor Zdrowia Baterii (Windows)

Natywna aplikacja desktopowa **WPF (.NET 9)** do oceny zdrowia baterii, procentowego zużycia, prognozowania czasu pracy oraz pełnej identyfikacji urządzenia i baterii w systemie Windows.

## Funkcje
- **Ocena zdrowia i zużycia baterii (%)** z czytelnymi wskaźnikami pierścieniowymi.
- **Identyfikacja urządzenia i baterii (do zakupu zamiennika)**: dokładny model baterii, producent, numer seryjny, `Unique ID`, chemia ogniwa, pojemność (mWh / Wh), napięcie, model komputera, seria/rodzina, SKU, płyta główna, BIOS (odczyt przez **SMBIOS `RSMB`**, **Rejestr Windows** oraz **Win32 `IOCTL_BATTERY_*`**).
- **Szybkie akcje**: kopiowanie modelu baterii, kopiowanie pełnej identyfikacji, otwieranie wyszukiwarki zamiennika.
- **Prognozowanie czasu pracy**: scenariusze użycia (lekka praca, wideo, biuro, bieżące obciążenie, gry), czas do pełnego naładowania (z uwzględnieniem CC/CV) oraz trend degradacji (%/rok, czas do progu 80%).
- **Raport i historia**: integracja z `powercfg /batteryreport /xml`, wykres krzywej degradacji, ostatnie sesje zasilania, generowanie raportu HTML oraz eksport CSV.
- **Szczegóły zasilania systemu**: możliwości ACPI (`GetPwrCapabilities`), plany zasilania oraz taktowanie/stany C procesora (`CallNtPowerInformation`).
- **Tryb Demo** dla komputerów stacjonarnych i maszyn wirtualnych bez fizycznej baterii.

## Wymagania i uruchomienie
- Windows 10/11
- .NET 9 SDK (`net9.0-windows`)

```powershell
dotnet build BatteryHealthMonitor.csproj -c Debug
dotnet run --project BatteryHealthMonitor.csproj
```
