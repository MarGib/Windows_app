> [🇬🇧 English](WifiBluetoothRadar-Guide.md) | 🇵🇱 **Polski**

# Wi-Fi & Bluetooth Radar — Poradnik użytkownika

> **[⬇ Pobierz WifiBluetoothRadar.exe (~115 KB, Portable)](https://github.com/MarGib/Windows_app/raw/main/releases/WifiBluetoothRadar.exe)** — **100% za darmo**, **Open Source (`GPL-3.0`)**, działa na wbudowanym w Windows 10/11 **`.NET Framework 4.8`**.

## Po co jest ta aplikacja?
- **Mikroskopijny rozmiar (~115 KB)** — jeden plik `.exe`, uruchamia się błyskawicznie nawet z pendrive’a.
- **Natywne API Windows (`wlanapi.dll` i `bthprops.cpl`)** — rzeczywiste wartości RSSI (dBm), prędkość łącza Rx/Tx i skan Bluetooth bez dodatkowych sterowników.
- **Test sygnału w mieszkaniu** — chodząc z laptopem widzisz na żywo siłę sygnału i spadki prędkości w każdym pokoju.
- **Automatyczne logowanie Bluetooth** — każde wykryte urządzenie zapisuje się z czasem w `bt_history.csv`.

## Opis wszystkich 5 zakładek
1. **Skaner Wi-Fi** — wszystkie sieci w zasięgu: `Signal %`, `RSSI (dBm)`, `Band`, `Ch`, `Overlap`, `Radio` (Wi-Fi 4/5/6/7), `Security`, `Vendor` (producent z MAC) i `BSSID`. Filtr tekstowy, filtr pasma (`All Bands` / `2.4 GHz` / `5 GHz` / `6 GHz`), `● Live`, `Copy BSSID`, `CSV` oraz `🔍 Vendor`.
2. **Radar kanałów** — rekomendacja **najlepszego wolnego kanału dla 2,4 GHz i 5 GHz**, płynny **wykres nakładania się sieci** oraz ranking zaszumienia (`0–100`) pokazujący kto kogo zakłóca.
3. **Test sygnału (live)** — duży miernik **`%` / `dBm`**, prędkość łącza **`Rx / Tx Mbps`**, płynny wykres historii (interwał `0.5 s` / `1.0 s` / `2.0 s` / `3.0 s`) oraz **zapis punktów w pokojach** (`📍 Zapisz punkt`).
4. **Bluetooth Live** — nasłuch na żywo łączący Classic Bluetooth (`bthprops.cpl`) i urządzenia BLE/PnP. Śledzi `First Seen`, `Last Seen` i `Seen #`, posiada **autozapis `bt_history.csv`**, filtr, `Export CSV` i `Clear Log`.
5. **Narzędzia Wi-Fi** — szczegóły aktywnego połączenia (SSID, BSSID, IP, brama, DNS, karta), **test pingu do bramy i `1.1.1.1`**, lista **zapisanych profili Wi-Fi**, `Open Log Folder`, `Flush DNS` i skróty do ustawień sieci / Bluetooth.

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
