# Monitor Zdrowia Baterii (BatteryHealthMonitor)

> **Ultralekka aplikacja portable (~163 KB bazowo / ~207 KB z ikoną `.ico` i PL/EN)** — działa od razu na każdym **Windows 10 i Windows 11** dzięki fabrycznie wbudowanemu **`.NET Framework 4.8`**. Zero instalatora, zero pobierania runtime'ów, błyskawiczny start.

## Podgląd interfejsu

### Przegląd
![Przegląd](screenshots/01-przeglad.png)

### Czas pracy i prognozy
![Czas pracy i prognozy](screenshots/02-czas-pracy.png)

### Historia i raport
![Historia i raport](screenshots/03-historia.png)

### Szczegóły i zasilanie
![Szczegóły i zasilanie](screenshots/04-szczegoly.png)

## Najważniejsze funkcje
- **Ocena zdrowia i zużycia baterii (%)** z płynnie animowanymi wskaźnikami pierścieniowymi.
- **Zysk z nowej baterii** — pokazuje dokładnie, **o ile procent dłużej działałaby nowa bateria** (np. `Z 48,2 Wh na 57,0 Wh → +18,4% dłużej niż teraz`, `48,8 Wh → 67,0 Wh → +37,3%`).
- **Baza zgodności modeli baterii** — gdy firmware/ACPI zwraca tylko ogólną nazwę (np. `ASUS Battery`), aplikacja automatycznie dopasowuje kod zamiennika (np. **`C41N1904`**, a także popularne serie ASUS, Dell, Lenovo i HP).
- **Identyfikacja komputera i baterii** — odczyt przez **SMBIOS (`RSMB`)**, **Rejestr Windows** oraz **Win32 `IOCTL_BATTERY_*`** (producent, model, seria, SKU, S/N, płyta główna, BIOS, chemia, napięcie, Wh/mWh).
- **Jedno pole do kopiowania i wyszukiwania zamiennika** — gotowe zapytanie + przyciski **Kopiuj pole**, **Kopiuj wszystko** oraz **Szukaj w Google**.
- **Ikona w zasobniku systemowym (tray)** — dynamiczny procent naładowania, kolorowy wskaźnik i chmurka z parametrami po najechaniu myszką.
- **Dwa języki: Polski / English** — wykrywane automatycznie na podstawie języka systemu Windows, z przełącznikiem **`EN / PL`** w prawym górnym rogu.
- **Własna ikona aplikacji** (`Assets/app.ico`, rozdzielczości 16–256 px).
- **Responsywny widok bez przewijania** dopasowujący się do rozmiaru okna.
- **Prognozowanie czasu pracy i degradacji** — scenariusze (`Obecna 100%` vs `Nowa 100%`), czas do pełnego naładowania (CC/CV), tempo zużycia (%/rok, czas do 80%).
- **Integracja z `powercfg /batteryreport /xml`** — historia pojemności, sesje zasilania, generowanie raportu HTML oraz eksport CSV.
- **Tryb Demo** — do podglądu na komputerach stacjonarnych i maszynach wirtualnych bez baterii.

## Polecana wersja (Portable — zero instalacji)

```powershell
dotnet build BatteryHealthMonitor.csproj -c Release -o publish\ultra-portable
```

Uruchom wygenerowany plik `publish\ultra-portable\BatteryHealthMonitor.exe` — to wszystko!  
*(Wersja z ikoną i PL/EN zajmuje ok. **207 KB**, wcześniejsza wersja bez zasobów ikony i tłumaczeń **163 KB** — ponad **350–445× mniej** niż paczka self-contained .NET 9 ~74 MB.)*
