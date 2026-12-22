using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NovaCommander.Services;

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
            ["Subtitle"] = "Dual-pane file manager • Tabs • Background Queue • FTP/FTPS/SFTP • Quick Look",
            ["BtnSites"] = "🌐 Sites (FTP/SFTP)", ["BtnCompare"] = "≠ Compare", ["BtnMultiRename"] = "⇄ Multi-Rename",
            ["BtnFolderSizes"] = "◔ Sizes", ["BtnHash"] = "# SHA-256", ["BtnZip"] = "📦 Pack ZIP", ["BtnUnzip"] = "📂 Unpack",
            ["BtnTerminal"] = ">_ Terminal", ["BtnQueue"] = "Transfers",
            ["F2"] = "F2 Rename", ["F3"] = "F3 View", ["F4"] = "F4 New File", ["F5"] = "F5 Copy",
            ["F6"] = "F6 Move", ["F7"] = "F7 MkDir", ["F8"] = "F8 Delete", ["Space"] = "Space Quick Look",
            ["ColName"] = "Name", ["ColExt"] = "Ext", ["ColSize"] = "Size", ["ColMod"] = "Modified", ["ColAttr"] = "Attr",
            ["AuthorPrefix"] = "Author", ["FooterTag"] = "Portable • Zero-Install • .NET 4.8"
        },
        ["pl"] = new()
        {
            ["Subtitle"] = "Dwupanelowy menedżer plików • Karty • Kolejka w tle • FTP/FTPS/SFTP • Quick Look",
            ["BtnSites"] = "🌐 Serwery (FTP/SFTP)", ["BtnCompare"] = "≠ Porównaj", ["BtnMultiRename"] = "⇄ Masowa nazwa",
            ["BtnFolderSizes"] = "◔ Rozmiary", ["BtnHash"] = "# SHA-256", ["BtnZip"] = "📦 Spakuj ZIP", ["BtnUnzip"] = "📂 Rozpakuj",
            ["BtnTerminal"] = ">_ Terminal", ["BtnQueue"] = "Transfery",
            ["F2"] = "F2 Zmień nazwę", ["F3"] = "F3 Podgląd", ["F4"] = "F4 Nowy plik", ["F5"] = "F5 Kopiuj",
            ["F6"] = "F6 Przenieś", ["F7"] = "F7 Nowy folder", ["F8"] = "F8 Usuń", ["Space"] = "Spacja Quick Look",
            ["ColName"] = "Nazwa", ["ColExt"] = "Rozsz.", ["ColSize"] = "Rozmiar", ["ColMod"] = "Zmodyfikowano", ["ColAttr"] = "Atr.",
            ["AuthorPrefix"] = "Autor", ["FooterTag"] = "Portable • Bez instalacji • .NET 4.8"
        },
        ["de"] = new() { ["F5"] = "F5 Kopieren", ["F6"] = "F6 Verschieben", ["F7"] = "F7 Neuer Ordner", ["F8"] = "F8 Löschen", ["ColName"] = "Name", ["ColSize"] = "Größe", ["AuthorPrefix"] = "Autor" },
        ["fr"] = new() { ["F5"] = "F5 Copier", ["F6"] = "F6 Déplacer", ["F7"] = "F7 Nouveau dossier", ["F8"] = "F8 Supprimer", ["ColName"] = "Nom", ["ColSize"] = "Taille", ["AuthorPrefix"] = "Auteur" },
        ["it"] = new() { ["F5"] = "F5 Copia", ["F6"] = "F6 Sposta", ["F7"] = "F7 Nuova cartella", ["F8"] = "F8 Elimina", ["ColName"] = "Nome", ["ColSize"] = "Dimensione", ["AuthorPrefix"] = "Autore" },
        ["es"] = new() { ["F5"] = "F5 Copiar", ["F6"] = "F6 Mover", ["F7"] = "F7 Nueva carpeta", ["F8"] = "F8 Eliminar", ["ColName"] = "Nombre", ["ColSize"] = "Tamaño", ["AuthorPrefix"] = "Autor" },
        ["nl"] = new() { ["F5"] = "F5 Kopiëren", ["F6"] = "F6 Verplaatsen", ["F7"] = "F7 Nieuwe map", ["F8"] = "F8 Verwijderen", ["ColName"] = "Naam", ["ColSize"] = "Grootte", ["AuthorPrefix"] = "Auteur" },
        ["pt"] = new() { ["F5"] = "F5 Copiar", ["F6"] = "F6 Mover", ["F7"] = "F7 Nova pasta", ["F8"] = "F8 Excluir", ["ColName"] = "Nome", ["ColSize"] = "Tamanho", ["AuthorPrefix"] = "Autor" },
        ["cs"] = new() { ["F5"] = "F5 Kopírovat", ["F6"] = "F6 Přesunout", ["F7"] = "F7 Nová složka", ["F8"] = "F8 Smazat", ["ColName"] = "Název", ["ColSize"] = "Velikost", ["AuthorPrefix"] = "Autor" },
        ["uk"] = new() { ["F5"] = "F5 Копіювати", ["F6"] = "F6 Перемістити", ["F7"] = "F7 Нова папка", ["F8"] = "F8 Видалити", ["ColName"] = "Назва", ["ColSize"] = "Розмір", ["AuthorPrefix"] = "Автор" }
    };
}
