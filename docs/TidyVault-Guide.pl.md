> [🇬🇧 English](TidyVault-Guide.md) | 🇵🇱 **Polski**

# TidyVault — Pełna instrukcja obsługi

> **[⬇ Pobierz TidyVault.exe (Portable, ~236 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)**  
> **100% za darmo** • **Open Source (`GPL-3.0`)** • **Portable (bez instalacji)** • **Windows 10/11 (wbudowany `.NET Framework 4.8`)**

![TidyVault — animowany podgląd](../TidyVault/screenshots/preview.gif)

---

## Spis treści

1. [Pierwsze uruchomienie i szybki start](#1-pierwsze-uruchomienie-i-szybki-start)
2. [Zakładka 1: Czyszczenie (Deep Cleaner)](#2-zakładka-1-czyszczenie-deep-cleaner)
3. [Zakładka 2: Duplikaty (w tym skan Wszędzie)](#3-zakładka-2-duplikaty-w-tym-skan-wszędzie)
4. [Zakładka 3: Porządkowanie i inteligentne nazwy](#4-zakładka-3-porządkowanie-i-inteligentne-nazwy)
5. [Zakładka 4: Backup i przywracanie (w tym AES-256)](#5-zakładka-4-backup-i-przywracanie-w-tym-aes-256)
6. [Zakładka 5: Aplikacje i miejsce (Migracja, AppData i Niszczarka)](#6-zakładka-5-aplikacje-i-miejsce-migracja-appdata-i-niszczarka)
7. [Szybki podgląd jak w macOS (`Spacja`) i inspektor folderów](#7-szybki-podgląd-jak-w-macos-spacja-i-inspektor-folderów)
8. [Menu pod prawym przyciskiem myszy](#8-menu-pod-prawym-przyciskiem-myszy)
9. [Skróty klawiaturowe i Przeciągnij-i-Upuść](#9-skróty-klawiaturowe-i-przeciągnij-i-upuść)
10. [Języki, motywy i pamięć okna](#10-języki-motywy-i-pamięć-okna)
11. [Zasady bezpieczeństwa i najczęstsze pytania](#11-zasady-bezpieczeństwa-i-najczęstsze-pytania)

---

## 1. Pierwsze uruchomienie i szybki start

1. Pobierz **[TidyVault.exe](https://github.com/MarGib/Windows_app/raw/main/releases/TidyVault.exe)** (~236 KB).
2. Kliknij dwukrotnie — **zero instalacji**. Możesz trzymać go na pendrivie i uruchamiać na dowolnym komputerze z Windows 10/11.
3. Program automatycznie wykrywa język systemu (10 wbudowanych języków) i skanuje bezpieczne kategorie plików tymczasowych.
4. Na górnym pasku masz:
   - **Wybór języka (`🌐`)** — błyskawiczne przełączanie między 10 językami (+ własne pliki `.lang`).
   - **Motyw (`◐` / `☾`)** — tryb **ciemny** lub **jasny**.
   - **Zasobnik** — minimalizacja do ikony obok zegara.
   - **Skanuj system (`F5`)** — ponowne skanowanie kategorii.
   - **Wyczyść zaznaczone** — bezpieczne czyszczenie po potwierdzeniu.

> **Wskazówka:** Naciśnij **`Esc`** lub kliknij **`⏹ Anuluj`** na pasku postępu, aby w każdej chwili przerwać długie skanowanie.

---

## 2. Zakładka 1: Czyszczenie (Deep Cleaner)

![Czyszczenie](../TidyVault/screenshots/01-cleaner.png)

Wyszukuje zbędne pliki w Windows, przeglądarkach i narzędziach deweloperskich:

- **Pasek udziału kategorii** nad tabelą pokazuje na pierwszy rzut oka, co zajmuje najwięcej miejsca (najedź myszą, aby zobaczyć MB i %).
- **Kolorowe pigułki ryzyka:**
  - 🟢 **Bezpieczny** — domyślnie zaznaczone kesze i pliki tymczasowe (hasła, ciasteczka i zakładki **nigdy** nie są usuwane).
  - 🟡 **Ostrożnie** — np. Kosz (trwałe usunięcie) lub Prefetch. Wymaga świadomego zaznaczenia.
  - 🟣 **Admin** — np. cache Windows Update lub `Windows.old`. Wymaga uprawnień administratora.
- **Mini-paski w kolumnie `Rozmiar`** od razu wskazują największe pozycje.
- **Przyciski:**
  - **Bezpieczne** / **Zaznacz wszystko** / **Odznacz** — szybki wybór.
  - **📦 Instalatory >30d** — wyszukuje stare instalatory `.exe` / `.msi` w folderze `Pobrane` (starsze niż 30 dni) i przenosi je bezpiecznie do Kosza.
  - **Czyszczenie DISM** — uruchamia wbudowane polecenie `DISM /StartComponentCleanup` (jako Administrator), usuwając przestarzałe składniki aktualizacji.

---

## 3. Zakładka 2: Duplikaty (w tym skan Wszędzie)

![Duplikaty](../TidyVault/screenshots/02-duplicates.png)

Wykorzystuje szybki 3-etapowy algorytm: **Rozmiar → Hash 4 KB → Pełny SHA-256**.

- **↻ Szukaj duplikatów** — skanuje wskazany folder (`FOLDER:` lub **📂 Wybierz**).
- **🌍 Wszędzie** — skanuje **wszystkie lokalne dyski stałe (`C:\`, `D:\`, `E:\` itd.)** naraz! Dla bezpieczeństwa i szybkości automatycznie pomija katalogi systemowe i robocze (`Windows`, `Program Files`, `Program Files (x86)`, `ProgramData`, `AppData`, `$Recycle.Bin`, `System Volume Information`, `Recovery`, `Windows.old`, `WinSxS`, `node_modules`, `.git`).
- **🖼 Podobne zdjęcia** — perceptual hash (`dHash`) znajduje zmniejszone lub ponownie skompresowane kopie zdjęć.
- **Automatyczna ochrona oryginału:** w każdej grupie **najnowsza kopia** dostaje pigułkę 🟢 **Zachowaj (najnowszy)** i jest odznaczona, a kopie nadmiarowe dostają 🟠 **Duplikat**.
- **Filtrowanie na żywo (`Ctrl+F`)** — wpisz fragment nazwy pliku lub ścieżki.
- **Akcje:**
  - **👁 Podgląd (`Spacja`)** — otwiera szybki podgląd Quick Look (zdjęcia, PDF, tekst).
  - **🛡 Kwarantanna** — bezpiecznie przenosi wybrane duplikaty do folderu kwarantanny (**↶ Przywróć kw.** cofa ostatnią partię).
  - **🗑 Przenieś do Kosza (`Delete`)** — odwracalne usuwanie.

---

## 4. Zakładka 3: Porządkowanie i inteligentne nazwy

![Porządkowanie](../TidyVault/screenshots/03-organizer.png)

Porządkuje zabałaganione foldery (`Pulpit`, `Pobrane`, `Dokumenty`) z **pełnym podglądem zanim cokolwiek przeniesie**.

- **Szybkie przyciski:** `Pulpit`, `Pobrane`, `Dokumenty` lub **📂** dla dowolnego katalogu.
- **↻ Podgląd planu** — pokazuje plan podziału na podfoldery: `Documents`, `Images`, `Audio`, `Video`, `Archives`, `Installers`, `Code_Data`.
- **📅 Rok/Miesiąc** — układa zdjęcia w katalogach `Rok/Rok-Miesiąc/` według prawdziwej daty wykonania EXIF.
- **✓ Uporządkuj foldery** — przenosi zaznaczone pliki i zapisuje **dziennik cofania** (powiadomienie Toast ma przycisk **Cofnij**).
- **↶ Cofnij** — przywraca pliki na ich pierwotne miejsca.
- **Inteligentna zmiana nazw:** rozpoznaje ogólne nazwy (`image1`, `scan1`, `document1`, `untitled` itp.) i zagląda do środka:
  - `TXT / MD / HTML` (pierwszy nagłówek lub linia),
  - `DOCX / XLSX / PPTX` (tytuł / pierwsze słowa dokumentu),
  - `PDF` (metadane `/Title` oraz słowa kluczowe faktura/umowa/paragon),
  - `JPG / PNG` (data wykonania EXIF).
  - Każdą proponowaną nazwę możesz poprawić ręcznie w tabeli lub przez prawy klik → *Edytuj proponowaną nazwę...*.
- **🔢 Masowe** — generuje serię nazw wg wzorca (`YYYY-MM-DD_Folder_001.ext`).
- **🖼 Zmniejsz** — tworzy lżejsze kopie JPEG w podfolderze `Shrunk_Images/` (**nigdy** nie nadpisuje oryginałów).

---

## 5. Zakładka 4: Backup i przywracanie (w tym AES-256)

![Backup i przywracanie](../TidyVault/screenshots/04-backup-vault.png)

Tworzy przenośne kopie zapasowe na dysk zewnętrzny, udział sieciowy lub **OneDrive** — idealne przed reinstalacją lub zmianą komputera.

- **Wybór folderów i konfiguracji:** foldery użytkownika (`Desktop`, `Documents`, `Pictures`, `Downloads`, `Music`, `Videos`) + automatycznie wykrywane konfiguracje programów (Git, SSH, VS Code itp.). Przycisk **➕ Dodaj folder** pozwala dodać dowolny katalog z dowolnego dysku.
- **↻ Oblicz rozmiary** — liczy rozmiary na żądanie (nie spowalnia uruchamiania aplikacji).
- **Opcje:**
  - **Zakładki przeglądarek** — Chrome, Edge, Brave (`JSON`).
  - **Przyrostowo** — pomija niezmienione pliki, znacznie przyspieszając kolejne kopie.
  - **Wyklucz śmieci** — pomija `node_modules`, `bin`, `obj`, `.git`, `*.tmp`.
- **Akcje:**
  - **💾 Uruchom backup** — zapisuje kopię z plikiem `manifest.csv`.
  - **🗜 Zapisz ZIP** — pakuje backup do archiwum `.zip`.
  - **🔐 AES-256 / 🔓 Odszyfruj** — szyfruje dowolny plik `.zip` hasłem (`.tvenc`, strumieniowe szyfrowanie AES-256) i pozwala go później odszyfrować.
  - **⚙ Ustawienia** — eksportuje ustawienia użytkownika Windows (`PATH`, tapeta, motyw jasny/ciemny).
  - **✓ Weryfikuj** — sprawdza integralność kopii na podstawie `manifest.csv`.
  - **📄 Raport HTML** — generuje czytelną listę kontrolną migracji (foldery + lista programów).
  - **↻ Przywróć backup** — przywraca kopię na świeżym Windowsie bez nadpisywania nowszych plików.

---

## 6. Zakładka 5: Aplikacje i miejsce (Migracja, AppData i Niszczarka)

![Aplikacje i miejsce](../TidyVault/screenshots/06-apps-space.png)

### Zainstalowane aplikacje (górna tabela)
- **↻ Skanuj aplikacje** — pobiera listę programów z rejestru Windows (`HKLM x64`, `HKLM x86`, `User`).
- **Filtr na żywo (`Ctrl+F`)** — szukaj po nazwie lub wydawcy.
- **Lista CSV** — eksportuje pełną listę do `.csv`.
- **💾 Eksport Winget / 📥 Import Winget** — pozwala przenieść i automatycznie doinstalować programy na nowym komputerze przez `winget`.

### Największe pliki i pozostałości (dolna tabela)
- **📂 Wybierz dysk/folder** i **↻ Szukaj Top 50** — znajduje 50 największych plików (`≥ 1 MB`) z paskami udziału i kolorowymi pigułkami wieku.
- **📁 Top Foldery** — znajduje 20 najcięższych podfolderów.
- **🧩 Resztki AppData** — wykrywa pozostałości w `AppData\Roaming` po odinstalowanych programach.
- **Pasek porady bezpieczeństwa** pod tabelą pokazuje **wiek danych** i podpowiada: stara pozostałość (🟢), do sprawdzenia (🟡) lub niedawno używany (⚠).
- **👁 Zawartość (`Spacja` lub dwuklik)** — otwiera **inspektor folderu** z liczbą plików, podziałem na rozszerzenia i listą 30 największych plików w środku.
- **🗑 Do Kosza (`Delete`)** — bezpiecznie przenosi do Kosza pliki **i całe foldery**.
- **🔍 Co to jest?** — wyszukuje w Google informacje o wybranym folderze/programie.
- **Menu `⋯ Więcej`:**
  - **🧹 Usuń puste foldery**
  - **🔗 Usuń uszkodzone skróty `.lnk`**
  - **🛡 Przenieś zaznaczony do Kwarantanny**
  - **🔥 Niszczarka** — trwałe, nieodwracalne nadpisanie pliku (CSPRNG + zera).

---

## 7. Szybki podgląd jak w macOS (`Spacja`) i inspektor folderów

Zaznacz dowolny plik i naciśnij **`Spację`**:
- **Zdjęcia** (`.jpg`, `.png`, `.bmp`, `.gif`, `.tif`, `.ico`) — podgląd z rozdzielczością (`px`) i rozmiarem.
- **PDF** (`.pdf`) — wbudowany podgląd PDF (z przyciskiem otwarcia w zewnętrznej aplikacji).
- **Pliki tekstowe i kod** (`.txt`, `.md`, `.csv`, `.json`, `.xml`, `.log`, `.ini`, `.cs`, `.py`, `.js`, `.html`, `.css`, `.bat`, `.ps1`) — szybki podgląd czcionką `Consolas`.
- **Foldery** (w `Aplikacje i miejsce`) — liczba plików, typy danych i Top 30 plików w środku.
- Ponowne naciśnięcie **`Spacji`** lub **`Esc`** natychmiast zamyka podgląd!

---

## 8. Menu pod prawym przyciskiem myszy

Każda z 7 tabel ma własne, dopasowane do motywu menu kontekstowe:

| Tabela | Akcje pod prawym przyciskiem |
|---|---|
| **Czyszczenie** | Zaznacz/Odznacz, Wyczyść tylko tę kategorię, Otwórz folder kategorii, Kopiuj opis |
| **Duplikaty** | Podgląd (`Spacja`), Otwórz folder, Zaznacz wszystkie kopie w grupie, Kopiuj ścieżkę, Kwarantanna, Do Kosza |
| **Porządkowanie** | Podgląd (`Spacja`), Otwórz folder źródłowy, Pomiń/Dołącz, Kopiuj ścieżkę |
| **Zmiana nazw** | Podgląd (`Spacja`), Edytuj proponowaną nazwę..., Otwórz folder, Pomiń/Dołącz |
| **Backup** | Otwórz folder, Oblicz rozmiar tylko tego folderu, Kopiuj ścieżkę, Usuń z listy |
| **Aplikacje** | Otwórz lokalizację instalacji, Szukaj w Google, Kopiuj nazwę i wersję, Odinstaluj |
| **Największe pliki / AppData** | Podejrzyj zawartość (`Spacja`), Otwórz w Eksploratorze, Co to jest? (Google), Kopiuj ścieżkę, Kwarantanna, Do Kosza, Niszczarka |

---

## 9. Skróty klawiaturowe i Przeciągnij-i-Upuść

| Skrót | Działanie |
|---|---|
| **`F5`** | Skanuj / odśwież aktywną zakładkę |
| **`Ctrl + F`** | Fokus na pole filtrowania |
| **`Ctrl + 1` … `Ctrl + 5`** | Szybkie przełączanie zakładek |
| **`Spacja`** | Quick Look (podgląd plików/folderów) lub zaznaczenie w Czyszczeniu |
| **`Delete`** | Przenieś zaznaczony element do Kosza |
| **`Esc`** | Anuluj skan / zamknij podgląd / ukryj powiadomienie |

**Przeciągnij i upuść (`Drag & Drop`):** upuść dowolny folder lub plik na okno TidyVault:
- na **Duplikaty** → od razu skanuje duplikaty w tym folderze,
- na **Porządkowanie** → tworzy podgląd segregacji i zmiany nazw,
- na **Backup** → dodaje folder do listy kopii zapasowej,
- na innej zakładce → przechodzi do *Aplikacje i miejsce* i szuka Top 50.

---

## 10. Języki, motywy i pamięć okna

- **10 wbudowanych języków:** Polski, English, Deutsch, Français, Italiano, Español, Nederlands, Português, Čeština, Українська.
- **Własne tłumaczenia:** wrzuć plik `*.lang` do katalogu `lang/` obok `TidyVault.exe` (zobacz [instrukcję tłumaczeń](../BatteryHealthMonitor/lang/README.md)).
- **Motyw ciemny / jasny:** pełna zmiana palety również dla menu kontekstowych, pigułek i mini-pasków.
  ![TidyVault — motyw jasny](../TidyVault/screenshots/05-cleaner-light.png)
- **Pamięć okna:** motyw, rozmiar, maksymalizacja i ostatnia zakładka zapisywane są w `%LOCALAPPDATA%\TidyVault\settings.ini`.

---

## 11. Zasady bezpieczeństwa i najczęstsze pytania

- **Czy Czyszczenie usuwa moje hasła lub zakładki z przeglądarek?**  
  Nie. Czyści wyłącznie foldery pamięci podręcznej (`Cache`, `Code Cache`, `GPUCache`, Firefox `cache2`).
- **Czy mogę odzyskać usunięte duplikaty albo pozostałości AppData?**  
  Tak — **Przenieś do Kosza** i **Kwarantanna** są w pełni odwracalne. Trwałe są wyłącznie **Niszczarka** i **Opróżnij Kosz**.
- **Czy mogę nosić TidyVault na pendrivie?**  
  Tak — to jeden samodzielny plik `~236 KB`, nie wymaga instalacji ani nie zostawia śmieci.

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com) • Licencja: [GPL-3.0](../LICENSE)
