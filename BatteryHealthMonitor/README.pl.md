> [🇬🇧 English](README.md) | 🇵🇱 **Polski**

# Monitor Zdrowia Baterii (BatteryHealthMonitor)

> **[⬇ Pobierz BatteryHealthMonitor.exe (Portable, ~260 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe)** — działa od razu na każdym **Windows 10 i Windows 11** dzięki fabrycznie wbudowanemu **`.NET Framework 4.8`**. Zero instalatora, zero pobierania runtime'ów, błyskawiczny start.

## Podgląd interfejsu

### Przegląd (tryb ciemny)
![Przegląd ciemny](screenshots/01-przeglad.png)

### Przegląd (tryb jasny)
![Przegląd jasny](screenshots/05-przeglad-light.png)

### Czas pracy i prognozy
![Czas pracy i prognozy](screenshots/02-czas-pracy.png)

### Historia i raport
![Historia i raport](screenshots/03-historia.png)

### Szczegóły i zasilanie
![Szczegóły i zasilanie](screenshots/04-szczegoly.png)

## Najważniejsze funkcje
- **Ocena zdrowia i zużycia baterii (%)** z płynnie animowanymi wskaźnikami pierścieniowymi.
- **Zysk z nowej baterii** — pokazuje dokładnie, **o ile procent dłużej działałaby nowa bateria** (np. `Z 48,8 Wh na 67,3 Wh → +38% dłużej niż teraz`).
- **Baza zgodności modeli baterii** — gdy firmware/ACPI zwraca tylko ogólną nazwę (np. `ASUS Battery`), aplikacja automatycznie dopasowuje kod zamiennika (np. **`C41N1904`**, a także popularne serie ASUS, Dell, Lenovo i HP).
- **Identyfikacja komputera i baterii** — odczyt przez **SMBIOS (`RSMB`)**, **Rejestr Windows** oraz **Win32 `IOCTL_BATTERY_*`** (producent, model, seria, SKU, S/N, płyta główna, BIOS, chemia, napięcie, Wh/mWh).
- **Jedno pole do kopiowania i wyszukiwania zamiennika** — gotowe zapytanie + przyciski **Kopiuj pole**, **Kopiuj wszystko** oraz **Szukaj w Google**.
- **Ikona w zasobniku systemowym (tray)** — dynamiczny procent naładowania, kolorowy wskaźnik i chmurka z parametrami po najechaniu myszką.
- **10 wbudowanych języków** (`EN`, `PL`, `DE`, `FR`, `IT`, `ES`, `NL`, `PT`, `CS`, `UK`) — wykrywane automatycznie na podstawie języka Windows, z rozwijaną listą w nagłówku. Współtwórcy mogą też dorzucić własny plik UTF-8 `lang/*.lang` obok `.exe` bez rekompilacji (zobacz [lang/README.md](lang/README.md)).
- **Telemetria ładowarki i ładowania** — moc ładowania (W), aktualny prąd (**A / mA**), napięcie (V), szacowany **czas do 80% i 100%** (faza CC/CV) oraz klasa mocy ładowarki.
- **Własna ikona aplikacji** (`Assets/app.ico`, rozdzielczości 16–256 px).
- **Responsywny widok bez przewijania** dopasowujący się do rozmiaru okna.
- **Prognozowanie czasu pracy i degradacji** — scenariusze (`Obecna 100%` vs `Nowa 100%`), czas do pełnego naładowania (CC/CV), tempo zużycia (%/rok, czas do 80%).
- **Integracja z `powercfg /batteryreport /xml`** — historia pojemności, sesje zasilania, generowanie raportu HTML oraz eksport CSV.
- **Tryb Demo** — do podglądu na komputerach stacjonarnych i maszynach wirtualnych bez baterii.

## Budowanie (Portable — zero instalacji)

```powershell
dotnet build BatteryHealthMonitor.csproj -c Release -o publish\ultra-portable
```

Uruchom wygenerowany plik `publish\ultra-portable\BatteryHealthMonitor.exe` — to wszystko!  
*(~208 KB wraz z osadzoną ikoną `.ico` i tłumaczeniami PL/EN; wcześniejsza bazowa wersja miała 163 KB — ponad 350–445× mniej niż paczka self-contained .NET 9.)*

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
