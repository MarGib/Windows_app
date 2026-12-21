> [🇬🇧 English](SystemInspector-Guide.md) | 🇵🇱 **Polski**

# System Inspector — Kompletna instrukcja obsługi

> **[⬇ Pobierz SystemInspector.exe (~224 KB, Portable)](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** — **100% za darmo**, **Open Source (`GPL-3.0`)**, zero instalatora, działa na wbudowanym w Windows 10/11 **`.NET Framework 4.8`**.

## Spis treści
1. [Szybki start i wymagania](#1-szybki-start-i-wymagania)
2. [Górny pasek i szybkie akcje](#2-górny-pasek-i-szybkie-akcje)
3. [Globalna wyszukiwarka komponentów](#3-globalna-wyszukiwarka-komponentów)
4. [Zakładka 1 — Podsumowanie](#4-zakładka-1--podsumowanie)
5. [Zakładka 2 — Wszystkie (Szukaj)](#5-zakładka-2--wszystkie-szukaj)
6. [Zakładka 3 — RAM i płyta](#6-zakładka-3--ram-i-płyta)
7. [Zakładka 4 — Dyski i GPU](#7-zakładka-4--dyski-i-gpu)
8. [Zakładka 5 — Sterowniki](#8-zakładka-5--sterowniki)
9. [Zakładka 6 — Procesy](#9-zakładka-6--procesy)
10. [Zakładka 7 — Diagnostyka (dyski, RAM, sieć)](#10-zakładka-7--diagnostyka-dyski-ram-sieć)
11. [Zakładka 8 — Sieć i otwarte porty TCP](#11-zakładka-8--sieć-i-otwarte-porty-tcp)
12. [Zakładka 9 — Narzędzia i Wi-Fi](#12-zakładka-9--narzędzia-i-wi-fi)
13. [Zasobnik, motywy, języki i ustawienia](#13-zasobnik-motywy-języki-i-ustawienia)
14. [Parametry wiersza poleceń (CLI)](#14-parametry-wiersza-poleceń-cli)
15. [Praktyczne scenariusze serwisowe](#15-praktyczne-scenariusze-serwisowe)
16. [FAQ i prywatność](#16-faq-i-prywatność)

---

## 1. Szybki start i wymagania

- **System:** Windows 10 lub Windows 11 (zalecany 64-bit; działa również na 32-bit).
- **Środowisko:** Fabrycznie wbudowane **`.NET Framework 4.8`** (niczego nie trzeba doinstalowywać).
- **Rozmiar na dysku:** **~224 KB** — jeden plik `.exe`, możesz go uruchamiać z Pulpitu, folderu Pobrane lub z pendrive’a.
- **Uprawnienia:** Działa bez uprawnień Administratora. Uruchom **jako Administrator** tylko wtedy, gdy chcesz:
  - Odczytać temperaturę i zużycie % **SMART** dysków w zakładce **Diagnostyka**.
  - Zamykać chronione/systemowe procesy w zakładce **Procesy**.
  - Uruchamiać polecenia naprawcze (`sfc`, `DISM`, `chkdsk`).

---

## 2. Górny pasek i szybkie akcje

![System Inspector — Podsumowanie](../SystemInspector/screenshots/01-summary.png)

| Element | Jak używać / Co robi |
|---|---|
| **Odznaka skanu** (`⚡ 151 ms • 174 fields`) | Pokazuje czas ostatniego pełnego skanu oraz liczbę zebranych parametrów. |
| **Licznik na żywo** (`CPU % • RAM %`) | Odświeża się co **2,5 s**, pokazując bieżące zużycie procesora i pamięci. |
| **Wybór języka** (`🌐 PL / EN / ...`) | Przełącza interfejs między **10 wbudowanymi językami** (`EN`, `PL`, `DE`, `FR`, `IT`, `ES`, `NL`, `PT`, `CS`, `UK`). Język wykrywa się automatycznie z Windows. Obsługuje własne pliki `lang/*.lang`. |
| **Motyw** (`◐` / `☾`) | Natychmiastowo przełącza tryb **ciemny / jasny** i zapamiętuje wybór. |
| **`⚡ Test` (`Bench`)** | Uruchamia szybki **~2-sekundowy mini-benchmark CPU + dysk** i wyświetla podsumowanie. |
| **`PNG`** | Zapisuje estetyczną kartę specyfikacji **`1200×630` PNG** (idealną do wysłania na forum, do serwisu albo w ogłoszeniu sprzedaży). |
| **`HTML`** | Zapisuje czytelny, stylowy raport **HTML** i otwiera go w przeglądarce. |
| **`TXT`** | Eksportuje pełny raport w czystym pliku tekstowym. |
| **`CSV`** | Eksportuje wszystkie pola do pliku `.csv` (wykorzystywanego też przez funkcję **Compare CSV** do wykrywania zmian po serwisie). |
| **`Zasobnik` (`Tray`)** | Chowa okno do zasobnika systemowego obok zegara, utrzymując podgląd CPU/RAM. |
| **`Kopiuj wszystko`** | Kopiuje cały raport sprzętowy do schowka (`[Kategoria] Komponent — Nazwa: Wartość`). |
| **`↻ Skanuj`** | Ponownie wykonuje pełny skan sprzętu, BIOS/UEFI, pamięci, dysków i sterowników. |

---

## 3. Globalna wyszukiwarka komponentów

![Globalna wyszukiwarka](../SystemInspector/screenshots/10-global-search.png)

Znajduje się tuż pod górnym paskiem i jest widoczna niezależnie od aktywnej zakładki.

- **Filtrowanie wielowyrazowe:** Wpisuj kilka słów oddzielonych spacją (np. `micron 4267`, `nvme sn730`, `bios date`, `tpm`, `mac`) — wynik musi pasować do wszystkich słów naraz (**AND**).
- **Automatyczne przełączenie:** Wpisanie tekstu od razu przełącza widok na zakładkę **Wszystkie (Szukaj)**.
- **Licznik wyników:** Informuje, ile parametrów pasuje do wyszukiwania (np. `174 items`).
- **`Kopiuj wartość`:** Kopiuje pole `Value` zaznaczonego wiersza (lub samo zapytanie, jeśli nic nie jest zaznaczone).
- **`🔍 Szukaj w Google`:** Otwiera Google z zaznaczoną wartością (szybkie wyszukiwanie numerów części, SKU czy sterowników).

---

## 4. Zakładka 1 — Podsumowanie

Sześć kart z najważniejszymi danymi o komputerze:
1. **KOMPUTER I IDENTYFIKACJA** — producent, dokładny model, rodzina/seria, SKU, numer seryjny, typ obudowy.
2. **PROCESOR (CPU)** — pełna nazwa, rdzenie fizyczne / wątki, gniazdo (Socket), taktowanie bazowe i maksymalne (MHz), pamięć cache L1/L2/L3.
3. **PAMIĘĆ (RAM)** — całkowita pojemność, pasek zużycia na żywo, zajęte GB (%), obsadzone/wszystkie sloty oraz skrót kości (`rozmiar, typ @ taktowanie`).
4. **PŁYTA GŁÓWNA / BIOS / CMOS** — producent i model płyty, wersja/data BIOS, SMBIOS, numer seryjny płyty oraz sondy napięcia ACPI (z jasną informacją, gdy OEM nie udostępnia napięcia baterii CMOS).
5. **DYSKI I GRAFIKA** — nazwy kart GPU, modele dysków fizycznych i magistrale oraz 3 pierwsze partycje z wolnym miejscem.
6. **SYSTEM / BEZPIECZEŃSTWO / BATERIA** — edycja i build Windows, Secure Boot, TPM oraz kondycja/zużycie baterii (lub informacja o komputerze stacjonarnym).

---

## 5. Zakładka 2 — Wszystkie (Szukaj)

![Wszystkie parametry](../SystemInspector/screenshots/02-all-specs.png)

Płaska, sortowalna tabela zawierająca **ponad 170 parametrów sprzętu, firmware, systemu i sterowników**.

- **Kolumny:** `Category`, `Component`, `Property`, `Value`.
- **Jak używać:** Kliknij nagłówek kolumny, aby posortować; zaznacz wiersz i użyj przycisków **`Kopiuj wartość`** lub **`🔍 Szukaj w Google`** u góry.

---

## 6. Zakładka 3 — RAM i płyta

![RAM i płyta](../SystemInspector/screenshots/03-ram-board.png)

Stworzona po to, żeby odpowiedzieć na pytanie: **„Czy mogę dołożyć lub wymienić RAM i jaką dokładnie kość kupić?”**

- **Górna tabela — Fizyczne moduły pamięci (SMBIOS Type 17):**
  - Pokazuje każdą kość osobno (`Slot`, `Size (GB)`, `Type`, `Form`, `Speed (MT/s)`, `Manufacturer`, `Part Number`, `Serial`).
  - Automatycznie rozszyfrowuje `FF #11` jako **`Soldered (Row of chips)`** (pamięć wlutowana w płytę).
- **Pasek informacji o rozbudowie (prawy górny róg):**
  - Ostrzega wyraźnie, gdy pamięć jest **wlutowana na stałe** (brak możliwości wymiany).
  - W przeciwnym razie podaje liczbę **wolnych slotów** i **maksymalną obsługiwaną pojemność**.
- **Dolna tabela — Sloty rozszerzeń i płyta główna:**
  - Pokazuje sloty PCIe / M.2 z **SMBIOS Type 9**.
  - Jeśli BIOS producenta nie publikuje tablicy Type 9, wyświetla **zestawienie płyty, BIOS, kontrolera pamięci i interfejsu dysku**.

---

## 7. Zakładka 4 — Dyski i GPU

![Dyski i GPU](../SystemInspector/screenshots/09-storage-gpu.png)

- **Partycje logiczne:** Lista zamontowanych woluminów (`Drive`, `Label`, `FS`, `Total (GB)`, `Free (GB)`, `Used %`).
- **Karty graficzne (GPU):** Lista układów zintegrowanych i dedykowanych (`GPU Name`, `Vendor`, `VRAM (GB)`, `Driver Version`, `Driver Date`).

---

## 8. Zakładka 5 — Sterowniki

![Sterowniki](../SystemInspector/screenshots/04-drivers.png)

- **Pole filtra:** Błyskawicznie wyszukuje po nazwie urządzenia, klasie, dostawcy, wersji lub nazwie pliku `.inf`.
- **Kolumny:** `Class`, `Device`, `Provider`, `Version`, `Date`, `INF File`.
- **`📂 Open Folder`:** Otwiera Eksplorator Windows dokładnie na pliku `.inf` wybranego sterownika (lub w `C:\Windows\INF`).
- **`🔍 Search Update`:** Szuka najnowszego sterownika w Google (`<Provider> <DeviceName> driver download Windows 11`).

---

## 9. Zakładka 6 — Procesy

![Procesy](../SystemInspector/screenshots/06-processes.png)

Lekka i szybka alternatywa dla Menedżera zadań, nastawiona na **hierarchię procesów i szybką diagnostykę**.

- **Licznik u góry:** Liczba procesów, wątków, uchwytów oraz łączne zużycie pamięci roboczej (`GB WS`).
- **Filtr:** Wyszukuje po nazwie procesu, PID, rodzicu, tytule okna lub ścieżce do pliku.
- **Kolumny:** `PID`, `Process Name`, `CPU %`, `RAM (MB)`, `IO (KB/s)`, `Thr` (wątki), `Hnd` (uchwyty), `Kids` (procesy potomne), `Parent (PID)`, `Window Title`.
- **Przyciski:**
  - **`● Live` / `⏸ Paused`:** Włącza/wstrzymuje automatyczne odświeżanie co 2,5 s.
  - **`↑ Parent`:** Zaznacza i przewija do **procesu nadrzędnego**, który uruchomił wybrany proces.
  - **`📂 Path`:** Otwiera Eksplorator Windows ze wskazaniem pliku `.exe`.
  - **`⚠ End`:** Kończy zaznaczony proces (po potwierdzeniu).
  - **`☠ End Tree`:** Kończy zaznaczony proces **oraz wszystkie jego procesy potomne** (w komunikacie podaje ich liczbę).
- **Menu kontekstowe (prawy przycisk myszy):**
  - `Select Parent Process`, `Open File Location`, `Copy PID`, `Search Google`
  - `Set Priority` → `High`, `Above Normal`, `Normal`, `Below Normal`, `Idle`
  - `End Process` / `End Process Tree`

---

## 10. Zakładka 7 — Diagnostyka (dyski, RAM, sieć)

![Diagnostyka](../SystemInspector/screenshots/08-diagnostics.png)

Trzy wbudowane testy diagnostyczne bez pobierania dodatkowych narzędzi:

### Test zdrowia i integralności pamięci RAM
- Pasek bieżącego obciążenia `Used / Total GB (%)`.
- **`▶ Quick RAM Test (64 MB)`:** Alokuje bufor 64 MB, zapisuje i weryfikuje **3 wzorce bitowe**:
  1. Szachownica `0xAA`
  2. Odwrócona szachownica `0x55`
  3. Wzorzec zależny od adresu `(i * 31) ^ 0xA5`
  - Zwraca wynik **PASS / FAIL**, liczbę błędów, czas (`ms`) i przepustowość (`MB/s`).
- **`Windows Memory Diag.`:** Uruchamia wbudowane narzędzie **`mdsched.exe`** do pełnego testu pamięci przy restarcie komputera.

### Test prędkości sieci
- **`▶ Run Speed Test (10 MB)`:**
  1. Wykonuje 3 testy Ping do `1.1.1.1` (zapasowo `8.8.8.8`), podając średnie opóźnienie **`Ping (ms)`**.
  2. Pobiera plik testowy **10 MB** przez **TLS 1.2** z **Cloudflare Edge** i pokazuje na żywo prędkość w **`Mbps`** oraz **`MB/s`**.
- W przypadku braku internetu poprawnie wyświetla status `Offline`.

### Zdrowie dysków i woluminów
- **`↻ Check Disks`:** Pobiera dane z `Get-PhysicalDisk` i `Get-StorageReliabilityCounter` oraz łączy je z analizą wolnego miejsca na partycjach.
- **Kolumny:** `ID`, `Disk / Volume`, `Type / Bus`, `Health`, `Status`, `Size (GB)`, `Temp`, `Wear`, `Note / Details`.
- *Wskazówka:* Uruchom `SystemInspector.exe` **jako Administrator**, aby zobaczyć temperaturę **`Temp`** (`°C`) oraz zużycie **`Wear`** (`%`) z odczytów SMART.
- Automatycznie oznacza partycje z małą ilością miejsca (`Notice` < 20% wolnego, `Low Space` < 10% wolnego).

---

## 11. Zakładka 8 — Sieć i otwarte porty TCP

![Sieć i porty](../SystemInspector/screenshots/07-network-ports.png)

- **Karty sieciowe:** Wszystkie interfejsy fizyczne i wirtualne (`Interface`, `Description`, `Status`, `MAC Address`, `Speed (Mbps)`, `IP Address`, `Gateway / DNS`).
- **Aktywne połączenia TCP i otwarte porty:** Przycisk **`↻ Scan Ports`** skanuje gniazda TCP (`GetExtendedTcpTable`), pokazując `Proto`, `Local Endpoint`, `Remote Endpoint`, `State`, `PID` oraz nazwę **`Process`**.

---

## 12. Zakładka 9 — Narzędzia i Wi-Fi

![Narzędzia i Wi-Fi](../SystemInspector/screenshots/05-tools-wifi.png)

### Menu narzędzi Windows w stylu PowerToys (24 skróty)

| SYSTEM & DIAGNOSTICS | DISKS, POWER & TERMINAL | NETWORK & SETTINGS |
|---|---|---|
| Edytor rejestru (`regedit.exe`) | Zarządzanie dyskami (`diskmgmt.msc`) | Karty sieciowe (`ncpa.cpl`) |
| Menedżer urządzeń (`devmgmt.msc`) | Defragmentacja / Trim (`dfrgui.exe`) | Zapora sieciowa (`wf.msc`) |
| Menedżer zadań (`taskmgr.exe`) | Oczyszczanie dysku (`cleanmgr.exe`) | Windows Update (`ms-settings:`) |
| Informacje o systemie (`msinfo32.exe`) | Opcje zasilania (`powercfg.cpl`) | Zainstalowane aplikacje (`ms-settings:`) |
| Podgląd zdarzeń (`eventvwr.msc`) | Terminal / CMD (`cmd.exe`) | Właściwości systemu (`sysdm.cpl`) |
| Usługi (`services.msc`) | **Copy OEM Key** (klucz BIOS MSDM) | Panel sterowania (`control.exe`) |
| Monitor zasobów (`resmon.exe`) | Monitor wydajności (`perfmon.msc`) | Ustawienia dźwięku (`mmsys.cpl`) |
| Zasady grupy (`gpedit.msc`) | Eksplorator plików (`explorer.exe`) | Data i godzina (`timedate.cpl`) |

### Polecenia naprawcze (Admin) i dodatkowe narzędzia
Kliknięcie uruchamia **wiersz poleceń jako Administrator** (`cmd.exe /k ...`):
- **`sfc /scannow`** — skanuje i naprawia uszkodzone pliki systemowe Windows.
- **`DISM /RestoreHealth`** — naprawia magazyn składników obrazu Windows.
- **`chkdsk /scan`** — sprawdza spójność systemu plików w trybie online.
- **`Flush DNS`** — wykonuje `ipconfig /flushdns` (czyści pamięć podręczną DNS).
- **`powercfg /energy`** — generuje 60-sekundowy raport efektywności energetycznej.
- **`🧹 Clean Temp`** — bezpiecznie usuwa nieużywane pliki tymczasowe, pomijając pliki zablokowane, i podaje ile MB zwolniono.
- **`🔀 Compare CSV`** — porównuje aktualny stan komputera z wcześniej zapisanym plikiem `.csv` i wypisuje każdą różnicę.

### Skaner Wi-Fi i programy startowe
- **Dostępne sieci Wi-Fi (`↻ Scan Wi-Fi`):** Pokazuje SSID, siłę sygnału %, standard radia, kanał i metodę szyfrowania.
- **Programy startowe (`Run`):** Lista wpisów autostartu z rejestru (`Scope`, `Name`, `Command`) + **`📂 Open Location`** do podglądu pliku.

---

## 13. Zasobnik, motywy, języki i ustawienia

![Motyw jasny](../SystemInspector/screenshots/11-summary-light.png)

- **Zasobnik systemowy (Tray):** Kliknięcie **`Zasobnik`** lub przycisku zamknięcia (`×`) chowa program przy zegarku z dynamicznym podglądem `CPU % • RAM %`. Prawy przycisk myszy na ikonie pozwala **przywrócić okno** lub **całkowicie zamknąć** program.
- **Zapis ustawień:** Wybrany motyw (`dark` / `light`) zapisuje się w `%LocalAppData%\SystemInspector\settings.ini`.
- **Własny plik językowy:** Utwórz folder `lang\` obok pliku `SystemInspector.exe` i umieść w nim plik UTF-8 `<kod>.lang` z parami `klucz=wartość` (oraz nagłówkiem `# Name: Nazwa Języka`). Program wykryje go automatycznie przy starcie.

---

## 14. Parametry wiersza poleceń (CLI)

| Parametr | Działanie |
|---|---|
| `--capture-screenshots <folder>` | Skanuje sprzęt, przełącza kolejne zakładki, zapisuje zrzuty ekranu PNG (`01-summary.png` … `08-diagnostics.png`) do podanego folderu i zamyka program (`ExitCode: 0`). |

---

## 15. Praktyczne scenariusze serwisowe

- **Dobór/wymiana pamięci RAM:** Zakładka **RAM i płyta** → sprawdź komunikat w prawym górnym rogu oraz `Form`, `Speed (MT/s)` i `Part Number`.
- **Szybki audyt używanego laptopa przed zakupem:** **Podsumowanie** (numer seryjny, zdrowie baterii) → **Diagnostyka** (`Check Disks` + `Quick RAM Test`) → eksport **PNG / HTML**.
- **Który program blokuje port:** **Sieć i porty** → **`↻ Scan Ports`** → sprawdź kolumnę `Local Endpoint` i `Process`.
- **Ubicia zawieszonego drzewa procesów:** **Procesy** → zaznacz proces → **`↑ Parent`** → **`☠ End Tree`**.
- **Naprawa niestabilnego Windowsa:** **Narzędzia i Wi-Fi** → po kolei **`DISM /RestoreHealth`**, **`sfc /scannow`**, **`chkdsk /scan`**.
- **Kontrola zmian po naprawie:** Zapisz **`CSV`** przed oddaniem sprzętu, a po odbiorze użyj **`🔀 Compare CSV`**.

---

## 16. FAQ i prywatność

- **Czy program jest naprawdę darmowy?** Tak — w 100% darmowy i otwarty na licencji **`GPL-3.0`**.
- **Czy wysyła jakiekolwiek dane w tle?** Nie. Wszystkie odczyty są lokalne. Połączenie z internetem jest używane **wyłącznie** po kliknięciu **`▶ Run Speed Test`** (`1.1.1.1`/`8.8.8.8`, `speed.cloudflare.com`) lub **`🔍 Szukaj w Google`** / **`🔍 Search Update`**.
- **Dlaczego plik `.exe` waży tylko ~224 KB?** Aplikacja korzysta z **`.NET Framework 4.8`**, który jest już fabrycznie zainstalowany w każdym Windows 10 i Windows 11 — dzięki temu nie trzeba dołączać 70–200 MB bibliotek uruchomieniowych.

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
