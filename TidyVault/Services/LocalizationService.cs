using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TidyVault.Services;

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
                if (!Translations.TryGetValue(code, out var dict)) { dict = new Dictionary<string, string>(); Translations[code] = dict; }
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
            ["TabCleaner"] = "Deep Cleaner", ["TabDupes"] = "Duplicates", ["TabOrganizer"] = "Smart Organizer", ["TabBackup"] = "Backup & Restore",
            ["ScanJunk"] = "↻ Scan System", ["CleanNow"] = "🧹 Clean Selected", ["AuthorPrefix"] = "Author", ["Ready"] = "Ready"
        },
        ["pl"] = new()
        {
            ["TabCleaner"] = "Czyszczenie", ["TabDupes"] = "Duplikaty", ["TabOrganizer"] = "Porządkowanie", ["TabBackup"] = "Backup i przywracanie",
            ["ScanJunk"] = "↻ Skanuj system", ["CleanNow"] = "🧹 Wyczyść zaznaczone", ["AuthorPrefix"] = "Autor", ["Ready"] = "Gotowy"
        },
        ["de"] = new()
        {
            ["TabCleaner"] = "Bereinigung", ["TabDupes"] = "Duplikate", ["TabOrganizer"] = "Ordnung", ["TabBackup"] = "Backup & Restore",
            ["ScanJunk"] = "↻ Scannen", ["CleanNow"] = "🧹 Bereinigen", ["AuthorPrefix"] = "Autor", ["Ready"] = "Bereit"
        },
        ["fr"] = new()
        {
            ["TabCleaner"] = "Nettoyage", ["TabDupes"] = "Doublons", ["TabOrganizer"] = "Organisation", ["TabBackup"] = "Sauvegarde",
            ["ScanJunk"] = "↻ Scanner", ["CleanNow"] = "🧹 Nettoyer", ["AuthorPrefix"] = "Auteur", ["Ready"] = "Prêt"
        },
        ["it"] = new()
        {
            ["TabCleaner"] = "Pulizia", ["TabDupes"] = "Duplicati", ["TabOrganizer"] = "Ordina file", ["TabBackup"] = "Backup & Ripristino",
            ["ScanJunk"] = "↻ Scansiona", ["CleanNow"] = "🧹 Pulisci", ["AuthorPrefix"] = "Autore", ["Ready"] = "Pronto"
        },
        ["es"] = new()
        {
            ["TabCleaner"] = "Limpieza", ["TabDupes"] = "Duplicados", ["TabOrganizer"] = "Organizador", ["TabBackup"] = "Copia / Restaurar",
            ["ScanJunk"] = "↻ Escanear", ["CleanNow"] = "🧹 Limpiar", ["AuthorPrefix"] = "Autor", ["Ready"] = "Listo"
        },
        ["nl"] = new()
        {
            ["TabCleaner"] = "Opschonen", ["TabDupes"] = "Duplicaten", ["TabOrganizer"] = "Organiseren", ["TabBackup"] = "Back-up",
            ["ScanJunk"] = "↻ Scannen", ["CleanNow"] = "🧹 Opschonen", ["AuthorPrefix"] = "Auteur", ["Ready"] = "Klaar"
        },
        ["pt"] = new()
        {
            ["TabCleaner"] = "Limpeza", ["TabDupes"] = "Duplicados", ["TabOrganizer"] = "Organizar", ["TabBackup"] = "Backup & Restaurar",
            ["ScanJunk"] = "↻ Verificar", ["CleanNow"] = "🧹 Limpar", ["AuthorPrefix"] = "Autor", ["Ready"] = "Pronto"
        },
        ["cs"] = new()
        {
            ["TabCleaner"] = "Čištění", ["TabDupes"] = "Duplicity", ["TabOrganizer"] = "Uspořádání", ["TabBackup"] = "Záloha & Obnova",
            ["ScanJunk"] = "↻ Skenovat", ["CleanNow"] = "🧹 Vyčistit", ["AuthorPrefix"] = "Autor", ["Ready"] = "Připraveno"
        },
        ["uk"] = new()
        {
            ["TabCleaner"] = "Очищення", ["TabDupes"] = "Дублікати", ["TabOrganizer"] = "Порядок", ["TabBackup"] = "Резервна копія",
            ["ScanJunk"] = "↻ Сканувати", ["CleanNow"] = "🧹 Очистити", ["AuthorPrefix"] = "Автор", ["Ready"] = "Готово"
        }
    };
}
