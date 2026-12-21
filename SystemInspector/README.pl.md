> [🇬🇧 English](README.md) | 🇵🇱 **Polski**

# System Inspector (SystemInspector)

> **[⬇ Pobierz SystemInspector.exe (Portable, ~224 KB)](https://github.com/MarGib/Windows_app/raw/main/releases/SystemInspector.exe)** — działa od razu na **Windows 10 i Windows 11** dzięki fabrycznie wbudowanemu **`.NET Framework 4.8`**. Zero instalatora, bez powolnego WMI — pełny skan **ponad 170 parametrów sprzętu i sterowników w ~150 ms**.  
> 📘 **[Pełna instrukcja obsługi (opis każdej funkcji)](../docs/SystemInspector-Guide.pl.md)**

## Podgląd interfejsu

### Podsumowanie
![Summary](screenshots/01-summary.png)

### Wszystkie parametry (wyszukiwarka na żywo)
![All Specs](screenshots/02-all-specs.png)

### RAM i płyta główna (SMBIOS Type 17)
![RAM & Board](screenshots/03-ram-board.png)

### Sterowniki (+ Otwórz folder)
![Drivers](screenshots/04-drivers.png)

### Menedżer procesów (CPU%, IO KB/s, Parent PID, End Tree, priorytety)
![Processes](screenshots/06-processes.png)

### Diagnostyka (zdrowie dysków, test pamięci RAM, test prędkości sieci)
![Diagnostics](screenshots/08-diagnostics.png)

### Karty sieciowe i otwarte porty TCP
![Network & Ports](screenshots/07-network-ports.png)

### Narzędzia serwisowe (styl PowerToys), naprawa Admin, Clean Temp & Wi-Fi
![Tools & Wi-Fi](screenshots/05-tools-wifi.png)

## Co zbiera (pierwszy draft v0.1)
- **Komputer i system**: producent, dokładny model, seria/rodzina, SKU, numer seryjny, UUID, typ obudowy, Windows/build, data instalacji, uptime, Secure Boot, TPM.
- **BIOS / UEFI / bateria CMOS**: producent, wersja, data wydania, wersja EC Firmware, SMBIOS oraz sondy napięcia (z jasną informacją, gdy OEM ACPI nie udostępnia napięcia baterii CMOS).
- **CPU**: model, gniazdo, rdzenie / wątki, taktowanie bazowe i maksymalne, pamięć cache L1/L2/L3.
- **Płyta główna**: producent, model, wersja, numer seryjny, sloty rozszerzeń (PCIe / M.2).
- **RAM (każda kość osobno)**: slot, pojemność, typ (DDR3/DDR4/DDR5/LPDDR4/LPDDR5), taktowanie, **producent**, **Part Number**, **numer seryjny**, napięcie.
- **Dyski i grafika**: dyski fizyczne (NVMe/SATA/USB), partycje (rozmiar/wolne/FS), karty graficzne (sterownik/VRAM), monitory.
- **Sieć, audio i bateria**: karty sieciowe, MAC, prędkość, IP/GW/DNS, urządzenia audio, zdrowie/zużycie/pojemność baterii.
- **Błyskawiczna wyszukiwarka globalna**: filtrowanie po dowolnym komponencie lub numerze seryjnym + **Kopiuj wartość**, **Szukaj w Google**, eksport **TXT / CSV**.
- **Motyw Ciemny / Jasny**, manifest HiDPI `PerMonitorV2`, automatyczne dopasowanie okna.

## Budowanie (Portable)

```powershell
dotnet build SystemInspector.csproj -c Release -o publish\ultra-portable
```

---
**Autor:** Mariusz Gibki (MarGib) • [GitHub](https://github.com/MarGib/Windows_app) • [Blog: margib.blogspot.com](https://margib.blogspot.com)
