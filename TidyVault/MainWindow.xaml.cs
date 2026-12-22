using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using TidyVault.Models;
using TidyVault.Services;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using FolderBrowserDialog = System.Windows.Forms.FolderBrowserDialog;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using TextBox = System.Windows.Controls.TextBox;

namespace TidyVault;

public partial class MainWindow : Window
{
    private readonly TrayService _tray = new();
    private bool _isExiting;
    private List<CleanCategoryItem> _cleanItems = new();
    private List<DuplicateFileItem> _duplicates = new();
    private List<OrganizePlanItem> _orgPlan = new();
    private List<SmartRenameItem> _renamePlan = new();
    private List<BackupFolderOption> _backupOptions = new();
    private List<InstalledAppItem> _installedApps = new();
    private List<LargeFileItem> _largeFiles = new();
    private string _spaceTargetFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private bool _isLightTheme;

    private CancellationTokenSource? _cts;
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.5) };
    private Action? _toastAction;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TidyVault", "settings.ini");

    public MainWindow()
    {
        InitializeComponent();

        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); ToastBorder.Visibility = Visibility.Collapsed; _toastAction = null; };

        CmbLanguage.ItemsSource = LocalizationService.SupportedLanguages;
        CmbLanguage.SelectedValuePath = "Code";
        CmbLanguage.SelectedValue = LocalizationService.CurrentCode;
        LocalizationService.LanguageChanged += () => Dispatcher.Invoke(ApplyLanguage);

        _cleanItems = CleanerService.BuildDefaultCategories();
        GridCleaner.ItemsSource = _cleanItems;

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        TxtDupFolder.Text = Path.Combine(userProfile, "Downloads");
        TxtOrgFolder.Text = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        TxtBackupDest.Text = BackupVaultService.DetectDefaultBackupDestination();

        _backupOptions = BackupVaultService.GetDefaultFolders();
        GridBackupFolders.ItemsSource = _backupOptions;

        ApplyLanguage();
        LoadWindowAndThemePreferences();

        var work = SystemParameters.WorkArea;
        if (Width > work.Width - 20) Width = Math.Max(MinWidth, work.Width - 20);
        if (Height > work.Height - 20) Height = Math.Max(MinHeight, work.Height - 20);

        _tray.RestoreRequested += () => Dispatcher.Invoke(() => { Show(); ShowInTaskbar = true; if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); });
        _tray.ExitRequested += () => Dispatcher.Invoke(() => { _isExiting = true; SavePreferences(); _tray.Dispose(); System.Windows.Application.Current.Shutdown(); });
        Closing += (_, e) => { SavePreferences(); if (!_isExiting) { e.Cancel = true; Hide(); ShowInTaskbar = false; } };
        Closed += (_, _) => { SavePreferences(); _tray.Dispose(); };

        Loaded += async (_, _) =>
        {
            await ScanCleanerAsync();

            var args = Environment.GetCommandLineArgs();
            int capIdx = Array.IndexOf(args, "--capture-screenshots");
            if (capIdx >= 0 && capIdx + 1 < args.Length)
                await CaptureScreenshotsAsync(args[capIdx + 1]);
        };
    }

    // TOAST NOTIFICATIONS
    private void ShowToast(string message, string? actionLabel = null, Action? action = null)
    {
        TxtToastMsg.Text = message;
        if (!string.IsNullOrEmpty(actionLabel) && action != null)
        {
            BtnToastAction.Content = actionLabel;
            BtnToastAction.Visibility = Visibility.Visible;
            _toastAction = action;
        }
        else
        {
            BtnToastAction.Visibility = Visibility.Collapsed;
            _toastAction = null;
        }
        ToastBorder.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void BtnToastAction_Click(object sender, RoutedEventArgs e)
    {
        _toastTimer.Stop();
        ToastBorder.Visibility = Visibility.Collapsed;
        var act = _toastAction;
        _toastAction = null;
        act?.Invoke();
    }

    // CANCELLATION HELPER
    private CancellationToken BeginOp()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        BtnCancelOp.Visibility = Visibility.Visible;
        return _cts.Token;
    }

    private void EndOp()
    {
        BtnCancelOp.Visibility = Visibility.Collapsed;
    }

    private void BtnCancelOp_Click(object sender, RoutedEventArgs e)
    {
        _cts?.Cancel();
        bool pl = LocalizationService.CurrentCode == "pl";
        TxtProgressStatus.Text = pl ? "Anulowanie..." : "Cancelling...";
        ShowToast(pl ? "Przerwano bieżącą operację." : "Operation cancelled.");
    }

    // KEYBOARD SHORTCUTS
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool typing = Keyboard.FocusedElement is TextBox;

        if (e.Key == Key.Escape)
        {
            if (BtnCancelOp.Visibility == Visibility.Visible) { BtnCancelOp_Click(sender, e); e.Handled = true; return; }
            if (ToastBorder.Visibility == Visibility.Visible) { _toastTimer.Stop(); ToastBorder.Visibility = Visibility.Collapsed; e.Handled = true; return; }
        }

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key >= Key.D1 && e.Key <= Key.D5)
            {
                MainTabControl.SelectedIndex = e.Key - Key.D1;
                e.Handled = true;
                return;
            }
            if (e.Key == Key.F)
            {
                if (MainTabControl.SelectedIndex == 1) { TxtFilterDupes.Focus(); TxtFilterDupes.SelectAll(); e.Handled = true; }
                else if (MainTabControl.SelectedIndex == 4) { TxtFilterApps.Focus(); TxtFilterApps.SelectAll(); e.Handled = true; }
                return;
            }
        }

        if (e.Key == Key.F5)
        {
            switch (MainTabControl.SelectedIndex)
            {
                case 0: BtnScanCleaner_Click(sender, e); break;
                case 1: BtnFindDuplicates_Click(sender, e); break;
                case 2: PreviewOrganize(); break;
                case 3: BtnCalcBackupSizes_Click(sender, e); break;
                case 4: BtnScanApps_Click(sender, e); break;
            }
            e.Handled = true;
            return;
        }

        if (typing) return;

        if (e.Key == Key.Space)
        {
            if (MainTabControl.SelectedIndex == 1 && GridDuplicates.SelectedItem is DuplicateFileItem dup)
            {
                PowerToolsService.ShowQuickPreview(this, dup.FullPath);
                e.Handled = true;
            }
            else if (MainTabControl.SelectedIndex == 2)
            {
                if (GridRename.IsKeyboardFocusWithin && GridRename.SelectedItem is SmartRenameItem ren)
                {
                    PowerToolsService.ShowQuickPreview(this, ren.FullPath);
                    e.Handled = true;
                }
                else if (GridOrganize.SelectedItem is OrganizePlanItem org)
                {
                    PowerToolsService.ShowQuickPreview(this, org.SourcePath);
                    e.Handled = true;
                }
            }
            else if (MainTabControl.SelectedIndex == 4 && GridLargeFiles.SelectedItem != null)
            {
                BtnInspectSpaceItem_Click(sender, e);
                e.Handled = true;
            }
            else if (MainTabControl.SelectedIndex == 0 && GridCleaner.SelectedItem is CleanCategoryItem c)
            {
                c.IsSelected = !c.IsSelected; GridCleaner.Items.Refresh(); UpdateReclaimBadge(); e.Handled = true;
            }
        }
        else if (e.Key == Key.Delete)
        {
            if (MainTabControl.SelectedIndex == 1 && GridDuplicates.SelectedItem != null) { BtnDeleteDuplicates_Click(sender, e); e.Handled = true; }
            else if (MainTabControl.SelectedIndex == 4 && GridLargeFiles.SelectedItem != null) { BtnRecycleSpaceItem_Click(sender, e); e.Handled = true; }
        }
    }

    // DRAG & DROP
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Link;
            DragOverlay.Visibility = Visibility.Visible;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        DragOverlay.Visibility = Visibility.Collapsed;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        DragOverlay.Visibility = Visibility.Collapsed;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;

        string target = paths[0];
        if (File.Exists(target)) target = Path.GetDirectoryName(target) ?? target;
        if (!Directory.Exists(target)) return;

        bool pl = LocalizationService.CurrentCode == "pl";
        switch (MainTabControl.SelectedIndex)
        {
            case 1:
                TxtDupFolder.Text = target;
                await RunFindDuplicatesAsync(target);
                break;
            case 2:
                TxtOrgFolder.Text = target;
                PreviewOrganize();
                ShowToast(pl ? $"Podgląd porządkowania: {Path.GetFileName(target)}" : $"Organize preview: {Path.GetFileName(target)}");
                break;
            case 3:
                if (!_backupOptions.Any(o => o.SourcePath.Equals(target, StringComparison.OrdinalIgnoreCase)))
                {
                    _backupOptions.Add(new BackupFolderOption { Name = Path.GetFileName(target.TrimEnd('\\')) is string n && n.Length > 0 ? n : target, SourcePath = target, IsSelected = true });
                    GridBackupFolders.Items.Refresh();
                    ShowToast(pl ? $"Dodano do backupu: {Path.GetFileName(target)}" : $"Added to backup: {Path.GetFileName(target)}");
                }
                break;
            default:
                MainTabControl.SelectedIndex = 4;
                _spaceTargetFolder = target;
                TxtSpaceHeader.Text = pl ? $"Analizator miejsca — {target}" : $"Largest Files Analyzer — {target}";
                await RunFindLargestAsync(target);
                break;
        }
    }

    // LANGUAGE
    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbLanguage.SelectedValue is string code) LocalizationService.SetLanguage(code);
    }

    private void ApplyLanguage()
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        TxtSubtitle.Text = LocalizationService.T("Subtitle");
        TabCleaner.Header = LocalizationService.T("TabCleaner");
        TabDupes.Header = LocalizationService.T("TabDupes");
        TabOrganizer.Header = LocalizationService.T("TabOrganizer");
        TabBackup.Header = LocalizationService.T("TabBackup");
        TabMigration.Header = LocalizationService.T("TabMigration");
        BtnScanHeader.Content = LocalizationService.T("ScanJunk");
        BtnCleanHeader.Content = LocalizationService.T("CleanNow");
        BtnSelectSafe.Content = LocalizationService.T("SelectSafe");
        BtnSelectAllClean.Content = LocalizationService.T("SelectAll");
        BtnClearClean.Content = LocalizationService.T("ClearSelection");
        BtnDismCleanup.Content = LocalizationService.T("DismCleanup");
        TxtDupFolderLabel.Text = LocalizationService.T("LblFolder");
        BtnBrowseDup.Content = LocalizationService.T("Browse");
        BtnFindDupes.Content = LocalizationService.T("FindDupes");
        BtnFindDupesEverywhere.Content = pl ? "🌍 Wszędzie" : "🌍 Everywhere";
        BtnFindDupesEverywhere.ToolTip = pl
            ? "Skanuje wszystkie lokalne dyski w poszukiwaniu duplikatów (bezpiecznie pomija Windows, Program Files, AppData, node_modules, .git)"
            : "Scan all local drives for duplicates (safely skips Windows, Program Files, AppData, node_modules, .git)";
        BtnSimilarPhotos.Content = LocalizationService.T("SimilarPhotos");
        BtnMoveDupesRecycle.Content = LocalizationService.T("MoveToRecycle");
        TxtOrgTargetLabel.Text = LocalizationService.T("LblTarget");
        BtnQuickDesktop.Content = LocalizationService.T("Desktop");
        BtnQuickDownloads.Content = LocalizationService.T("Downloads");
        BtnQuickDocuments.Content = LocalizationService.T("Documents");
        BtnPreviewOrg.Content = LocalizationService.T("PreviewPlan");
        BtnUndoOrg.Content = LocalizationService.T("UndoLast");
        TxtOrgSortTitle.Text = LocalizationService.T("OrgSortTitle");
        BtnApplyOrg.Content = LocalizationService.T("ApplySort");
        TxtOrgRenameTitle.Text = LocalizationService.T("OrgRenameTitle");
        BtnApplyRename.Content = LocalizationService.T("ApplyRename");
        TxtDestLabel.Text = LocalizationService.T("LblDest");
        BtnPickDrive.Content = LocalizationService.T("PickDrive");
        BtnAddFolder.Content = LocalizationService.T("AddFolder");
        BtnRunBackup.Content = LocalizationService.T("RunBackup");
        BtnSaveZip.Content = LocalizationService.T("BackupZip");
        BtnRestoreBackup.Content = LocalizationService.T("RestoreBackup");
        TxtBackupTitle.Text = LocalizationService.T("BackupTitle");
        BtnCalcSizes.Content = LocalizationService.T("CalcSizes");
        ChkIncludeBookmarks.Content = LocalizationService.T("ChkBookmarks");
        ChkIncremental.Content = LocalizationService.T("ChkIncremental");
        BtnOpenDest.Content = LocalizationService.T("OpenDest");
        TxtAppsHeader.Text = _installedApps.Count > 0
            ? (pl ? $"Zainstalowane aplikacje ({_installedApps.Count})" : $"Installed Applications ({_installedApps.Count} apps)")
            : LocalizationService.T("AppsTitle");
        BtnScanApps.Content = LocalizationService.T("ScanApps");
        BtnCsvApps.Content = LocalizationService.T("CsvList");
        BtnExportWinget.Content = LocalizationService.T("ExportWinget");
        BtnImportWinget.Content = LocalizationService.T("ImportWinget");
        TxtSpaceHeader.Text = LocalizationService.T("SpaceTitle");
        BtnPickSpace.Content = LocalizationService.T("PickSpace");
        BtnFindTop50.Content = LocalizationService.T("FindTop50");
        BtnOpenLarge.Content = LocalizationService.T("OpenFolder");
        TxtFooterLeft.Text = LocalizationService.T("FooterTag");
        RunAuthorPrefix.Text = LocalizationService.T("AuthorPrefix");
        TxtProgressStatus.Text = LocalizationService.T("Ready");
        BtnCancelOp.Content = pl ? "⏹ Anuluj" : "⏹ Cancel";
        BtnMoreSpace.Content = pl ? "⋯ Więcej" : "⋯ More";
        TxtDragHint.Text = pl ? "Upuść folder lub plik, aby przeanalizować w aktywnej zakładce" : "Drop folder or file to analyze in active tab";

        LocalizeCleanItems();
        LocalizeGridHeaders();
        LocalizeContextMenus(pl);
    }

    private void LocalizeCleanItems()
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        foreach (var c in _cleanItems)
        {
            c.RiskLabel = c.RiskLevel switch
            {
                "Safe" => pl ? "Bezpieczny" : "Safe",
                "Admin" => pl ? "Admin" : "Admin",
                _ => pl ? "Ostrożnie" : "Caution"
            };
            if (pl)
            {
                (c.Category, c.Name, c.Description) = c.Id switch
                {
                    "user_temp" => ("Windows", "Pliki tymczasowe użytkownika", "Pliki tymczasowe tworzone przez programy (%TEMP%)."),
                    "win_temp" => ("Windows", "Folder tymczasowy systemu", "Folder tymczasowy Windows (C:\\Windows\\Temp)."),
                    "thumb_cache" => ("Windows", "Pamięć podręczna miniatur", "Odbudowuje się automatycznie przy przeglądaniu zdjęć."),
                    "wer_dumps" => ("Windows", "Raporty błędów i zrzuty pamięci", "Stare logi Windows Error Reporting i pliki dump."),
                    "shader_cache" => ("Windows", "Pamięć shaderów DirectX / GPU", "Skompilowane shadery (bezpiecznie odbudowywane)."),
                    "wu_cache" => ("Aktualizacje", "Pliki aktualizacji Windows Update", "Pozostałości pobranych aktualizacji (wymaga Admina)."),
                    "prefetch" => ("System", "Pamięć podręczna Prefetch", "Dane przyspieszające start aplikacji (odbudują się)."),
                    "chrome_cache" => ("Przeglądarki", "Cache Google Chrome", "Tylko pamięć podręczna (hasła i ciasteczka nietknięte)."),
                    "edge_cache" => ("Przeglądarki", "Cache Microsoft Edge", "Tylko pamięć podręczna (hasła i ciasteczka nietknięte)."),
                    "brave_cache" => ("Przeglądarki", "Cache Brave Browser", "Tylko pamięć podręczna (hasła i ciasteczka nietknięte)."),
                    "firefox_cache" => ("Przeglądarki", "Cache Mozilla Firefox", "Tylko folder cache2 (zakładki i loginy nietknięte)."),
                    "recycle_bin" => ("Windows", "Kosz", "Trwale usuwa pliki znajdujące się obecnie w Koszu!"),
                    "windows_old" => ("Aktualizacje", "Windows.old (stary system)", "Poprzednia wersja Windows po aktualizacji (wymaga Admina)."),
                    "dev_npm" => ("Deweloper", "Cache npm / pip / NuGet", "Pobrane paczki menedżerów (pobierają się ponownie w razie potrzeby)."),
                    _ => (c.Category, c.Name, c.Description)
                };
            }
            else
            {
                (c.Category, c.Name, c.Description) = c.Id switch
                {
                    "user_temp" => ("Windows", "User Temp Files", "Temporary files created by user applications (%TEMP%)."),
                    "win_temp" => ("Windows", "System Temp Folder", "Windows temporary folder (C:\\Windows\\Temp)."),
                    "thumb_cache" => ("Windows", "Explorer Thumbnail Cache", "Rebuilt automatically when browsing image/video folders."),
                    "wer_dumps" => ("Windows", "Crash Dumps & Error Reports", "Old Windows Error Reporting logs and crash dump files."),
                    "shader_cache" => ("Windows", "DirectX / GPU Shader Cache", "Compiled shader cache (safely rebuilt on next app/game launch)."),
                    "wu_cache" => ("System Update", "Windows Update Download Cache", "Leftover downloaded Windows Update installers (requires Admin)."),
                    "prefetch" => ("System", "Windows Prefetch Cache", "Startup acceleration traces. Rebuilds automatically."),
                    "chrome_cache" => ("Browsers", "Google Chrome Cache", "Only web cache (keeps passwords, history, and cookies untouched)."),
                    "edge_cache" => ("Browsers", "Microsoft Edge Cache", "Only web cache (keeps passwords, history, and cookies untouched)."),
                    "brave_cache" => ("Browsers", "Brave Browser Cache", "Only web cache (keeps passwords, history, and cookies untouched)."),
                    "firefox_cache" => ("Browsers", "Mozilla Firefox Cache", "Only Firefox cache2 folder (keeps bookmarks, logins, and tabs)."),
                    "recycle_bin" => ("Windows", "Recycle Bin", "Permanently deletes files currently inside the Windows Recycle Bin!"),
                    "windows_old" => ("System Update", "Windows.old (Previous Windows)", "Old Windows installation left after feature upgrade (requires Admin)."),
                    "dev_npm" => ("Developer", "npm / pip / NuGet Caches", "Package manager download caches (re-downloaded automatically if needed)."),
                    _ => (c.Category, c.Name, c.Description)
                };
            }
        }
        GridCleaner.Items.Refresh();
    }

    private void LocalizeContextMenus(bool pl)
    {
        MiCleanToggle.Header = pl ? "Zaznacz / Odznacz" : "Toggle selection";
        MiCleanOnlyThis.Header = pl ? "Wyczyść tylko tę kategorię" : "Clean only this category";
        MiCleanOpenFolder.Header = pl ? "Otwórz folder kategorii" : "Open category folder";
        MiCleanCopyDesc.Header = pl ? "Kopiuj opis" : "Copy details";

        MiDupPreview.Header = pl ? "Podgląd pliku" : "Preview file";
        MiDupOpenFolder.Header = pl ? "Otwórz folder zawierający" : "Open containing folder";
        MiDupSelectGroup.Header = pl ? "Zaznacz wszystkie kopie w grupie" : "Select all duplicates in group";
        MiDupCopyPath.Header = pl ? "Kopiuj pełną ścieżkę" : "Copy full path";
        MiDupQuarantine.Header = pl ? "Przenieś zaznaczone do Kwarantanny" : "Move selected to Quarantine";
        MiDupRecycle.Header = pl ? "Przenieś zaznaczone do Kosza" : "Move selected to Recycle Bin";

        MiOrgPreview.Header = pl ? "Podgląd pliku" : "Preview file";
        MiOrgOpen.Header = pl ? "Otwórz folder źródłowy" : "Open source folder";
        MiOrgSkip.Header = pl ? "Pomiń / Dołącz" : "Toggle skip / include";
        MiOrgCopyPath.Header = pl ? "Kopiuj ścieżkę źródłową" : "Copy source path";

        MiRenPreview.Header = pl ? "Podgląd pliku" : "Preview file";
        MiRenEdit.Header = pl ? "Edytuj proponowaną nazwę..." : "Edit suggested name...";
        MiRenOpen.Header = pl ? "Otwórz folder" : "Open containing folder";
        MiRenSkip.Header = pl ? "Pomiń / Dołącz" : "Toggle skip / include";

        MiBakOpen.Header = pl ? "Otwórz folder" : "Open folder";
        MiBakCalcOne.Header = pl ? "Oblicz rozmiar tylko tego folderu" : "Calculate size of this folder";
        MiBakCopyPath.Header = pl ? "Kopiuj ścieżkę" : "Copy path";
        MiBakRemove.Header = pl ? "Usuń z listy backupu" : "Remove from list";

        MiAppOpen.Header = pl ? "Otwórz lokalizację instalacji" : "Open install location";
        MiAppGoogle.Header = pl ? "Szukaj w Google" : "Search on Google";
        MiAppCopy.Header = pl ? "Kopiuj nazwę i wersję" : "Copy name & version";
        MiAppUninstall.Header = pl ? "Odinstaluj aplikację..." : "Uninstall application...";

        MiSpaceInspect.Header = pl ? "👁 Podejrzyj zawartość (pliki w środku)" : "👁 Inspect folder contents";
        MiSpaceOpen.Header = pl ? "📂 Otwórz w Eksploratorze" : "📂 Open in Explorer";
        MiSpaceGoogle.Header = pl ? "🔍 Co to jest? (Szukaj w Google)" : "🔍 What is this? (Google)";
        MiSpaceCopy.Header = pl ? "📋 Kopiuj pełną ścieżkę" : "📋 Copy full path";
        MiSpaceQuarantine.Header = pl ? "🛡 Przenieś do Kwarantanny" : "🛡 Move to Quarantine";
        MiSpaceRecycle.Header = pl ? "🗑 Przenieś do Kosza (bezpiecznie)" : "🗑 Move to Recycle Bin (safe)";
        MiSpaceShred.Header = pl ? "🔥 Zniszcz trwale (Niszczarka)" : "🔥 Securely shred file";

        MiMoreEmpty.Header = pl ? "🧹 Usuń puste foldery" : "🧹 Clean empty folders";
        MiMoreLnk.Header = pl ? "🔗 Usuń uszkodzone skróty .lnk" : "🔗 Clean broken .lnk shortcuts";
        MiMoreQuarantine.Header = pl ? "🛡 Przenieś zaznaczony do Kwarantanny" : "🛡 Quarantine selected item";
        MiMoreShred.Header = pl ? "🔥 Niszczarka (trwale usuń plik)" : "🔥 Secure Shred selected file";
    }

    private void LocalizeGridHeaders()
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        void SetCols(System.Windows.Controls.DataGrid grid, params string[] headers)
        {
            for (int i = 0; i < Math.Min(grid.Columns.Count, headers.Length); i++)
                grid.Columns[i].Header = headers[i];
        }
        SetCols(GridCleaner, "✓", pl ? "Kategoria" : "Category", pl ? "Element" : "Item", pl ? "Ryzyko" : "Risk", pl ? "Pliki" : "Files", pl ? "Rozmiar" : "Size", pl ? "Opis / Bezpieczeństwo" : "Details / Safety Note");
        SetCols(GridDuplicates, "✓", pl ? "Grp" : "Grp", pl ? "Rola" : "Role", pl ? "Nazwa pliku" : "File Name", pl ? "Rozmiar" : "Size", pl ? "Zmodyfikowano" : "Modified", pl ? "Folder" : "Folder");
        SetCols(GridOrganize, "✓", pl ? "Nazwa pliku" : "File Name", pl ? "Folder docelowy" : "Target Subfolder", pl ? "Rozmiar" : "Size", pl ? "Ścieżka źródłowa" : "Source Path");
        SetCols(GridRename, "✓", pl ? "Obecna nazwa" : "Current Name", pl ? "Proponowana nazwa (treść / EXIF)" : "Suggested Name (content / EXIF)", pl ? "Źródło" : "Detected From");
        SetCols(GridBackupFolders, "✓", pl ? "Folder / Konfiguracja" : "Folder / Config", pl ? "Pliki" : "Files", pl ? "Rozmiar" : "Size", pl ? "Ścieżka" : "Path");
        SetCols(GridApps, pl ? "Nazwa aplikacji" : "Application Name", pl ? "Wersja" : "Version", pl ? "Wydawca" : "Publisher", pl ? "Zakres" : "Scope", pl ? "Lokalizacja" : "Install Location");
        SetCols(GridLargeFiles, pl ? "Nazwa" : "File Name", pl ? "Typ" : "Type", pl ? "Rozmiar" : "Size", pl ? "Zmodyfikowano" : "Modified", pl ? "Pełna ścieżka" : "Full Path");

        BtnOldInstallers.Content = pl ? "📦 Instalatory >30d" : "📦 Installers >30d";
        BtnPhotoDates.Content = pl ? "📅 Rok/Miesiąc" : "📅 YYYY/MM";
        BtnEncryptBackup.Content = "🔐 AES-256";
        BtnVerifyBackup.Content = pl ? "✓ Weryfikuj" : "✓ Verify";
        BtnMigrationHtml.Content = pl ? "📄 Raport HTML" : "📄 HTML Report";
        ChkExcludeJunk.Content = pl ? "Wyklucz node__modules/bin/obj/.git/*.tmp" : "Exclude node__modules/bin/obj/.git/*.tmp";
        BtnTopFolders.Content = pl ? "📁 Top Foldery" : "📁 Top Folders";
        BtnOrphanAppData.Content = pl ? "🧩 Resztki AppData" : "🧩 Orphan AppData";
        BtnInspectSpace.Content = pl ? "👁 Zawartość" : "👁 Inspect";
        BtnRecycleSpaceItem.Content = pl ? "🗑 Do Kosza" : "🗑 Recycle Bin";
        BtnGoogleSpaceItem.Content = pl ? "🔍 Co to jest?" : "🔍 What is this?";
        TxtSpaceAdvice.Text = pl
            ? "Kliknij dowolny wiersz powyżej, aby zobaczyć ocenę bezpieczeństwa, wiek danych i zalecaną akcję."
            : "Click any row above to see safety advice, age, and recommended action.";
        BtnTray.Content = pl ? "Zasobnik" : "Tray";
        BtnPreviewDup.Content = pl ? "👁 Podgląd" : "👁 Preview";
        BtnQuarantineDup.Content = pl ? "🛡 Kwarantanna" : "🛡 Quarantine";
        BtnRestoreQ.Content = pl ? "↶ Przywróć kw." : "↶ Restore Q.";
        BtnBatchRename.Content = pl ? "🔢 Masowe" : "🔢 Batch";
        BtnShrinkImages.Content = pl ? "🖼 Zmniejsz" : "🖼 Shrink";
        BtnDecryptBackup.Content = pl ? "🔓 Odszyfruj" : "🔓 Decrypt";
        BtnWinSettings.Content = pl ? "⚙ Ustawienia" : "⚙ Settings";
    }

    private IProgress<(int Pct, string Status)> CreateProgress() =>
        new Progress<(int Pct, string Status)>(p =>
        {
            BarProgress.Value = Math.Max(0, Math.Min(100, p.Pct));
            TxtProgressPct.Text = $"{p.Pct}%";
            TxtProgressStatus.Text = p.Status;
        });

    // CLEANER
    private async Task ScanCleanerAsync()
    {
        BtnScanHeader.IsEnabled = false;
        var ct = BeginOp();
        try
        {
            await CleanerService.ScanAsync(_cleanItems, CreateProgress(), ct);
            GridCleaner.Items.Refresh();
            UpdateReclaimBadge();
            UpdateCleanerBreakdownBar();
            TxtTimestamp.Text = $"Scanned: {DateTime.Now:HH:mm:ss}";
        }
        finally { BtnScanHeader.IsEnabled = true; EndOp(); }
    }

    private void UpdateCleanerBreakdownBar()
    {
        CleanerBarSegments.Children.Clear();
        CleanerBarSegments.ColumnDefinitions.Clear();
        var grouped = _cleanItems.Where(c => c.TotalBytes > 0)
            .GroupBy(c => c.Category)
            .Select(g => new { Cat = g.Key, Bytes = g.Sum(x => x.TotalBytes) })
            .OrderByDescending(x => x.Bytes)
            .ToList();
        long total = grouped.Sum(g => g.Bytes);
        if (total <= 0) return;

        string[] palette = { "#38BDF8", "#22C55E", "#F59E0B", "#818CF8", "#EC4899", "#14B8A6" };
        for (int i = 0; i < grouped.Count; i++)
        {
            var g = grouped[i];
            CleanerBarSegments.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1, g.Bytes), GridUnitType.Star) });
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(palette[i % palette.Length])!;
            var rect = new Border
            {
                Background = brush,
                Margin = new Thickness(i == 0 ? 0 : 1, 0, 0, 0),
                CornerRadius = new CornerRadius(i == 0 ? 3.5 : 0, i == grouped.Count - 1 ? 3.5 : 0, i == grouped.Count - 1 ? 3.5 : 0, i == 0 ? 3.5 : 0),
                ToolTip = $"{g.Cat}: {g.Bytes / (1024.0 * 1024.0):0.0} MB ({g.Bytes * 100.0 / total:0.0}%)"
            };
            Grid.SetColumn(rect, i);
            CleanerBarSegments.Children.Add(rect);
        }
    }

    private void UpdateReclaimBadge()
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        long total = _cleanItems.Where(c => c.IsSelected).Sum(c => c.TotalBytes);
        double mb = total / (1024.0 * 1024.0);
        string fmt = mb >= 1024 ? $"{mb / 1024.0:0.00} GB" : $"{mb:0.0} MB";
        TxtReclaimBadge.Text = $"{LocalizationService.T("ReclaimPrefix")}: {fmt}";
        _tray.UpdateTooltip($"TidyVault — {fmt}");
        int countCat = _cleanItems.Count(c => c.IsSelected);
        int countFiles = _cleanItems.Where(c => c.IsSelected).Sum(c => c.FileCount);
        TxtCleanerSummary.Text = pl
            ? $"Zaznaczono: {fmt} w {countCat} kategoriach ({countFiles:N0} plików)."
            : $"Selected: {fmt} across {countCat} categories ({countFiles:N0} files).";
    }

    private async void BtnScanCleaner_Click(object sender, RoutedEventArgs e) => await ScanCleanerAsync();

    private async void BtnCleanSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = _cleanItems.Where(c => c.IsSelected).ToList();
        bool pl = LocalizationService.CurrentCode == "pl";
        if (selected.Count == 0) { ShowToast(pl ? "Zaznacz przynajmniej jedną kategorię." : "Select at least one category to clean."); return; }
        await CleanCategoriesAsync(selected);
    }

    private async Task CleanCategoriesAsync(List<CleanCategoryItem> selected)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        bool hasRisky = selected.Any(c => c.RiskLevel != "Safe");
        string msg = pl
            ? (hasRisky ? $"Wyczyścić {selected.Count} zaznaczonych kategorii (zawiera Ostrożne/Admin)?" : $"Wyczyścić {selected.Count} bezpiecznych kategorii cache/temp?")
            : (hasRisky ? $"Clean {selected.Count} selected categories (includes Caution/Admin items)?" : $"Clean {selected.Count} selected Safe cache/temp categories?");
        if (MessageBox.Show(msg, pl ? "Potwierdź czyszczenie" : "Confirm Cleaning", MessageBoxButton.YesNo, hasRisky ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        BtnCleanHeader.IsEnabled = false;
        try
        {
            var res = await CleanerService.CleanAsync(selected, CreateProgress());
            long life = MigrationAndSpaceService.AddLifetimeFreedBytes(res.FreedBytes);
            TxtFooterLeft.Text = pl
                ? $"Łącznie zwolniono: {life / (1024.0 * 1024.0):0.0} MB • Portable .NET 4.8"
                : $"Lifetime freed: {life / (1024.0 * 1024.0):0.0} MB • Portable .NET 4.8";
            GridCleaner.Items.Refresh();
            UpdateReclaimBadge();
            UpdateCleanerBreakdownBar();
            ShowToast(pl
                ? $"Wyczyszczono {res.DeletedFiles:N0} plików (+{res.FreedBytes / (1024.0 * 1024.0):0.0} MB)."
                : $"Cleaned {res.DeletedFiles:N0} files (+{res.FreedBytes / (1024.0 * 1024.0):0.0} MB).");
        }
        finally { BtnCleanHeader.IsEnabled = true; }
    }

    private void BtnSelectSafe_Click(object sender, RoutedEventArgs e) { foreach (var c in _cleanItems) c.IsSelected = c.RiskLevel == "Safe"; GridCleaner.Items.Refresh(); UpdateReclaimBadge(); }
    private void BtnSelectAllClean_Click(object sender, RoutedEventArgs e) { foreach (var c in _cleanItems) c.IsSelected = true; GridCleaner.Items.Refresh(); UpdateReclaimBadge(); }
    private void BtnClearClean_Click(object sender, RoutedEventArgs e) { foreach (var c in _cleanItems) c.IsSelected = false; GridCleaner.Items.Refresh(); UpdateReclaimBadge(); }

    // Cleaner ContextMenu
    private void MiCleanToggle_Click(object sender, RoutedEventArgs e)
    {
        if (GridCleaner.SelectedItem is CleanCategoryItem c) { c.IsSelected = !c.IsSelected; GridCleaner.Items.Refresh(); UpdateReclaimBadge(); }
    }
    private async void MiCleanOnlyThis_Click(object sender, RoutedEventArgs e)
    {
        if (GridCleaner.SelectedItem is CleanCategoryItem c) await CleanCategoriesAsync(new List<CleanCategoryItem> { c });
    }
    private void MiCleanOpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (GridCleaner.SelectedItem is not CleanCategoryItem c) return;
        string? p = c.Paths.FirstOrDefault(Directory.Exists);
        if (p != null) try { Process.Start("explorer.exe", $"\"{p}\""); } catch { }
    }
    private void MiCleanCopyDesc_Click(object sender, RoutedEventArgs e)
    {
        if (GridCleaner.SelectedItem is CleanCategoryItem c)
        {
            try { System.Windows.Clipboard.SetText($"{c.Name} ({c.SizeDisplay}) — {c.Description}"); ShowToast(LocalizationService.CurrentCode == "pl" ? "Skopiowano opis kategorii." : "Copied category details."); } catch { }
        }
    }

    // DUPLICATES
    private void BtnBrowseDupFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = TxtDupFolder.Text };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) TxtDupFolder.Text = dlg.SelectedPath;
    }

    private async Task RunFindDuplicatesAsync(string folder)
    {
        var ct = BeginOp();
        try
        {
            _duplicates = await DuplicateFinderService.FindDuplicatesAsync(folder, 1024, CreateProgress(), ct);
            bool pl = LocalizationService.CurrentCode == "pl";
            foreach (var d in _duplicates) d.RoleText = d.IsOriginal ? (pl ? "Zachowaj (najnowszy)" : "Keep (Newest)") : (pl ? "Duplikat" : "Duplicate");
            ApplyDupesFilter();
            ShowToast(pl ? $"Znaleziono {_duplicates.Count(d => !d.IsOriginal)} duplikatów." : $"Found {_duplicates.Count(d => !d.IsOriginal)} duplicate(s).");
        }
        finally { EndOp(); }
    }

    private async void BtnFindDuplicates_Click(object sender, RoutedEventArgs e) => await RunFindDuplicatesAsync(TxtDupFolder.Text.Trim());

    private async void BtnFindDuplicatesEverywhere_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        var drives = string.Join(", ", DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).Select(d => d.Name));
        if (MessageBox.Show(
            pl ? $"Przeskanować wszystkie dyski lokalne ({drives}) w poszukiwaniu duplikatów?\n\nFoldery systemowe (Windows, Program Files, AppData, node_modules, .git) zostaną bezpiecznie pominięte. Możesz przerwać skan w dowolnej chwili przyciskiem 'Anuluj' (lub Esc)."
               : $"Scan all local fixed drives ({drives}) for duplicates?\n\nSystem folders (Windows, Program Files, AppData, node_modules, .git) are safely skipped. You can stop anytime with 'Cancel' (or Esc).",
            pl ? "Szukaj duplikatów wszędzie" : "Find Duplicates Everywhere",
            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        var ct = BeginOp();
        try
        {
            TxtDupFolder.Text = pl ? $"Wszystkie dyski ({drives})" : $"All local drives ({drives})";
            _duplicates = await DuplicateFinderService.FindDuplicatesEverywhereAsync(1024, CreateProgress(), ct);
            foreach (var d in _duplicates) d.RoleText = d.IsOriginal ? (pl ? "Zachowaj (najnowszy)" : "Keep (Newest)") : (pl ? "Duplikat" : "Duplicate");
            ApplyDupesFilter();
            ShowToast(pl ? $"Znaleziono {_duplicates.Count(d => !d.IsOriginal)} duplikatów na wszystkich dyskach." : $"Found {_duplicates.Count(d => !d.IsOriginal)} duplicate(s) across all drives.");
        }
        finally { EndOp(); }
    }

    private async void BtnFindSimilarPhotos_Click(object sender, RoutedEventArgs e)
    {
        _duplicates = await SimilarPhotosService.FindSimilarPhotosAsync(TxtDupFolder.Text.Trim(), 6, CreateProgress());
        bool pl = LocalizationService.CurrentCode == "pl";
        foreach (var d in _duplicates) d.RoleText = d.IsOriginal ? (pl ? "Zachowaj" : "Keep") : (pl ? "Podobne" : "Similar");
        ApplyDupesFilter();
    }

    private void TxtFilterDupes_TextChanged(object sender, TextChangedEventArgs e) => ApplyDupesFilter();

    private void ApplyDupesFilter()
    {
        string q = TxtFilterDupes?.Text.Trim() ?? "";
        if (string.IsNullOrEmpty(q)) GridDuplicates.ItemsSource = _duplicates;
        else GridDuplicates.ItemsSource = _duplicates.Where(d =>
            d.FileName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
            d.FolderPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
    }

    private void GridDuplicates_MouseDoubleClick(object sender, MouseButtonEventArgs e) => BtnPreviewDuplicate_Click(sender, e);

    private void BtnDeleteDuplicates_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        var sel = _duplicates.Where(d => d.IsSelected).ToList();
        if (sel.Count == 0) { ShowToast(pl ? "Brak zaznaczonych duplikatów." : "No duplicate files selected."); return; }
        if (MessageBox.Show(pl ? $"Przenieść {sel.Count} zaznaczonych duplikatów do Kosza?" : $"Move {sel.Count} selected duplicate file(s) to the Recycle Bin?", pl ? "Potwierdź" : "Confirm Move", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        var res = DuplicateFinderService.MoveToRecycleBin(sel);
        _duplicates = _duplicates.Where(d => File.Exists(d.FullPath)).ToList();
        ApplyDupesFilter();
        ShowToast(pl ? $"Do Kosza: {res.Deleted} plików ({res.FreedBytes / (1024.0 * 1024.0):0.0} MB)." : $"Moved {res.Deleted} file(s) to Recycle Bin ({res.FreedBytes / (1024.0 * 1024.0):0.0} MB).");
    }

    // Duplicates ContextMenu
    private void MiDupOpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (GridDuplicates.SelectedItem is DuplicateFileItem d && File.Exists(d.FullPath))
            try { Process.Start("explorer.exe", $"/select,\"{d.FullPath}\""); } catch { }
    }
    private void MiDupSelectGroup_Click(object sender, RoutedEventArgs e)
    {
        if (GridDuplicates.SelectedItem is not DuplicateFileItem d) return;
        foreach (var it in _duplicates.Where(x => x.GroupId == d.GroupId)) it.IsSelected = !it.IsOriginal;
        GridDuplicates.Items.Refresh();
    }
    private void MiDupCopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (GridDuplicates.SelectedItem is DuplicateFileItem d)
            try { System.Windows.Clipboard.SetText(d.FullPath); ShowToast(LocalizationService.CurrentCode == "pl" ? "Skopiowano ścieżkę." : "Copied path."); } catch { }
    }

    // SMART ORGANIZER
    private void BtnQuickOrgFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button b && b.Tag is string tag)
        {
            string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            TxtOrgFolder.Text = tag switch
            {
                "Desktop" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "Downloads" => Path.Combine(user, "Downloads"),
                _ => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };
            PreviewOrganize();
        }
    }

    private void BtnBrowseOrgFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = TxtOrgFolder.Text };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) { TxtOrgFolder.Text = dlg.SelectedPath; PreviewOrganize(); }
    }

    private void PreviewOrganize()
    {
        string folder = TxtOrgFolder.Text.Trim();
        _orgPlan = SmartOrganizerService.BuildOrganizePlan(folder);
        _renamePlan = SmartOrganizerService.BuildSmartRenamePlan(folder);
        GridOrganize.ItemsSource = _orgPlan;
        GridRename.ItemsSource = _renamePlan;
        TxtProgressStatus.Text = LocalizationService.CurrentCode == "pl"
            ? $"Podgląd: {_orgPlan.Count} plików do segregacji, {_renamePlan.Count} propozycji zmiany nazw."
            : $"Preview: {_orgPlan.Count} file(s) to sort, {_renamePlan.Count} rename suggestions.";
        BarProgress.Value = 100;
        TxtProgressPct.Text = "100%";
    }

    private void BtnPreviewOrganize_Click(object sender, RoutedEventArgs e) => PreviewOrganize();

    private void BtnApplyOrganize_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        int moved = SmartOrganizerService.ApplyOrganizePlan(_orgPlan);
        ShowToast(pl ? $"Uporządkowano {moved} plików." : $"Organized {moved} file(s).", pl ? "Cofnij" : "Undo", () => { SmartOrganizerService.UndoLastAction(); PreviewOrganize(); });
        PreviewOrganize();
    }

    private void BtnApplySmartRename_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        int renamed = SmartOrganizerService.ApplySmartRenames(_renamePlan);
        ShowToast(pl ? $"Zmieniono nazwę {renamed} plików." : $"Renamed {renamed} file(s).");
        PreviewOrganize();
    }

    private void BtnUndoOrganize_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        int restored = SmartOrganizerService.UndoLastAction();
        ShowToast(restored > 0
            ? (pl ? $"Przywrócono {restored} plików." : $"Restored {restored} file(s).")
            : (pl ? "Brak dziennika do cofnięcia." : "No undo journal found."));
        PreviewOrganize();
    }

    // Organizer ContextMenus
    private void MiOrgPreview_Click(object sender, RoutedEventArgs e)
    {
        if (GridOrganize.SelectedItem is OrganizePlanItem it && File.Exists(it.SourcePath)) PowerToolsService.ShowQuickPreview(this, it.SourcePath);
    }
    private void MiOrgOpen_Click(object sender, RoutedEventArgs e)
    {
        if (GridOrganize.SelectedItem is OrganizePlanItem it && File.Exists(it.SourcePath))
            try { Process.Start("explorer.exe", $"/select,\"{it.SourcePath}\""); } catch { }
    }
    private void MiOrgSkip_Click(object sender, RoutedEventArgs e)
    {
        if (GridOrganize.SelectedItem is OrganizePlanItem it) { it.IsSelected = !it.IsSelected; GridOrganize.Items.Refresh(); }
    }
    private void MiOrgCopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (GridOrganize.SelectedItem is OrganizePlanItem it)
            try { System.Windows.Clipboard.SetText(it.SourcePath); ShowToast(LocalizationService.CurrentCode == "pl" ? "Skopiowano ścieżkę." : "Copied path."); } catch { }
    }
    private void MiRenPreview_Click(object sender, RoutedEventArgs e)
    {
        if (GridRename.SelectedItem is SmartRenameItem it && File.Exists(it.FullPath)) PowerToolsService.ShowQuickPreview(this, it.FullPath);
    }
    private void MiRenEdit_Click(object sender, RoutedEventArgs e)
    {
        if (GridRename.SelectedItem is not SmartRenameItem it) return;
        string? edited = PromptText(LocalizationService.CurrentCode == "pl" ? "Nowa nazwa pliku" : "New file name", it.SuggestedName);
        if (!string.IsNullOrWhiteSpace(edited)) { it.SuggestedName = edited!.Trim(); GridRename.Items.Refresh(); }
    }
    private void MiRenOpen_Click(object sender, RoutedEventArgs e)
    {
        if (GridRename.SelectedItem is SmartRenameItem it && File.Exists(it.FullPath))
            try { Process.Start("explorer.exe", $"/select,\"{it.FullPath}\""); } catch { }
    }
    private void MiRenSkip_Click(object sender, RoutedEventArgs e)
    {
        if (GridRename.SelectedItem is SmartRenameItem it) { it.IsSelected = !it.IsSelected; GridRename.Items.Refresh(); }
    }

    // BACKUP VAULT
    private void BtnPickBackupDest_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = TxtBackupDest.Text };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) TxtBackupDest.Text = dlg.SelectedPath;
    }

    private void UpdateBackupSizeRatios()
    {
        long max = _backupOptions.Count > 0 ? Math.Max(1, _backupOptions.Max(o => o.TotalBytes)) : 1;
        foreach (var o in _backupOptions) o.SizeRatio = o.TotalBytes > 0 ? Math.Max(2, (o.TotalBytes * 100.0) / max) : 0;
    }

    private async void BtnCalcBackupSizes_Click(object sender, RoutedEventArgs e)
    {
        TxtProgressStatus.Text = LocalizationService.CurrentCode == "pl" ? "Obliczanie rozmiarów folderów..." : "Calculating user folder sizes...";
        await BackupVaultService.CalculateSizesAsync(_backupOptions);
        UpdateBackupSizeRatios();
        GridBackupFolders.Items.Refresh();
        TxtProgressStatus.Text = $"Total selected: {_backupOptions.Where(o => o.IsSelected).Sum(o => o.TotalBytes) / (1024.0 * 1024.0):0.0} MB";
    }

    private async void BtnRunBackup_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        var sel = _backupOptions.Where(o => o.IsSelected).ToList();
        if (sel.Count == 0) { ShowToast(pl ? "Wybierz przynajmniej jeden folder." : "Select at least one folder to back up."); return; }
        var res = await BackupVaultService.RunBackupAsync(sel, TxtBackupDest.Text.Trim(), ChkIncludeBookmarks.IsChecked == true, ChkIncremental.IsChecked == true, CreateProgress(), ChkExcludeJunk.IsChecked == true ? VaultProService.DefaultExcludePatterns : null);
        ShowToast(pl ? $"Backup gotowy: {res.CopiedFiles:N0} plików." : $"Backup complete: {res.CopiedFiles:N0} files.",
            pl ? "Otwórz" : "Open", () => { try { Process.Start("explorer.exe", $"\"{res.BackupPath}\""); } catch { } });
    }

    private async void BtnSaveBackupZip_Click(object sender, RoutedEventArgs e)
    {
        var sel = _backupOptions.Where(o => o.IsSelected).ToList();
        if (sel.Count == 0) { ShowToast(LocalizationService.CurrentCode == "pl" ? "Wybierz najpierw folder." : "Select at least one folder first."); return; }
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP Archive (*.zip)|*.zip", FileName = $"TidyVault_Backup_{DateTime.Now:yyyyMMdd_HHmm}.zip" };
        if (dlg.ShowDialog() != true) return;
        string tempStage = Path.Combine(Path.GetTempPath(), $"TidyVault_Stage_{Guid.NewGuid():N}");
        try
        {
            var res = await BackupVaultService.RunBackupAsync(sel, tempStage, ChkIncludeBookmarks.IsChecked == true, false, CreateProgress());
            TxtProgressStatus.Text = "Compressing ZIP archive...";
            await BackupVaultService.CreateZipFromFolderAsync(res.BackupPath, dlg.FileName);
            TxtProgressStatus.Text = $"Saved ZIP: {Path.GetFileName(dlg.FileName)}";
            ShowToast($"ZIP saved: {Path.GetFileName(dlg.FileName)}");
        }
        finally
        {
            try { if (Directory.Exists(tempStage)) Directory.Delete(tempStage, true); } catch { }
        }
    }

    private async void BtnRestoreBackup_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { Description = "Select a TidyVault_Backup_* folder to restore" };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        var res = await BackupVaultService.RestoreBackupAsync(dlg.SelectedPath, CreateProgress());
        ShowToast($"Restored {res.RestoredFiles:N0} file(s), skipped {res.Skipped:N0}.");
    }

    private void BtnOpenBackupDest_Click(object sender, RoutedEventArgs e)
    {
        string d = TxtBackupDest.Text.Trim();
        try { Directory.CreateDirectory(d); Process.Start("explorer.exe", d); } catch { }
    }

    private void BtnAddCustomBackupFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { Description = "Choose any custom folder (on any drive) to include in backup" };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        string path = dlg.SelectedPath;
        if (_backupOptions.Any(o => o.SourcePath.Equals(path, StringComparison.OrdinalIgnoreCase))) return;
        _backupOptions.Add(new BackupFolderOption { Name = Path.GetFileName(path.TrimEnd('\\')) is string n && n.Length > 0 ? n : path.Replace(":\\", "_Drive"), SourcePath = path, IsSelected = true });
        GridBackupFolders.Items.Refresh();
        ShowToast($"Added: {Path.GetFileName(path)}");
    }

    // Backup ContextMenu
    private void MiBakOpen_Click(object sender, RoutedEventArgs e)
    {
        if (GridBackupFolders.SelectedItem is BackupFolderOption o && Directory.Exists(o.SourcePath))
            try { Process.Start("explorer.exe", $"\"{o.SourcePath}\""); } catch { }
    }
    private async void MiBakCalcOne_Click(object sender, RoutedEventArgs e)
    {
        if (GridBackupFolders.SelectedItem is not BackupFolderOption o) return;
        await BackupVaultService.CalculateSizesAsync(new List<BackupFolderOption> { o });
        UpdateBackupSizeRatios();
        GridBackupFolders.Items.Refresh();
        ShowToast($"{o.Name}: {o.SizeDisplay}");
    }
    private void MiBakCopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (GridBackupFolders.SelectedItem is BackupFolderOption o)
            try { System.Windows.Clipboard.SetText(o.SourcePath); ShowToast(LocalizationService.CurrentCode == "pl" ? "Skopiowano ścieżkę." : "Copied path."); } catch { }
    }
    private void MiBakRemove_Click(object sender, RoutedEventArgs e)
    {
        if (GridBackupFolders.SelectedItem is BackupFolderOption o)
        {
            _backupOptions.Remove(o);
            GridBackupFolders.Items.Refresh();
        }
    }

    private void BtnDismCleanup_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Run DISM /Online /Cleanup-Image /StartComponentCleanup as Administrator?\nThis removes superseded Windows Update components safely.", "DISM Cleanup", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { Process.Start(new ProcessStartInfo("cmd.exe", "/k DISM /Online /Cleanup-Image /StartComponentCleanup") { UseShellExecute = true, Verb = "runas" }); }
        catch (Exception ex) { TxtProgressStatus.Text = ex.Message; }
    }

    // INSTALLED APPS & WINGET
    private async void BtnScanApps_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        TxtProgressStatus.Text = pl ? "Skanowanie zainstalowanych aplikacji..." : "Scanning installed applications...";
        _installedApps = await MigrationAndSpaceService.GetInstalledAppsAsync();
        ApplyAppsFilter();
        TxtAppsHeader.Text = pl ? $"Zainstalowane aplikacje ({_installedApps.Count})" : $"Installed Applications ({_installedApps.Count} apps)";
        TxtProgressStatus.Text = pl ? $"Znaleziono {_installedApps.Count} aplikacji." : $"Found {_installedApps.Count} installed application(s).";
    }

    private void TxtFilterApps_TextChanged(object sender, TextChangedEventArgs e) => ApplyAppsFilter();

    private void ApplyAppsFilter()
    {
        string q = TxtFilterApps?.Text.Trim() ?? "";
        if (string.IsNullOrEmpty(q)) GridApps.ItemsSource = _installedApps;
        else GridApps.ItemsSource = _installedApps.Where(a =>
            a.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
            a.Publisher.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
    }

    // Apps ContextMenu
    private void MiAppOpen_Click(object sender, RoutedEventArgs e)
    {
        if (GridApps.SelectedItem is InstalledAppItem a && !string.IsNullOrWhiteSpace(a.InstallLocation) && Directory.Exists(a.InstallLocation))
            try { Process.Start("explorer.exe", $"\"{a.InstallLocation}\""); } catch { }
        else ShowToast(LocalizationService.CurrentCode == "pl" ? "Brak ścieżki instalacji w rejestrze." : "No install location registered.");
    }
    private void MiAppGoogle_Click(object sender, RoutedEventArgs e)
    {
        if (GridApps.SelectedItem is not InstalledAppItem a) return;
        try { Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(a.Name + " " + a.Publisher + " Windows")}") { UseShellExecute = true }); } catch { }
    }
    private void MiAppCopy_Click(object sender, RoutedEventArgs e)
    {
        if (GridApps.SelectedItem is InstalledAppItem a)
            try { System.Windows.Clipboard.SetText($"{a.Name} {a.Version} ({a.Publisher})"); ShowToast(LocalizationService.CurrentCode == "pl" ? "Skopiowano nazwę aplikacji." : "Copied app name & version."); } catch { }
    }
    private void MiAppUninstall_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        if (GridApps.SelectedItem is not InstalledAppItem a || string.IsNullOrWhiteSpace(a.UninstallString))
        {
            ShowToast(pl ? "Brak deinstalatora dla tej aplikacji." : "No uninstaller found for this app.");
            return;
        }
        if (MessageBox.Show(pl ? $"Uruchomić deinstalator dla:\n{a.Name}?" : $"Launch uninstaller for:\n{a.Name}?", pl ? "Odinstaluj" : "Uninstall", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { Process.Start(new ProcessStartInfo("cmd.exe", $"/c {a.UninstallString}") { UseShellExecute = true, CreateNoWindow = true }); }
        catch (Exception ex) { ShowToast(ex.Message); }
    }

    private void BtnExportAppsCsv_Click(object sender, RoutedEventArgs e)
    {
        if (_installedApps.Count == 0) { ShowToast(LocalizationService.CurrentCode == "pl" ? "Najpierw zeskanuj aplikacje." : "Click 'Scan Apps' first."); return; }
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"installed_apps_{DateTime.Now:yyyyMMdd}.csv" };
        if (dlg.ShowDialog() != true) return;
        MigrationAndSpaceService.ExportAppsCsv(dlg.FileName, _installedApps);
        ShowToast($"CSV saved: {Path.GetFileName(dlg.FileName)}");
    }

    private async void BtnExportWinget_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Winget JSON (*.json)|*.json", FileName = $"winget_apps_{DateTime.Now:yyyyMMdd}.json" };
        if (dlg.ShowDialog() != true) return;
        TxtProgressStatus.Text = "Running winget export (may take ~10 s)...";
        var res = await MigrationAndSpaceService.ExportWingetAsync(dlg.FileName);
        TxtProgressStatus.Text = res.Ok ? "Winget export complete." : res.Message;
        ShowToast(res.Ok ? "Winget export complete." : res.Message);
    }

    private void BtnImportWinget_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Winget JSON (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        MigrationAndSpaceService.LaunchWingetImport(dlg.FileName);
    }

    // LARGEST FILES & SPACE
    private void BtnMoreSpace_Click(object sender, RoutedEventArgs e)
    {
        CtxMoreSpace.PlacementTarget = BtnMoreSpace;
        CtxMoreSpace.IsOpen = true;
    }

    private void BtnPickSpaceFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = _spaceTargetFolder };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            _spaceTargetFolder = dlg.SelectedPath;
            TxtSpaceHeader.Text = $"Largest Files Analyzer — {_spaceTargetFolder}";
        }
    }

    private async Task RunFindLargestAsync(string folder)
    {
        var ct = BeginOp();
        try
        {
            _largeFiles = await MigrationAndSpaceService.FindLargestFilesAsync(folder, 50, CreateProgress(), ct);
            ApplySpaceFilter();
        }
        finally { EndOp(); }
    }

    private async void BtnFindLargest_Click(object sender, RoutedEventArgs e) => await RunFindLargestAsync(_spaceTargetFolder);

    private void TxtFilterSpace_TextChanged(object sender, TextChangedEventArgs e) => ApplySpaceFilter();

    private void ApplySpaceFilter()
    {
        long max = _largeFiles.Count > 0 ? Math.Max(1, _largeFiles.Max(x => x.SizeBytes)) : 1;
        foreach (var it in _largeFiles) it.SizeRatio = it.SizeBytes > 0 ? Math.Max(2, (it.SizeBytes * 100.0) / max) : 0;

        string q = TxtFilterSpace?.Text.Trim() ?? "";
        if (string.IsNullOrEmpty(q)) GridLargeFiles.ItemsSource = _largeFiles;
        else GridLargeFiles.ItemsSource = _largeFiles.Where(f =>
            f.FileName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
            f.FullPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
    }

    private void BtnOpenLargeFile_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) return;
        try
        {
            if (File.Exists(item.FullPath)) Process.Start("explorer.exe", $"/select,\"{item.FullPath}\"");
            else if (Directory.Exists(item.FullPath)) Process.Start("explorer.exe", $"\"{item.FullPath}\"");
        }
        catch { }
    }

    private void GridLargeFiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) return;
        bool pl = LocalizationService.CurrentCode == "pl";
        int days = Math.Max(0, (int)(DateTime.Now - item.Modified).TotalDays);
        string ageText = days >= 365
            ? (pl ? $"{days / 365.0:0.0} roku temu" : $"{days / 365.0:0.0} year(s) ago")
            : (pl ? $"{days} dni temu" : $"{days} day(s) ago");

        TxtSpaceAdvice.Text = days > 365
            ? (pl ? $"🟢 {item.FileName} ({item.SizeDisplay}) • Niezmieniany od {ageText}. Prawdopodobnie stara pozostałość — możesz bezpiecznie przenieść do Kosza."
                  : $"🟢 {item.FileName} ({item.SizeDisplay}) • Untouched for {ageText}. Likely safe leftover — move to Recycle Bin (recoverable).")
            : days > 90
                ? (pl ? $"🟡 {item.FileName} ({item.SizeDisplay}) • Ostatnia zmiana: {ageText}. Sprawdź zawartość przed usunięciem."
                      : $"🟡 {item.FileName} ({item.SizeDisplay}) • Last changed {ageText}. Inspect contents before deleting.")
                : (pl ? $"⚠ {item.FileName} ({item.SizeDisplay}) • Niedawno używany ({ageText})! Zweryfikuj, czy nie należy do aktywnej aplikacji."
                      : $"⚠ {item.FileName} ({item.SizeDisplay}) • Recently modified ({ageText})! Verify it's not used by an active app.");
    }

    private void BtnRecycleSpaceItem_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) { ShowToast(pl ? "Wybierz element z listy." : "Select an item first."); return; }
        bool isDir = Directory.Exists(item.FullPath);
        if (!isDir && !File.Exists(item.FullPath)) return;

        string prompt = pl
            ? $"Przenieść {(isDir ? "cały folder" : "plik")} do Kosza (możesz go później przywrócić)?\n\n{item.FileName} ({item.SizeDisplay})\n{item.FullPath}"
            : $"Move {(isDir ? "folder" : "file")} to Recycle Bin (recoverable)?\n\n{item.FileName} ({item.SizeDisplay})\n{item.FullPath}";
        if (MessageBox.Show(prompt, pl ? "Przenieś do Kosza" : "Move to Recycle Bin", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        try
        {
            if (isDir) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(item.FullPath, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            else Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(item.FullPath, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);

            long life = MigrationAndSpaceService.AddLifetimeFreedBytes(item.SizeBytes);
            TxtFooterLeft.Text = pl ? $"Łącznie zwolniono: {life / (1024.0 * 1024.0):0.0} MB • Portable .NET 4.8" : $"Lifetime freed: {life / (1024.0 * 1024.0):0.0} MB • Portable .NET 4.8";
            _largeFiles.Remove(item);
            ApplySpaceFilter();
            ShowToast(pl ? $"W Koszu: {item.FileName} ({item.SizeDisplay})" : $"Moved to Recycle Bin: {item.FileName} ({item.SizeDisplay})");
        }
        catch (Exception ex) { ShowToast(ex.Message); }
    }

    private void BtnGoogleSpaceItem_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) return;
        string q = $"{item.FileName} AppData Roaming Windows safe to delete";
        try { Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(q)}") { UseShellExecute = true }); } catch { }
    }

    private void GridLargeFiles_MouseDoubleClick(object sender, MouseButtonEventArgs e) => BtnInspectSpaceItem_Click(sender, e);

    private void BtnInspectSpaceItem_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) return;
        bool pl = LocalizationService.CurrentCode == "pl";
        string? action = PowerToolsService.ShowFolderInspector(this, item.FullPath, pl);
        switch (action)
        {
            case "open": BtnOpenLargeFile_Click(sender, e); break;
            case "google": BtnGoogleSpaceItem_Click(sender, e); break;
            case "quarantine": BtnQuarantineSpaceItem_Click(sender, e); break;
            case "recycle": BtnRecycleSpaceItem_Click(sender, e); break;
        }
    }

    private void BtnCopySpacePath_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is LargeFileItem item)
            try { System.Windows.Clipboard.SetText(item.FullPath); ShowToast(LocalizationService.CurrentCode == "pl" ? "Skopiowano ścieżkę." : "Copied full path."); } catch { }
    }

    private void BtnQuarantineSpaceItem_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) return;
        if (Directory.Exists(item.FullPath))
        {
            try
            {
                string destDir = Path.Combine(PowerToolsService.QuarantineRoot, DateTime.Now.ToString("yyyy-MM-dd"), item.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(destDir)!);
                Directory.Move(item.FullPath, destDir);
                _largeFiles.Remove(item);
                ApplySpaceFilter();
                ShowToast(pl ? $"W Kwarantannie: {item.FileName}" : $"Quarantined: {item.FileName}",
                    pl ? "Otwórz" : "Open", () => { try { Process.Start("explorer.exe", $"\"{Path.GetDirectoryName(destDir)}\""); } catch { } });
            }
            catch (Exception ex) { ShowToast(ex.Message); }
        }
        else if (File.Exists(item.FullPath))
        {
            var res = PowerToolsService.MoveToQuarantine(new[] { item.FullPath });
            _largeFiles.Remove(item);
            ApplySpaceFilter();
            ShowToast(pl ? $"W Kwarantannie: {res.Moved}" : $"Quarantined: {res.Moved}");
        }
    }

    private async void BtnCleanEmptyDirs_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show($"Remove all empty subfolders inside:\n{_spaceTargetFolder}?", "Remove Empty Folders", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        int removed = await MigrationAndSpaceService.CleanEmptyFoldersAsync(_spaceTargetFolder);
        ShowToast(LocalizationService.CurrentCode == "pl" ? $"Usunięto {removed} pustych folderów." : $"Removed {removed} empty folder(s).");
    }

    private async void BtnCleanBrokenShortcuts_Click(object sender, RoutedEventArgs e)
    {
        var res = await BrokenShortcutService.CleanBrokenShortcutsAsync();
        ShowToast(LocalizationService.CurrentCode == "pl"
            ? $"Uszkodzone skróty: {res.Removed}/{res.Scanned} przeniesiono do Kosza."
            : $"Broken shortcuts: {res.Removed}/{res.Scanned} moved to Recycle Bin.");
    }

    private async void BtnCleanOldInstallers_Click(object sender, RoutedEventArgs e)
    {
        string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var res = await DiskProService.CleanOldInstallersAsync(dl, 30);
        ShowToast(LocalizationService.CurrentCode == "pl"
            ? $"Stare instalatory: {res.Moved} do Kosza (+{res.FreedBytes / (1024.0 * 1024.0):0.0} MB)."
            : $"Old installers: {res.Moved} recycled (+{res.FreedBytes / (1024.0 * 1024.0):0.0} MB).");
    }

    private void BtnPreviewPhotoDates_Click(object sender, RoutedEventArgs e)
    {
        _orgPlan = DiskProService.BuildPhotoDatePlan(TxtOrgFolder.Text.Trim());
        GridOrganize.ItemsSource = _orgPlan;
        TxtProgressStatus.Text = $"EXIF Photo Plan: {_orgPlan.Count} photo(s) mapped to YYYY/YYYY-MM folders.";
    }

    private async void BtnEncryptBackup_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP Archive (*.zip)|*.zip" };
        if (dlg.ShowDialog() != true) return;
        string? pw = PromptPassword("Enter AES-256 encryption password:");
        if (string.IsNullOrWhiteSpace(pw)) return;
        string outPath = dlg.FileName + ".tvenc";
        await VaultProService.EncryptFileAes256Async(dlg.FileName, outPath, pw!);
        ShowToast($"Encrypted: {Path.GetFileName(outPath)}");
    }

    private async void BtnVerifyBackup_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { Description = "Select a TidyVault backup folder containing manifest.csv" };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        var res = await VaultProService.VerifyBackupIntegrityAsync(dlg.SelectedPath);
        ShowToast($"Integrity: {res.Verified} OK, {res.Missing} missing, {res.SizeMismatch} mismatch");
    }

    private async void BtnExportMigrationHtml_Click(object sender, RoutedEventArgs e)
    {
        if (_installedApps.Count == 0) _installedApps = await MigrationAndSpaceService.GetInstalledAppsAsync();
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "HTML Report (*.html)|*.html", FileName = $"migration_checklist_{DateTime.Now:yyyyMMdd}.html" };
        if (dlg.ShowDialog() != true) return;
        VaultProService.ExportMigrationChecklistHtml(dlg.FileName, _backupOptions, _installedApps, TxtBackupDest.Text.Trim());
        try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
    }

    private async void BtnFindTopFolders_Click(object sender, RoutedEventArgs e)
    {
        TxtProgressStatus.Text = $"Analyzing heaviest subfolders in {_spaceTargetFolder}...";
        _largeFiles = await DiskProService.GetTopFoldersAsync(_spaceTargetFolder, 20);
        ApplySpaceFilter();
        TxtProgressStatus.Text = $"Found top {_largeFiles.Count} heaviest folder(s).";
    }

    private async void BtnFindOrphanAppData_Click(object sender, RoutedEventArgs e)
    {
        if (_installedApps.Count == 0) _installedApps = await MigrationAndSpaceService.GetInstalledAppsAsync();
        TxtProgressStatus.Text = "Scanning AppData for potential orphaned folders...";
        _largeFiles = await DiskProService.FindOrphanedAppDataAsync(_installedApps);
        ApplySpaceFilter();
        TxtProgressStatus.Text = $"Found {_largeFiles.Count} potential AppData leftover folder(s).";
    }

    private void BtnToTray_Click(object sender, RoutedEventArgs e) { Hide(); ShowInTaskbar = false; }

    private void BtnPreviewDuplicate_Click(object sender, RoutedEventArgs e)
    {
        if (GridDuplicates.SelectedItem is DuplicateFileItem item)
            PowerToolsService.ShowQuickPreview(this, item.FullPath);
    }

    private void BtnQuarantineDuplicates_Click(object sender, RoutedEventArgs e)
    {
        var sel = _duplicates.Where(d => d.IsSelected).Select(d => d.FullPath).ToList();
        if (sel.Count == 0) { ShowToast(LocalizationService.CurrentCode == "pl" ? "Zaznacz najpierw pliki." : "Select files first."); return; }
        var res = PowerToolsService.MoveToQuarantine(sel);
        _duplicates = _duplicates.Where(d => File.Exists(d.FullPath)).ToList();
        ApplyDupesFilter();
        ShowToast($"Quarantined {res.Moved} file(s).");
    }

    private void BtnRestoreQuarantine_Click(object sender, RoutedEventArgs e)
    {
        int restored = PowerToolsService.RestoreLatestQuarantine();
        ShowToast($"Restored {restored} file(s) from latest quarantine.");
    }

    private void BtnBatchRename_Click(object sender, RoutedEventArgs e)
    {
        string prefix = Path.GetFileName(TxtOrgFolder.Text.Trim().TrimEnd('\\'));
        _renamePlan = PowerToolsService.BuildBatchRenamePlan(TxtOrgFolder.Text.Trim(), string.IsNullOrWhiteSpace(prefix) ? "File" : prefix);
        GridRename.ItemsSource = _renamePlan;
        TxtProgressStatus.Text = $"Batch Rename preview: {_renamePlan.Count} file(s).";
    }

    private async void BtnShrinkImages_Click(object sender, RoutedEventArgs e)
    {
        var res = await PowerToolsService.ShrinkImagesAsync(TxtOrgFolder.Text.Trim(), 1920, 82L);
        ShowToast($"Shrunk {res.Processed} image(s), saved {res.SavedBytes / (1024.0 * 1024.0):0.0} MB.");
    }

    private async void BtnDecryptBackup_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "TidyVault Encrypted (*.tvenc)|*.tvenc" };
        if (dlg.ShowDialog() != true) return;
        string? pw = PromptPassword("Enter AES-256 decryption password:");
        if (string.IsNullOrWhiteSpace(pw)) return;
        string outZip = dlg.FileName.EndsWith(".tvenc", StringComparison.OrdinalIgnoreCase)
            ? dlg.FileName.Substring(0, dlg.FileName.Length - 6)
            : dlg.FileName + ".zip";
        try
        {
            await VaultProService.DecryptFileAes256Async(dlg.FileName, outZip, pw!);
            ShowToast($"Decrypted: {Path.GetFileName(outZip)}");
        }
        catch (Exception ex) { MessageBox.Show($"Decryption failed:\n{ex.Message}", "Decrypt", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void BtnExportWinSettings_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Text Snapshot (*.txt)|*.txt", FileName = $"win_user_settings_{DateTime.Now:yyyyMMdd}.txt" };
        if (dlg.ShowDialog() != true) return;
        PowerToolsService.ExportWindowsUserSettings(dlg.FileName);
        ShowToast($"Settings saved: {Path.GetFileName(dlg.FileName)}");
    }

    private async void BtnShredSelectedFile_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item || !File.Exists(item.FullPath))
        {
            ShowToast(LocalizationService.CurrentCode == "pl" ? "Wybierz pojedynczy plik (nie folder)." : "Select a single file first.");
            return;
        }
        if (MessageBox.Show($"PERMANENTLY shred (cannot be undone!):\n\n{item.FullPath}?", "Secure File Shredder", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await DiskProService.ShredFileAsync(item.FullPath);
        _largeFiles.Remove(item);
        ApplySpaceFilter();
        ShowToast($"Shredded: {item.FileName}");
    }

    private string? PromptPassword(string title)
    {
        string? res = null;
        var win = new Window { Title = title, Width = 340, Height = 155, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this, Background = (Brush)FindResource("BgPopup") };
        var sp = new StackPanel { Margin = new Thickness(16) };
        var pb = new System.Windows.Controls.PasswordBox { FontSize = 13, Padding = new Thickness(6), Background = (Brush)FindResource("BgSurface"), Foreground = (Brush)FindResource("TextPrimary") };
        var ok = new System.Windows.Controls.Button { Content = "OK", IsDefault = true, Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 5, 12, 5), HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Style = (Style)FindResource("PrimaryButton") };
        ok.Click += (_, _) => { res = pb.Password; win.DialogResult = true; };
        sp.Children.Add(pb); sp.Children.Add(ok);
        win.Content = sp;
        return win.ShowDialog() == true ? res : null;
    }

    private string? PromptText(string title, string initial)
    {
        string? res = null;
        var win = new Window { Title = title, Width = 390, Height = 155, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this, Background = (Brush)FindResource("BgPopup") };
        var sp = new StackPanel { Margin = new Thickness(16) };
        var tb = new TextBox { Text = initial, Style = (Style)FindResource("SearchFieldStyle") };
        var ok = new System.Windows.Controls.Button { Content = "OK", IsDefault = true, Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 5, 12, 5), HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Style = (Style)FindResource("PrimaryButton") };
        ok.Click += (_, _) => { res = tb.Text; win.DialogResult = true; };
        sp.Children.Add(tb); sp.Children.Add(ok);
        win.Content = sp;
        tb.SelectAll(); tb.Focus();
        return win.ShowDialog() == true ? res : null;
    }

    // THEME & WINDOW PREFERENCES PERSISTENCE
    private void BtnToggleTheme_Click(object sender, RoutedEventArgs e) => ApplyTheme(!_isLightTheme, save: true);

    private void LoadWindowAndThemePreferences()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in File.ReadAllLines(SettingsPath))
            {
                int eq = raw.IndexOf('=');
                if (eq > 0) map[raw.Substring(0, eq).Trim()] = raw.Substring(eq + 1).Trim();
            }
            if (map.TryGetValue("theme", out var th) && th == "light") ApplyTheme(true, save: false);
            if (map.TryGetValue("width", out var ws) && double.TryParse(ws, out double w) && w >= MinWidth) Width = w;
            if (map.TryGetValue("height", out var hs) && double.TryParse(hs, out double h) && h >= MinHeight) Height = h;
            if (map.TryGetValue("maximized", out var ms) && ms == "1") WindowState = WindowState.Maximized;
            if (map.TryGetValue("tab", out var ts) && int.TryParse(ts, out int ti) && ti >= 0 && ti < MainTabControl.Items.Count) MainTabControl.SelectedIndex = ti;
        }
        catch { }
    }

    private void SavePreferences()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            double w = WindowState == WindowState.Normal ? Width : RestoreBounds.Width;
            double h = WindowState == WindowState.Normal ? Height : RestoreBounds.Height;
            var lines = new[]
            {
                $"theme={(_isLightTheme ? "light" : "dark")}",
                $"width={(int)w}",
                $"height={(int)h}",
                $"maximized={(WindowState == WindowState.Maximized ? "1" : "0")}",
                $"tab={MainTabControl.SelectedIndex}"
            };
            File.WriteAllLines(SettingsPath, lines);
        }
        catch { }
    }

    private void ApplyTheme(bool isLight, bool save)
    {
        _isLightTheme = isLight;
        var res = System.Windows.Application.Current.Resources;
        if (_isLightTheme)
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xF1, 0xF5, 0xF9), Color.FromRgb(0xE2, 0xE8, 0xF0), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF8, 0xFA, 0xFC), 45);
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
            res["BgTabSelected"] = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgPopup"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["BorderHover"] = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7));
            BtnToggleTheme.Content = "☾";
        }
        else
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x08, 0x0E, 0x1C), Color.FromRgb(0x07, 0x0C, 0x17), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x16, 0x21, 0x36), Color.FromRgb(0x10, 0x18, 0x29), 45);
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x52));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0x17, 0x22, 0x35));
            res["BgTabSelected"] = new SolidColorBrush(Color.FromRgb(0x1B, 0x28, 0x40));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0x15, 0x20, 0x36));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0x16, 0x22, 0x35));
            res["BgPopup"] = new SolidColorBrush(Color.FromRgb(0x12, 0x1C, 0x2E));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0x25, 0x34, 0x4E));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["BorderHover"] = new SolidColorBrush(Color.FromRgb(0x3A, 0x52, 0x7A));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x2D, 0x45));
            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
            BtnToggleTheme.Content = "◐";
        }
        if (save) SavePreferences();
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
        e.Handled = true;
    }

    private async Task CaptureScreenshotsAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        await Task.Delay(350);
        SavePng(Path.Combine(outDir, "01-cleaner.png"));

        MainTabControl.SelectedIndex = 1;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "02-duplicates.png"));

        MainTabControl.SelectedIndex = 2;
        PreviewOrganize();
        await Task.Delay(300);
        SavePng(Path.Combine(outDir, "03-organizer.png"));

        MainTabControl.SelectedIndex = 3;
        await Task.Delay(300);
        SavePng(Path.Combine(outDir, "04-backup-vault.png"));

        MainTabControl.SelectedIndex = 4;
        _installedApps = await MigrationAndSpaceService.GetInstalledAppsAsync();
        ApplyAppsFilter();
        TxtAppsHeader.Text = LocalizationService.CurrentCode == "pl"
            ? $"Zainstalowane aplikacje ({_installedApps.Count})"
            : $"Installed Applications ({_installedApps.Count} apps)";
        await Task.Delay(350);
        SavePng(Path.Combine(outDir, "06-apps-space.png"));

        bool origLight = _isLightTheme;
        ApplyTheme(!origLight, save: false);
        MainTabControl.SelectedIndex = 0;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "05-cleaner-light.png"));
        ApplyTheme(origLight, save: false);

        _isExiting = true;
        _tray.Dispose();
        System.Windows.Application.Current.Shutdown();
    }

    private void SavePng(string path)
    {
        UpdateLayout();
        Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
        var rtb = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
        rtb.Render(this);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
