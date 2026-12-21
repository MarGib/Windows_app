> [🇬🇧 English](BatteryHealthMonitor-Guide.md) | 🇵🇱 **Polski**

# Battery Health Monitor — Poradnik użytkownika

## Po co jest ta aplikacja?

**Battery Health Monitor** to **w 100% darmowa, otwartoźródłowa i ultra-lekka** aplikacja portable dla Windows 10/11, która w ułamku sekundy pokazuje realny stan baterii w laptopie — bez instalatora i bez zbędnych megabajtów w tle.

| Zaleta | Szczegóły |
|---|---|
| **Mikroskopijny rozmiar** | **~260 KB** (jeden plik `.exe`, zamiast typowych 70–200 MB) |
| **100% za darmo (Open Source)** | Licencja **GPL-3.0** — bez reklam, bez subskrypcji, bez telemetrii |
| **Zero instalacji** | Działa na fabrycznie wbudowanym **`.NET Framework 4.8`** (Windows 10/11) |
| **Prywatność i praca offline** | Wszystkie odczyty są lokalne (przeglądarka otwiera się tylko po kliknięciu *Szukaj w Google*) |

## Jak uruchomić?

1. Pobierz **[`BatteryHealthMonitor.exe`](https://github.com/MarGib/Windows_app/raw/main/releases/BatteryHealthMonitor.exe)** (~260 KB).
2. Kliknij dwukrotnie — program uruchamia się natychmiast, bez instalacji i bez uprawnień administratora.

## Najważniejsze funkcje

- **Zdrowie i zużycie baterii (%)** — porównuje aktualną pojemność maksymalną z pojemnością fabryczną (np. `48,8 / 67,3 Wh` → `72,5% zdrowia`, `27,5% zużycia`).
- **Ile dłużej na nowej baterii (%)** — wylicza wprost, o ile procent dłużej działałby laptop po wymianie baterii (np. `+38% dłużej`).
- **Czas pracy i prognozy** — pobór/ładowanie mocy na żywo (W), napięcie (V), szacowany czas pracy na baterii i czas do pełnego naładowania.
- **Ładowarka i zasilanie** — prąd ładowania, stan zasilacza, liczba cykli, technologia ogniw, plan zasilania.
- **Identyfikacja zamiennika baterii** — pokazuje model laptopa, numer seryjny oraz dopasowuje dokładny kod baterii z bazy zgodności (np. `ASUS Battery` → `C41N1904`). Jednym kliknięciem kopiujesz dane lub szukasz baterii w Google.
- **Historia i eksport CSV** — zapisuje pomiary lokalnie i pozwala wyeksportować raport.
- **Ikona w zasobniku (Tray)** — działa dyskretnie przy zegarku, a po najechaniu myszką pokazuje najważniejsze parametry.
- **10 języków + własne tłumaczenia** — automatycznie wykrywa język Windows (PL, EN, DE, FR, IT, ES, NL, PT, CS, UK). Możesz dodać własny plik `.lang` w folderze `lang/` — instrukcja w [`BatteryHealthMonitor/lang/README.md`](../BatteryHealthMonitor/lang/README.md).
- **Motyw ciemny / jasny** — przełączany jednym kliknięciem z zapamiętaniem wyboru.

## Najczęstsze pytania (FAQ)

**Czy aplikację można uruchamiać z pendrive’a?**
Tak — wystarczy skopiować sam plik `.exe`.

**Co jeśli laptop zgłasza tylko „ASUS Battery”?**
Wbudowana baza zgodności dopisuje rzeczywisty model baterii (np. `C41N1904`) na podstawie modelu urządzenia.

**Czy działa na komputerze stacjonarnym?**
Tak — uruchomi się poprawnie i poinformuje o braku baterii.

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
