> [🇬🇧 English](SystemInspector-Guide.md) | 🇵🇱 **Polski**

# System Inspector — Poradnik użytkownika

## Po co jest ta aplikacja?

**System Inspector** to **w 100% darmowy, otwartoźródłowy i ultra-lekki** inspektor sprzętu, zestaw diagnostyczny oraz przybornik serwisowy dla **Windows 10/11**. Skanuje **ponad 170 parametrów sprzętu, firmware i sterowników w ~150 ms** — a całość (9 pełnych zakładek) mieści się w jednym pliku **~224 KB**.

| Zaleta | Szczegóły |
|---|---|
| **Mikroskopijny rozmiar** | **~224 KB** (jeden plik `.exe` — mniejszy niż jedno zdjęcie z telefonu) |
| **Błyskawiczne działanie** | Pełny skan systemu w **~150 ms** (bez powolnego WMI) |
| **100% za darmo (Open Source)** | Licencja **GPL-3.0** — bez reklam, opłat i telemetrii |
| **Zero instalacji** | Działa na fabrycznie wbudowanym **`.NET Framework 4.8`** (Windows 10/11) |
| **Gotowy do serwisu** | Idealny do szybkiej diagnostyki, doboru części (RAM/dysk) i audytu sprzętu |

## Jak uruchomić?

1. Pobierz **[`SystemInspector.exe`](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** (~224 KB).
2. Kliknij dwukrotnie, aby uruchomić. *(Opcjonalnie: uruchom jako Administrator, aby odczytać temperaturę i zużycie % SMART dysków.)*
3. Wpisz dowolne słowo w **globalnej wyszukiwarce** u góry (np. `LPDDR4`, `NVMe`, `BIOS`, `Serial`, `MAC`).

## Opis wszystkich 9 zakładek

1. **Podsumowanie** — czytelne karty: komputer, procesor, zużycie RAM, płyta/BIOS/CMOS, dyski i grafika, system/bezpieczeństwo/bateria.
2. **Wszystkie (Szukaj)** — pełna tabela ponad 170 właściwości z filtrowaniem na żywo, **Kopiuj wartość** i **Szukaj w Google**.
3. **RAM i płyta** — każda kość pamięci z SMBIOS Type 17 (slot, pojemność, typ, forma, taktowanie MT/s, producent, Part Number, numer seryjny). Automatycznie rozpoznaje **pamięć wlutowaną** (`Soldered`) oraz **wolne sloty do rozbudowy**.
4. **Dyski i GPU** — partycje logiczne (rozmiar, wolne miejsce, system plików) i karty graficzne (VRAM, wersja i data sterownika).
5. **Sterowniki** — lista zainstalowanych sterowników z filtrem, przyciskiem **Open Folder** (otwiera folder z plikiem `.inf`) oraz wyszukiwaniem aktualizacji.
6. **Procesy** — menedżer procesów na żywo: `PID`, `CPU %`, `RAM (MB)`, `IO (KB/s)`, wątki, uchwyty, liczba procesów potomnych oraz proces nadrzędny (`Parent`). Funkcje: **↑ Parent**, **End**, **End Tree**, zmiana priorytetu, **Live / Pause** i otwieranie lokalizacji pliku.
7. **Diagnostyka** — trzy szybkie testy:
   - **Zdrowie dysków i woluminów** — status `Healthy` / ostrzeżenia, typ i magistrala, firmware, temperatura i zużycie % SMART (jako Administrator) oraz kontrola wolnego miejsca.
   - **Test pamięci RAM** — test integralności bufora 64 MB z 3 wzorcami bitowymi (`0xAA`, `0x55`, XOR) i pomiarem przepustowości (MB/s) + przycisk uruchamiający **Diagnostykę pamięci Windows (`mdsched.exe`)**.
   - **Test prędkości sieci** — pomiar **Ping (ms)** (`1.1.1.1` / `8.8.8.8`) oraz **prędkości pobierania (Mbps / MB/s)** przez Cloudflare Edge (TLS 1.2).
8. **Sieć i porty** — karty sieciowe (MAC, prędkość, IP, brama/DNS) oraz skaner **aktywnych połączeń TCP i otwartych portów** wraz z PID i nazwą procesu.
9. **Narzędzia i Wi-Fi** — menu w stylu PowerToys z 24 narzędziami Windows (Edytor rejestru, Menedżer urządzeń, Zarządzanie dyskami, Defrag/Trim, Usługi, Podgląd zdarzeń, Opcje zasilania itd.), kopiowanie **klucza OEM z BIOS**, naprawa Admin (`sfc /scannow`, `DISM`, `chkdsk`, `Flush DNS`, `powercfg /energy`), **Clean Temp**, **Compare CSV**, **skaner Wi-Fi** i lista **programów startowych**.

## Szybkie akcje na górnym pasku

- **Wybór języka (10 języków)** — automatycznie wykrywany z Windows + obsługa własnych plików `lang/*.lang`.
- **◐ Motyw Ciemny / Jasny** — zapamiętywany między uruchomieniami.
- **⚡ Test (Bench)** — szybki 2-sekundowy mini-benchmark CPU + dysk.
- **PNG / HTML / TXT / CSV** — eksport karty sprzętowej `1200×630` (`PNG`) lub pełnych raportów.
- **Zasobnik (Tray)** — minimalizacja przy zegarku z bieżącym obciążeniem `CPU %` i `RAM %`.

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
