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
            ["Subtitle"] = "Deep Windows cleaner, duplicate finder, smart file organizer & backup vault",
            ["TabCleaner"] = "Deep Cleaner", ["TabDupes"] = "Duplicates", ["TabOrganizer"] = "Smart Organizer",
            ["TabBackup"] = "Backup & Restore", ["TabMigration"] = "Apps & Space",
            ["ScanJunk"] = "↻ Scan System", ["CleanNow"] = "🧹 Clean Selected",
            ["SelectSafe"] = "Select Safe", ["SelectAll"] = "Select All", ["ClearSelection"] = "Clear Selection",
            ["DismCleanup"] = "DISM Cleanup",
            ["LblFolder"] = "FOLDER:", ["Browse"] = "📂 Browse", ["FindDupes"] = "↻ Find Duplicates",
            ["SimilarPhotos"] = "🖼 Similar Photos", ["MoveToRecycle"] = "🗑 Move to Recycle Bin",
            ["LblTarget"] = "TARGET:", ["Desktop"] = "Desktop", ["Downloads"] = "Downloads", ["Documents"] = "Documents",
            ["PreviewPlan"] = "↻ Preview Plan", ["UndoLast"] = "↶ Undo Last",
            ["OrgSortTitle"] = "Category Sorting Preview (Documents, Images, Audio, Video, Archives, Installers)",
            ["ApplySort"] = "✓ Apply Folder Sort",
            ["OrgRenameTitle"] = "Content-Aware Smart Rename (generic names, invoices, contracts, EXIF photos)",
            ["ApplyRename"] = "✓ Apply Smart Rename",
            ["LblDest"] = "DESTINATION:", ["PickDrive"] = "📂 Pick Drive / OneDrive", ["AddFolder"] = "➕ Add Folder",
            ["RunBackup"] = "💾 Run Backup", ["BackupZip"] = "🗜 Save ZIP", ["RestoreBackup"] = "↻ Restore Backup",
            ["BackupTitle"] = "Select User Folders & App Configs to Back Up (with manifest.csv)",
            ["CalcSizes"] = "↻ Calculate Sizes", ["ChkBookmarks"] = "Also back up browser bookmarks (Chrome, Edge, Brave — JSON)",
            ["ChkIncremental"] = "Incremental (skip unchanged)", ["OpenDest"] = "📂 Open Destination",
            ["AppsTitle"] = "Installed Applications (Migration Inventory)",
            ["ScanApps"] = "↻ Scan Apps", ["CsvList"] = "CSV List",
            ["ExportWinget"] = "💾 Export Winget", ["ImportWinget"] = "📥 Import Winget",
            ["SpaceTitle"] = "Largest Files Analyzer (Top 50 Space Hogs)",
            ["PickSpace"] = "📂 Pick Folder/Drive", ["FindTop50"] = "↻ Find Top 50",
            ["OpenFolder"] = "Open Folder", ["RemoveEmpty"] = "🧹 Empty Dirs", ["CleanLnk"] = "🔗 Broken .lnk",
            ["AuthorPrefix"] = "Author", ["Ready"] = "Ready", ["FooterTag"] = "Portable • Zero-Install • .NET 4.8",
            ["ReclaimPrefix"] = "Reclaimable"
        },
        ["pl"] = new()
        {
            ["Subtitle"] = "Czyszczenie Windows, duplikaty, inteligentne porządkowanie i kopie zapasowe",
            ["TabCleaner"] = "Czyszczenie", ["TabDupes"] = "Duplikaty", ["TabOrganizer"] = "Porządkowanie",
            ["TabBackup"] = "Backup i przywracanie", ["TabMigration"] = "Aplikacje i miejsce",
            ["ScanJunk"] = "↻ Skanuj system", ["CleanNow"] = "🧹 Wyczyść zaznaczone",
            ["SelectSafe"] = "Bezpieczne", ["SelectAll"] = "Zaznacz wszystko", ["ClearSelection"] = "Odznacz",
            ["DismCleanup"] = "Czyszczenie DISM",
            ["LblFolder"] = "FOLDER:", ["Browse"] = "📂 Wybierz", ["FindDupes"] = "↻ Szukaj duplikatów",
            ["SimilarPhotos"] = "🖼 Podobne zdjęcia", ["MoveToRecycle"] = "🗑 Przenieś do Kosza",
            ["LblTarget"] = "KATALOG:", ["Desktop"] = "Pulpit", ["Downloads"] = "Pobrane", ["Documents"] = "Dokumenty",
            ["PreviewPlan"] = "↻ Podgląd planu", ["UndoLast"] = "↶ Cofnij",
            ["OrgSortTitle"] = "Podgląd segregacji plików (Dokumenty, Obrazy, Audio, Wideo, Archiwa, Instalatory)",
            ["ApplySort"] = "✓ Uporządkuj foldery",
            ["OrgRenameTitle"] = "Inteligentna zmiana nazw (z treści, faktur, umów i danych EXIF)",
            ["ApplyRename"] = "✓ Zmień nazwy",
            ["LblDest"] = "CEL:", ["PickDrive"] = "📂 Wybierz dysk / OneDrive", ["AddFolder"] = "➕ Dodaj folder",
            ["RunBackup"] = "💾 Uruchom backup", ["BackupZip"] = "🗜 Zapisz ZIP", ["RestoreBackup"] = "↻ Przywróć backup",
            ["BackupTitle"] = "Wybierz foldery użytkownika i konfiguracje programów do kopii (z manifest.csv)",
            ["CalcSizes"] = "↻ Oblicz rozmiary", ["ChkBookmarks"] = "Kopiuj też zakładki przeglądarek (Chrome, Edge, Brave — JSON)",
            ["ChkIncremental"] = "Przyrostowo (pomijaj niezmienione)", ["OpenDest"] = "📂 Otwórz folder",
            ["AppsTitle"] = "Zainstalowane aplikacje (lista do migracji)",
            ["ScanApps"] = "↻ Skanuj aplikacje", ["CsvList"] = "Lista CSV",
            ["ExportWinget"] = "💾 Eksport Winget", ["ImportWinget"] = "📥 Import Winget",
            ["SpaceTitle"] = "Największe pliki na dysku (Top 50)",
            ["PickSpace"] = "📂 Wybierz dysk/folder", ["FindTop50"] = "↻ Szukaj Top 50",
            ["OpenFolder"] = "Otwórz lokalizację", ["RemoveEmpty"] = "🧹 Puste foldery", ["CleanLnk"] = "🔗 Uszkodzone .lnk",
            ["AuthorPrefix"] = "Autor", ["Ready"] = "Gotowy", ["FooterTag"] = "Portable • Bez instalacji • .NET 4.8",
            ["ReclaimPrefix"] = "Do odzyskania"
        },
        ["de"] = new()
        {
            ["TabCleaner"] = "Bereinigung", ["TabDupes"] = "Duplikate", ["TabOrganizer"] = "Ordnung",
            ["TabBackup"] = "Backup & Restore", ["TabMigration"] = "Apps & Speicher",
            ["ScanJunk"] = "↻ Scannen", ["CleanNow"] = "🧹 Bereinigen",
            ["MoveToRecycle"] = "🗑 In Papierkorb", ["FindDupes"] = "↻ Duplikate suchen",
            ["AuthorPrefix"] = "Autor", ["Ready"] = "Bereit", ["ReclaimPrefix"] = "Freigebbar"
        },
        ["fr"] = new()
        {
            ["TabCleaner"] = "Nettoyage", ["TabDupes"] = "Doublons", ["TabOrganizer"] = "Organisation",
            ["TabBackup"] = "Sauvegarde", ["TabMigration"] = "Apps & Espace",
            ["ScanJunk"] = "↻ Scanner", ["CleanNow"] = "🧹 Nettoyer",
            ["MoveToRecycle"] = "🗑 Corbeille", ["FindDupes"] = "↻ Doublons",
            ["AuthorPrefix"] = "Auteur", ["Ready"] = "Prêt", ["ReclaimPrefix"] = "Récupérable"
        },
        ["it"] = new()
        {
            ["TabCleaner"] = "Pulizia", ["TabDupes"] = "Duplicati", ["TabOrganizer"] = "Ordina file",
            ["TabBackup"] = "Backup & Ripristino", ["TabMigration"] = "App & Spazio",
            ["ScanJunk"] = "↻ Scansiona", ["CleanNow"] = "🧹 Pulisci",
            ["MoveToRecycle"] = "🗑 Cestino", ["FindDupes"] = "↻ Duplicati",
            ["AuthorPrefix"] = "Autore", ["Ready"] = "Pronto", ["ReclaimPrefix"] = "Recuperabile"
        },
        ["es"] = new()
        {
            ["TabCleaner"] = "Limpieza", ["TabDupes"] = "Duplicados", ["TabOrganizer"] = "Organizador",
            ["TabBackup"] = "Copia / Restaurar", ["TabMigration"] = "Apps y Espacio",
            ["ScanJunk"] = "↻ Escanear", ["CleanNow"] = "🧹 Limpiar",
            ["MoveToRecycle"] = "🗑 Papelera", ["FindDupes"] = "↻ Duplicados",
            ["AuthorPrefix"] = "Autor", ["Ready"] = "Listo", ["ReclaimPrefix"] = "Recuperable"
        },
        ["nl"] = new()
        {
            ["TabCleaner"] = "Opschonen", ["TabDupes"] = "Duplicaten", ["TabOrganizer"] = "Organiseren",
            ["TabBackup"] = "Back-up", ["TabMigration"] = "Apps & Ruimte",
            ["ScanJunk"] = "↻ Scannen", ["CleanNow"] = "🧹 Opschonen",
            ["MoveToRecycle"] = "🗑 Prullenbak", ["AuthorPrefix"] = "Auteur", ["Ready"] = "Klaar", ["ReclaimPrefix"] = "Vrij te maken"
        },
        ["pt"] = new()
        {
            ["TabCleaner"] = "Limpeza", ["TabDupes"] = "Duplicados", ["TabOrganizer"] = "Organizar",
            ["TabBackup"] = "Backup & Restaurar", ["TabMigration"] = "Apps e Espaço",
            ["ScanJunk"] = "↻ Verificar", ["CleanNow"] = "🧹 Limpar",
            ["MoveToRecycle"] = "🗑 Lixeira", ["AuthorPrefix"] = "Autor", ["Ready"] = "Pronto", ["ReclaimPrefix"] = "Recuperável"
        },
        ["cs"] = new()
        {
            ["TabCleaner"] = "Čištění", ["TabDupes"] = "Duplicity", ["TabOrganizer"] = "Uspořádání",
            ["TabBackup"] = "Záloha & Obnova", ["TabMigration"] = "Aplikace & Místo",
            ["ScanJunk"] = "↻ Skenovat", ["CleanNow"] = "🧹 Vyčistit",
            ["MoveToRecycle"] = "🗑 Do koše", ["AuthorPrefix"] = "Autor", ["Ready"] = "Připraveno", ["ReclaimPrefix"] = "K uvolnění"
        },
        ["uk"] = new()
        {
            ["TabCleaner"] = "Очищення", ["TabDupes"] = "Дублікати", ["TabOrganizer"] = "Порядок",
            ["TabBackup"] = "Резервна копія", ["TabMigration"] = "Програми & Місце",
            ["ScanJunk"] = "↻ Сканувати", ["CleanNow"] = "🧹 Очистити",
            ["MoveToRecycle"] = "🗑 До кошика", ["AuthorPrefix"] = "Автор", ["Ready"] = "Готово", ["ReclaimPrefix"] = "Можна звільнити"
        }
    };
}
