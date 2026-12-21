> [🇬🇧 English](README.md) | 🇵🇱 **Polski**

# Wi-Fi & Bluetooth Radar (`WifiBluetoothRadar`)

> **[⬇ Pobierz WifiBluetoothRadar.exe (Portable, ~115 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/WifiBluetoothRadar.exe)** — **100% za darmo**, **Open Source (`GPL-3.0`)**, zero instalatora, działa na wbudowanym w Windows 10/11 **`.NET Framework 4.8`**.  
> 📘 **[Poradnik użytkownika (PL)](../docs/WifiBluetoothRadar-Guide.pl.md)** • **[User Guide (EN)](../docs/WifiBluetoothRadar-Guide.md)**

## Podgląd interfejsu

### Skaner Wi-Fi (`wlanapi.dll` + RSSI dBm + producent)
![Wi-Fi Scanner](screenshots/01-wifi-scanner.png)

### Radar kanałów i wykres zakłóceń (2,4 / 5 GHz)
![Channel Radar](screenshots/02-channel-radar.png)

### Test sygnału na żywo (chodzenie po mieszkaniu + punkty)
![Live Walk Test](screenshots/03-walk-test.png)

### Bluetooth Live i historia urządzeń (`bt_history.csv`)
![Bluetooth Live](screenshots/04-bluetooth-live.png)

### Narzędzia Wi-Fi, ping i zapisane profile
![Wi-Fi Tools](screenshots/05-wifi-tools.png)

### Podgląd trybu jasnego
![Channel Radar Light](screenshots/06-channel-radar-light.png)

## Funkcje
- **Natywny skaner Wi-Fi (`wlanapi.dll`)**: SSID, BSSID/MAC, siła sygnału %, rzeczywiste **RSSI (dBm)**, pasmo (2,4 / 5 / 6 GHz), kanał, standard (Wi-Fi 4/5/6/7), zabezpieczenia, nakładanie kanałów, producent (OUI), filtr pasma, odświeżanie na żywo, eksport CSV.
- **Radar kanałów**: płynne krzywe nakładania się sieci (2,4 i 5 GHz), ranking zaszumienia (0–100) oraz **rekomendacja najlepszego wolnego kanału**.
- **Test sygnału (Walk Test)**: duży licznik sygnału % / dBm, prędkość łącza Rx/Tx (Mbps), płynny wykres historii (0,5 s / 1 s / 2 s / 3 s) oraz **zapis punktów w pokojach** (`Zapisz punkt`).
- **Bluetooth Live**: skan Classic BT (`bthprops.cpl`) + BLE/PnP, nasłuch na żywo, **autozapis do `bt_history.csv`** (pierwsze wykrycie, ostatnie wykrycie, liczba wykryć), filtr, eksport CSV.
- **Narzędzia Wi-Fi**: szczegóły połączenia (IP/brama/DNS/karta), test pingu do bramy i `1.1.1.1`, zapisane profile Wi-Fi, szybkie skróty.
- **10 języków** (+ własne pliki `lang/*.lang`), motyw ciemny / jasny, ikona w zasobniku (tray) z podglądem sygnału Wi-Fi i liczby urządzeń BT.

## Budowanie (Portable)
```powershell
dotnet build WifiBluetoothRadar.csproj -c Release -o publish\ultra-portable
```

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
