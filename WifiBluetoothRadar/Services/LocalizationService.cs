using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace WifiBluetoothRadar.Services;

public sealed class LanguageOption
{
    public string Code { get; set; } = "en";
    public string Label { get; set; } = "EN";
    public string DisplayName { get; set; } = "English";
    public override string ToString() => $"{Label} — {DisplayName}";
}

public static class LocalizationService
{
    public static readonly List<LanguageOption> SupportedLanguages = new()
    {
        new() { Code = "en", Label = "EN", DisplayName = "English" },
        new() { Code = "pl", Label = "PL", DisplayName = "Polski" },
        new() { Code = "de", Label = "DE", DisplayName = "Deutsch" },
        new() { Code = "fr", Label = "FR", DisplayName = "Français" },
        new() { Code = "it", Label = "IT", DisplayName = "Italiano" },
        new() { Code = "es", Label = "ES", DisplayName = "Español" },
        new() { Code = "nl", Label = "NL", DisplayName = "Nederlands" },
        new() { Code = "pt", Label = "PT", DisplayName = "Português" },
        new() { Code = "cs", Label = "CS", DisplayName = "Čeština" },
        new() { Code = "uk", Label = "UK", DisplayName = "Українська" }
    };

    public static string CurrentCode { get; private set; } = DetectOsLanguageCode();
    public static event Action? LanguageChanged;

    static LocalizationService() => LoadExternalLanguageFiles();

    public static string DetectOsLanguageCode()
    {
        try
        {
            string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            if (SupportedLanguages.Any(l => l.Code == iso)) return iso;
        }
        catch { }
        return "en";
    }

    public static void SetLanguage(string code)
    {
        code = (code ?? "en").ToLowerInvariant();
        if (!SupportedLanguages.Any(l => l.Code == code)) code = "en";
        if (CurrentCode == code) return;
        CurrentCode = code;
        LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        if (Translations.TryGetValue(CurrentCode, out var dict) && dict.TryGetValue(key, out string? v)) return v;
        if (Translations["en"].TryGetValue(key, out string? en)) return en;
        return key;
    }

