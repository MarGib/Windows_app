# Monitor Zdrowia Baterii (BatteryHealthMonitor)

Natywna aplikacja desktopowa **WPF (.NET 9)** do oceny zdrowia baterii, procentowego zużycia, prognozowania czasu pracy oraz pełnej identyfikacji urządzenia i baterii w systemie Windows.

## Podgląd interfejsu

### Przegląd
![Przegląd](screenshots/01-przeglad.png)

### Czas pracy i prognozy
![Czas pracy i prognozy](screenshots/02-czas-pracy.png)

### Historia i raport
![Historia i raport](screenshots/03-historia.png)

### Szczegóły i zasilanie
![Szczegóły i zasilanie](screenshots/04-szczegoly.png)

## Funkcje
- **Ocena zdrowia i zużycia baterii (%)** z płynnie animowanymi wskaźnikami pierścieniowymi i informacją, **o ile procent dłużej działałaby nowa bateria** (np. `48,2 Wh → 57,0 Wh`, `+18,4%`).
- **Responsywny widok bez przewijania** dopasowujący się do rozmiaru okna.
- **Identyfikacja urządzenia i baterii (do zakupu zamiennika)**: dokładny model baterii (w tym **baza zgodności**, gdy firmware zwraca tylko ogólne `ASUS Battery` → np. `C41N1904`), producent, numer seryjny, `Unique ID`, chemia ogniwa, pojemność (mWh / Wh), napięcie, model komputera, seria/rodzina, SKU, płyta główna, BIOS.
- **Szybkie wyszukiwanie zamiennika**: jedno edytowalne pole z nazwą urządzenia, modelem i modelem baterii + przyciski **Kopiuj pole**, **Kopiuj wszystko** oraz **Szukaj w Google**.
- **Ikona w zasobniku systemowym (tray)** z dynamicznym procentem naładowania i chmurką po najechaniu myszką.
- **Prognozowanie czasu pracy**: scenariusze użycia (`Obecna 100%` vs `Nowa 100%`), czas do pełnego naładowania (CC/CV) oraz trend degradacji (%/rok, czas do progu 80%).
- **Raport i historia**: integracja z `powercfg /batteryreport /xml`, wykres krzywej degradacji, ostatnie sesje zasilania, raport HTML oraz eksport CSV.
- **Tryb Demo** dla komputerów stacjonarnych i maszyn wirtualnych bez fizycznej baterii.

## Wersja portable (~163 KB — zero instalacji!)

Aplikacja jest zbudowana pod **`.NET Framework 4.8`**, który jest **fabrycznie wbudowany w każdy Windows 10 i Windows 11**.  
Efekt: **jeden plik `BatteryHealthMonitor.exe` (~163 KB / 0,16 MB)**, błyskawiczny start, zero dodatkowych plików i zero instalowania czegokolwiek!

```powershell
dotnet build BatteryHealthMonitor.csproj -c Release -o publish\ultra-portable
```

Gotowy plik: `publish\ultra-portable\BatteryHealthMonitor.exe`
