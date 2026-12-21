using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SystemInspector.Services;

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
            ["SearchLabel"] = "SEARCH ANY COMPONENT:", ["CopyValue"] = "Copy Value", ["SearchGoogle"] = "🔍 Search Google",
            ["CopyAll"] = "Copy All", ["Rescan"] = "↻ Rescan", ["Bench"] = "⚡ Bench", ["Tray"] = "Tray",
            ["TabSummary"] = "Summary", ["TabAllSpecs"] = "All Specs (Search)", ["TabRamBoard"] = "RAM & Board",
            ["TabStorageGpu"] = "Storage & GPU", ["TabDrivers"] = "Drivers", ["TabProcesses"] = "Processes",
            ["TabNetwork"] = "Network", ["TabDiagnostics"] = "Diagnostics", ["TabTools"] = "Tools & Wi-Fi",
            ["CardComputer"] = "COMPUTER & IDENTITY", ["CardCpu"] = "PROCESSOR (CPU)", ["CardRam"] = "MEMORY (RAM)",
            ["CardBoard"] = "MOTHERBOARD / BIOS / CMOS", ["CardStorageGpu"] = "STORAGE & GRAPHICS", ["CardOs"] = "OS / SECURITY / BATTERY",
            ["AuthorPrefix"] = "Author", ["Ready"] = "Ready"
        },
        ["pl"] = new()
        {
            ["SearchLabel"] = "SZUKAJ KOMPONENTU:", ["CopyValue"] = "Kopiuj wartość", ["SearchGoogle"] = "🔍 Szukaj w Google",
            ["CopyAll"] = "Kopiuj wszystko", ["Rescan"] = "↻ Skanuj", ["Bench"] = "⚡ Test", ["Tray"] = "Zasobnik",
            ["TabSummary"] = "Podsumowanie", ["TabAllSpecs"] = "Wszystkie (Szukaj)", ["TabRamBoard"] = "RAM i płyta",
            ["TabStorageGpu"] = "Dyski i GPU", ["TabDrivers"] = "Sterowniki", ["TabProcesses"] = "Procesy",
            ["TabNetwork"] = "Sieć i porty", ["TabDiagnostics"] = "Diagnostyka", ["TabTools"] = "Narzędzia i Wi-Fi",
            ["CardComputer"] = "KOMPUTER I IDENTYFIKACJA", ["CardCpu"] = "PROCESOR (CPU)", ["CardRam"] = "PAMIĘĆ (RAM)",
            ["CardBoard"] = "PŁYTA GŁÓWNA / BIOS / CMOS", ["CardStorageGpu"] = "DYSKI I GRAFIKA", ["CardOs"] = "SYSTEM / BEZPIECZEŃSTWO / BATERIA",
            ["AuthorPrefix"] = "Autor", ["Ready"] = "Gotowy"
        },
        ["de"] = new()
        {
            ["SearchLabel"] = "KOMPONENTE SUCHEN:", ["CopyValue"] = "Wert kop.", ["SearchGoogle"] = "🔍 Google",
            ["CopyAll"] = "Alles kop.", ["Rescan"] = "↻ Scannen", ["Bench"] = "⚡ Bench", ["Tray"] = "Tray",
            ["TabSummary"] = "Übersicht", ["TabAllSpecs"] = "Alle Daten", ["TabRamBoard"] = "RAM & Board",
            ["TabStorageGpu"] = "Speicher & GPU", ["TabDrivers"] = "Treiber", ["TabProcesses"] = "Prozesse",
            ["TabNetwork"] = "Netzwerk", ["TabDiagnostics"] = "Diagnose", ["TabTools"] = "Tools & WLAN",
            ["CardComputer"] = "COMPUTER & IDENTITÄT", ["CardCpu"] = "PROZESSOR (CPU)", ["CardRam"] = "ARBEITSSPEICHER (RAM)",
            ["CardBoard"] = "MAINBOARD / BIOS / CMOS", ["CardStorageGpu"] = "SPEICHER & GRAFIK", ["CardOs"] = "OS / SICHERHEIT / AKKU",
            ["AuthorPrefix"] = "Autor", ["Ready"] = "Bereit"
        },
        ["fr"] = new()
        {
            ["SearchLabel"] = "RECHERCHER UN COMPOSANT :", ["CopyValue"] = "Copier", ["SearchGoogle"] = "🔍 Google",
            ["CopyAll"] = "Tout copier", ["Rescan"] = "↻ Scanner", ["Bench"] = "⚡ Bench", ["Tray"] = "Tray",
            ["TabSummary"] = "Résumé", ["TabAllSpecs"] = "Tout voir", ["TabRamBoard"] = "RAM & Carte",
            ["TabStorageGpu"] = "Stockage & GPU", ["TabDrivers"] = "Pilotes", ["TabProcesses"] = "Processus",
            ["TabNetwork"] = "Réseau", ["TabDiagnostics"] = "Diagnostic", ["TabTools"] = "Outils & Wi-Fi",
            ["CardComputer"] = "ORDINATEUR & IDENTITÉ", ["CardCpu"] = "PROCESSEUR (CPU)", ["CardRam"] = "MÉMOIRE (RAM)",
            ["CardBoard"] = "CARTE MÈRE / BIOS / CMOS", ["CardStorageGpu"] = "STOCKAGE & GRAPHIQUE", ["CardOs"] = "OS / SÉCURITÉ / BATTERIE",
            ["AuthorPrefix"] = "Auteur", ["Ready"] = "Prêt"
        },
        ["it"] = new()
        {
            ["SearchLabel"] = "CERCA COMPONENTE:", ["CopyValue"] = "Copia", ["SearchGoogle"] = "🔍 Google",
            ["CopyAll"] = "Copia tutto", ["Rescan"] = "↻ Scansiona", ["Bench"] = "⚡ Bench", ["Tray"] = "Tray",
            ["TabSummary"] = "Riepilogo", ["TabAllSpecs"] = "Tutte le spec.", ["TabRamBoard"] = "RAM & Scheda",
            ["TabStorageGpu"] = "Dischi & GPU", ["TabDrivers"] = "Driver", ["TabProcesses"] = "Processi",
            ["TabNetwork"] = "Rete", ["TabDiagnostics"] = "Diagnostica", ["TabTools"] = "Strumenti & Wi-Fi",
            ["CardComputer"] = "COMPUTER & IDENTITÀ", ["CardCpu"] = "PROCESSORE (CPU)", ["CardRam"] = "MEMORIA (RAM)",
            ["CardBoard"] = "SCHEDA MADRE / BIOS / CMOS", ["CardStorageGpu"] = "ARCHIVIAZIONE & GPU", ["CardOs"] = "OS / SICUREZZA / BATTERIA",
            ["AuthorPrefix"] = "Autore", ["Ready"] = "Pronto"
        },
        ["es"] = new()
        {
            ["SearchLabel"] = "BUSCAR COMPONENTE:", ["CopyValue"] = "Copiar", ["SearchGoogle"] = "🔍 Google",
            ["CopyAll"] = "Copiar todo", ["Rescan"] = "↻ Escanear", ["Bench"] = "⚡ Bench", ["Tray"] = "Bandeja",
            ["TabSummary"] = "Resumen", ["TabAllSpecs"] = "Todo", ["TabRamBoard"] = "RAM y Placa",
            ["TabStorageGpu"] = "Discos y GPU", ["TabDrivers"] = "Controladores", ["TabProcesses"] = "Procesos",
            ["TabNetwork"] = "Red", ["TabDiagnostics"] = "Diagnóstico", ["TabTools"] = "Herram. & Wi-Fi",
            ["CardComputer"] = "EQUIPO E IDENTIDAD", ["CardCpu"] = "PROCESADOR (CPU)", ["CardRam"] = "MEMORIA (RAM)",
            ["CardBoard"] = "PLACA BASE / BIOS / CMOS", ["CardStorageGpu"] = "ALMACENAMIENTO Y GPU", ["CardOs"] = "SO / SEGURIDAD / BATERÍA",
            ["AuthorPrefix"] = "Autor", ["Ready"] = "Listo"
        },
        ["nl"] = new()
        {
            ["SearchLabel"] = "ZOEK ONDERDEEL:", ["CopyValue"] = "Kopieer", ["SearchGoogle"] = "🔍 Google",
            ["CopyAll"] = "Alles kop.", ["Rescan"] = "↻ Scan", ["Bench"] = "⚡ Bench", ["Tray"] = "Tray",
            ["TabSummary"] = "Overzicht", ["TabAllSpecs"] = "Alle specs", ["TabRamBoard"] = "RAM & Bord",
            ["TabStorageGpu"] = "Opslag & GPU", ["TabDrivers"] = "Drivers", ["TabProcesses"] = "Processen",
            ["TabNetwork"] = "Netwerk", ["TabDiagnostics"] = "Diagnose", ["TabTools"] = "Tools & Wi-Fi",
            ["AuthorPrefix"] = "Auteur", ["Ready"] = "Klaar"
        },
        ["pt"] = new()
        {
            ["SearchLabel"] = "PESQUISAR COMPONENTE:", ["CopyValue"] = "Copiar", ["SearchGoogle"] = "🔍 Google",
            ["CopyAll"] = "Copiar tudo", ["Rescan"] = "↻ Verificar", ["Bench"] = "⚡ Bench", ["Tray"] = "Bandeja",
            ["TabSummary"] = "Resumo", ["TabAllSpecs"] = "Tudo", ["TabRamBoard"] = "RAM & Placa",
            ["TabStorageGpu"] = "Discos & GPU", ["TabDrivers"] = "Drivers", ["TabProcesses"] = "Processos",
            ["TabNetwork"] = "Rede", ["TabDiagnostics"] = "Diagnóstico", ["TabTools"] = "Ferram. & Wi-Fi",
            ["AuthorPrefix"] = "Autor", ["Ready"] = "Pronto"
        },
        ["cs"] = new()
        {
            ["SearchLabel"] = "HLEDAT KOMPONENTU:", ["CopyValue"] = "Kopírovat", ["SearchGoogle"] = "🔍 Google",
            ["CopyAll"] = "Kopírovat vše", ["Rescan"] = "↻ Skenovat", ["Bench"] = "⚡ Bench", ["Tray"] = "Lišta",
            ["TabSummary"] = "Přehled", ["TabAllSpecs"] = "Všechny údaje", ["TabRamBoard"] = "RAM & Deska",
            ["TabStorageGpu"] = "Disky & GPU", ["TabDrivers"] = "Ovladače", ["TabProcesses"] = "Procesy",
            ["TabNetwork"] = "Síť & Porty", ["TabDiagnostics"] = "Diagnostika", ["TabTools"] = "Nástroje & Wi-Fi",
            ["AuthorPrefix"] = "Autor", ["Ready"] = "Připraveno"
        },
        ["uk"] = new()
        {
            ["SearchLabel"] = "ПОШУК КОМПОНЕНТА:", ["CopyValue"] = "Копіювати", ["SearchGoogle"] = "🔍 Google",
            ["CopyAll"] = "Копіювати все", ["Rescan"] = "↻ Сканувати", ["Bench"] = "⚡ Тест", ["Tray"] = "Трей",
            ["TabSummary"] = "Огляд", ["TabAllSpecs"] = "Усі параметри", ["TabRamBoard"] = "RAM & Плата",
            ["TabStorageGpu"] = "Диски & GPU", ["TabDrivers"] = "Драйвери", ["TabProcesses"] = "Процеси",
            ["TabNetwork"] = "Мережа", ["TabDiagnostics"] = "Діагностика", ["TabTools"] = "Інструм. & Wi-Fi",
            ["AuthorPrefix"] = "Автор", ["Ready"] = "Готово"
        }
    };
}