    public static void LoadExternalLanguageFiles()
    {
        try
        {
            string langDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lang");
            if (!Directory.Exists(langDir)) return;
            foreach (string file in Directory.GetFiles(langDir, "*.lang"))
            {
                string code = Path.GetFileNameWithoutExtension(file).Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(code)) continue;
                string displayName = code.ToUpperInvariant();
                if (!Translations.TryGetValue(code, out var dict))
                {
                    dict = new Dictionary<string, string>();
                    Translations[code] = dict;
                }
                foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    if (line.StartsWith("# Name:", StringComparison.OrdinalIgnoreCase)) { displayName = line.Substring(7).Trim(); continue; }
                    if (line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    dict[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                if (!SupportedLanguages.Any(l => l.Code == code))
                    SupportedLanguages.Add(new LanguageOption { Code = code, Label = code.ToUpperInvariant(), DisplayName = displayName });
            }
        }
        catch { }
    }

    private static readonly Dictionary<string, Dictionary<string, string>> Translations = new()
    {
        ["en"] = new()
        {
            ["TabWifi"] = "Wi-Fi Scanner", ["TabChannels"] = "Channel Radar", ["TabWalk"] = "Live Walk Test",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Wi-Fi Tools",
            ["ScanNow"] = "↻ Scan Now", ["Tray"] = "Tray", ["AuthorPrefix"] = "Author", ["Ready"] = "Ready",
            ["MarkSpot"] = "📍 Mark Spot", ["AutoSave"] = "Auto-save bt_history.csv", ["SearchLabel"] = "FILTER:"
        },
        ["pl"] = new()
        {
            ["TabWifi"] = "Skaner Wi-Fi", ["TabChannels"] = "Radar kanałów", ["TabWalk"] = "Test sygnału (live)",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Narzędzia Wi-Fi",
            ["ScanNow"] = "↻ Skanuj teraz", ["Tray"] = "Zasobnik", ["AuthorPrefix"] = "Autor", ["Ready"] = "Gotowy",
            ["MarkSpot"] = "📍 Zapisz punkt", ["AutoSave"] = "Autozapis bt_history.csv", ["SearchLabel"] = "FILTR:"
        },
        ["de"] = new()
        {
            ["TabWifi"] = "WLAN-Scanner", ["TabChannels"] = "Kanal-Radar", ["TabWalk"] = "Signal-Walktest",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "WLAN-Tools",
            ["ScanNow"] = "↻ Scannen", ["Tray"] = "Tray", ["AuthorPrefix"] = "Autor", ["Ready"] = "Bereit",
            ["MarkSpot"] = "📍 Punkt markieren", ["AutoSave"] = "Auto-Save bt_history.csv", ["SearchLabel"] = "FILTER:"
        },
        ["fr"] = new()
        {
            ["TabWifi"] = "Scanner Wi-Fi", ["TabChannels"] = "Radar Canaux", ["TabWalk"] = "Test Signal Live",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Outils Wi-Fi",
            ["ScanNow"] = "↻ Scanner", ["Tray"] = "Tray", ["AuthorPrefix"] = "Auteur", ["Ready"] = "Prêt",
            ["MarkSpot"] = "📍 Marquer", ["AutoSave"] = "Auto-save bt_history.csv", ["SearchLabel"] = "FILTRE :"
        },
        ["it"] = new()
        {
            ["TabWifi"] = "Scanner Wi-Fi", ["TabChannels"] = "Radar Canali", ["TabWalk"] = "Test Segnale Live",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Strumenti Wi-Fi",
            ["ScanNow"] = "↻ Scansiona", ["Tray"] = "Tray", ["AuthorPrefix"] = "Autore", ["Ready"] = "Pronto",
            ["MarkSpot"] = "📍 Segna punto", ["AutoSave"] = "Auto-save bt_history.csv", ["SearchLabel"] = "FILTRO:"
        },
        ["es"] = new()
        {
            ["TabWifi"] = "Escáner Wi-Fi", ["TabChannels"] = "Radar Canales", ["TabWalk"] = "Test Señal Vivo",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Herram. Wi-Fi",
            ["ScanNow"] = "↻ Escanear", ["Tray"] = "Bandeja", ["AuthorPrefix"] = "Autor", ["Ready"] = "Listo",
            ["MarkSpot"] = "📍 Marcar punto", ["AutoSave"] = "Auto-save bt_history.csv", ["SearchLabel"] = "FILTRO:"
        },
        ["nl"] = new()
        {
            ["TabWifi"] = "Wi-Fi Scanner", ["TabChannels"] = "Kanaal Radar", ["TabWalk"] = "Signaal Looptest",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Wi-Fi Tools",
            ["ScanNow"] = "↻ Scan", ["Tray"] = "Tray", ["AuthorPrefix"] = "Auteur", ["Ready"] = "Klaar",
            ["MarkSpot"] = "📍 Punt opslaan", ["AutoSave"] = "Auto-save bt_history.csv", ["SearchLabel"] = "FILTER:"
        },
        ["pt"] = new()
        {
            ["TabWifi"] = "Scanner Wi-Fi", ["TabChannels"] = "Radar Canais", ["TabWalk"] = "Teste Sinal Vivo",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Ferram. Wi-Fi",
            ["ScanNow"] = "↻ Verificar", ["Tray"] = "Bandeja", ["AuthorPrefix"] = "Autor", ["Ready"] = "Pronto",
            ["MarkSpot"] = "📍 Marcar ponto", ["AutoSave"] = "Auto-save bt_history.csv", ["SearchLabel"] = "FILTRO:"
        },
        ["cs"] = new()
        {
            ["TabWifi"] = "Wi-Fi Skener", ["TabChannels"] = "Radar kanálů", ["TabWalk"] = "Test signálu (live)",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Wi-Fi Nástroje",
            ["ScanNow"] = "↻ Skenovat", ["Tray"] = "Lišta", ["AuthorPrefix"] = "Autor", ["Ready"] = "Připraveno",
            ["MarkSpot"] = "📍 Uložit bod", ["AutoSave"] = "Auto-save bt_history.csv", ["SearchLabel"] = "FILTR:"
        },
        ["uk"] = new()
        {
            ["TabWifi"] = "Wi-Fi Сканер", ["TabChannels"] = "Радар каналів", ["TabWalk"] = "Тест сигналу",
            ["TabBluetooth"] = "Bluetooth Live", ["TabTools"] = "Wi-Fi Інструм.",
            ["ScanNow"] = "↻ Сканувати", ["Tray"] = "Трей", ["AuthorPrefix"] = "Автор", ["Ready"] = "Готово",
            ["MarkSpot"] = "📍 Зберегти точку", ["AutoSave"] = "Auto-save bt_history.csv", ["SearchLabel"] = "ФІЛЬТР:"
        }
    };
}
