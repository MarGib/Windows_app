using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using TidyVault.Models;
using TidyVault.Services;
using Color = System.Windows.Media.Color;
using FolderBrowserDialog = System.Windows.Forms.FolderBrowserDialog;
using MessageBox = System.Windows.MessageBox;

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

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TidyVault", "settings.ini");

    public MainWindow()
    {
        InitializeComponent();

        CmbLanguage.ItemsSource = LocalizationService.SupportedLanguages;
        CmbLanguage.SelectedValuePath = "Code";
        CmbLanguage.SelectedValue = LocalizationService.CurrentCode;
        ApplyLanguage();
        LocalizationService.LanguageChanged += () => Dispatcher.Invoke(ApplyLanguage);

        var work = SystemParameters.WorkArea;
        if (Width > work.Width - 20) Width = Math.Max(MinWidth, work.Width - 20);
        if (Height > work.Height - 20) Height = Math.Max(MinHeight, work.Height - 20);

        LoadThemePreference();

        _tray.RestoreRequested += () => Dispatcher.Invoke(() => { Show(); ShowInTaskbar = true; if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); });
        _tray.ExitRequested += () => Dispatcher.Invoke(() => { _isExiting = true; _tray.Dispose(); System.Windows.Application.Current.Shutdown(); });
        Closing += (_, e) => { if (!_isExiting) { e.Cancel = true; Hide(); ShowInTaskbar = false; } };
        Closed += (_, _) => _tray.Dispose();

        _cleanItems = CleanerService.BuildDefaultCategories();
        GridCleaner.ItemsSource = _cleanItems;

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        TxtDupFolder.Text = Path.Combine(userProfile, "Downloads");
        TxtOrgFolder.Text = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        TxtBackupDest.Text = BackupVaultService.DetectDefaultBackupDestination();

        _backupOptions = BackupVaultService.GetDefaultFolders();
        GridBackupFolders.ItemsSource = _backupOptions;

        Loaded += async (_, _) =>
        {
            await ScanCleanerAsync();

            var args = Environment.GetCommandLineArgs();
            int capIdx = Array.IndexOf(args, "--capture-screenshots");
            if (capIdx >= 0 && capIdx + 1 < args.Length)
                await CaptureScreenshotsAsync(args[capIdx + 1]);
        };
    }

    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbLanguage.SelectedValue is string code) LocalizationService.SetLanguage(code);
    }

    private void ApplyLanguage()
    {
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
        TxtAppsHeader.Text = LocalizationService.T("AppsTitle");
        BtnScanApps.Content = LocalizationService.T("ScanApps");
        BtnCsvApps.Content = LocalizationService.T("CsvList");
        BtnExportWinget.Content = LocalizationService.T("ExportWinget");
        BtnImportWinget.Content = LocalizationService.T("ImportWinget");
        TxtSpaceHeader.Text = LocalizationService.T("SpaceTitle");
        BtnPickSpace.Content = LocalizationService.T("PickSpace");
        BtnFindTop50.Content = LocalizationService.T("FindTop50");
        BtnOpenLarge.Content = LocalizationService.T("OpenFolder");
        BtnCleanEmpty.Content = LocalizationService.T("RemoveEmpty");
        BtnCleanLnk.Content = LocalizationService.T("CleanLnk");
        TxtFooterLeft.Text = LocalizationService.T("FooterTag");
        RunAuthorPrefix.Text = LocalizationService.T("AuthorPrefix");
        TxtProgressStatus.Text = LocalizationService.T("Ready");
        LocalizeGridHeaders();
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
        BtnShredFile.Content = pl ? "🔥 Niszczarka" : "🔥 Shred File";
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
        try
        {
            await CleanerService.ScanAsync(_cleanItems, CreateProgress());
            GridCleaner.Items.Refresh();
            UpdateReclaimBadge();
            TxtTimestamp.Text = $"Scanned: {DateTime.Now:HH:mm:ss}";
        }
        finally { BtnScanHeader.IsEnabled = true; }
    }

    private void UpdateReclaimBadge()
    {
        long total = _cleanItems.Where(c => c.IsSelected).Sum(c => c.TotalBytes);
        double mb = total / (1024.0 * 1024.0);
        string fmt = mb >= 1024 ? $"{mb / 1024.0:0.00} GB" : $"{mb:0.0} MB";
        TxtReclaimBadge.Text = $"{LocalizationService.T("ReclaimPrefix")}: {fmt}";
        _tray.UpdateTooltip($"TidyVault — {fmt} to clean");
        TxtCleanerSummary.Text = $"Selected: {fmt} across {_cleanItems.Count(c => c.IsSelected)} categories ({_cleanItems.Where(c => c.IsSelected).Sum(c => c.FileCount):N0} files).";
    }

    private async void BtnScanCleaner_Click(object sender, RoutedEventArgs e) => await ScanCleanerAsync();

    private async void BtnCleanSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = _cleanItems.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0) { MessageBox.Show("Select at least one category to clean.", "TidyVault", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        bool hasRisky = selected.Any(c => c.RiskLevel != "Safe");
        string msg = hasRisky
            ? $"Clean {selected.Count} selected categories (includes Caution/Admin items such as Recycle Bin / Prefetch / Windows Update)?"
            : $"Clean {selected.Count} selected Safe cache/temp categories?";
        if (MessageBox.Show(msg, "Confirm Cleaning", MessageBoxButton.YesNo, hasRisky ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        BtnCleanHeader.IsEnabled = false;
        try
        {
            var res = await CleanerService.CleanAsync(selected, CreateProgress());
            long life = MigrationAndSpaceService.AddLifetimeFreedBytes(res.FreedBytes);
            TxtFooterLeft.Text = $"Lifetime freed: {life / (1024.0 * 1024.0):0.0} MB • Portable .NET 4.8";
            GridCleaner.Items.Refresh();
            UpdateReclaimBadge();
            MessageBox.Show($"Deleted {res.DeletedFiles:N0} file(s)\nFreed {res.FreedBytes / (1024.0 * 1024.0):0.0} MB\nSkipped (in use/protected): {res.SkippedFiles:N0}\nLifetime freed: {life / (1024.0 * 1024.0):0.0} MB", "Cleaning Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally { BtnCleanHeader.IsEnabled = true; }
    }

    private void BtnSelectSafe_Click(object sender, RoutedEventArgs e) { foreach (var c in _cleanItems) c.IsSelected = c.RiskLevel == "Safe"; GridCleaner.Items.Refresh(); UpdateReclaimBadge(); }
    private void BtnSelectAllClean_Click(object sender, RoutedEventArgs e) { foreach (var c in _cleanItems) c.IsSelected = true; GridCleaner.Items.Refresh(); UpdateReclaimBadge(); }
    private void BtnClearClean_Click(object sender, RoutedEventArgs e) { foreach (var c in _cleanItems) c.IsSelected = false; GridCleaner.Items.Refresh(); UpdateReclaimBadge(); }

    // DUPLICATES
    private void BtnBrowseDupFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = TxtDupFolder.Text };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) TxtDupFolder.Text = dlg.SelectedPath;
    }

    private async void BtnFindDuplicates_Click(object sender, RoutedEventArgs e)
    {
        _duplicates = await DuplicateFinderService.FindDuplicatesAsync(TxtDupFolder.Text.Trim(), 1024, CreateProgress());
        GridDuplicates.ItemsSource = _duplicates;
    }

    private async void BtnFindSimilarPhotos_Click(object sender, RoutedEventArgs e)
    {
        _duplicates = await SimilarPhotosService.FindSimilarPhotosAsync(TxtDupFolder.Text.Trim(), 6, CreateProgress());
        GridDuplicates.ItemsSource = _duplicates;
    }

    private void BtnDeleteDuplicates_Click(object sender, RoutedEventArgs e)
    {
        var sel = _duplicates.Where(d => d.IsSelected).ToList();
        if (sel.Count == 0) { MessageBox.Show("No duplicate files selected.", "Duplicates", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        if (MessageBox.Show($"Move {sel.Count} selected duplicate file(s) to the Recycle Bin?", "Confirm Move", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        var res = DuplicateFinderService.MoveToRecycleBin(sel);
        _duplicates = _duplicates.Where(d => File.Exists(d.FullPath)).ToList();
        GridDuplicates.ItemsSource = _duplicates;
        MessageBox.Show($"Moved {res.Deleted} file(s) to Recycle Bin ({res.FreedBytes / (1024.0 * 1024.0):0.0} MB).", "Duplicates Cleaned", MessageBoxButton.OK, MessageBoxImage.Information);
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
        TxtProgressStatus.Text = $"Preview: {_orgPlan.Count} file(s) to sort, {_renamePlan.Count} generic name(s) suggested for rename.";
        BarProgress.Value = 100;
        TxtProgressPct.Text = "100%";
    }

    private void BtnPreviewOrganize_Click(object sender, RoutedEventArgs e) => PreviewOrganize();

    private void BtnApplyOrganize_Click(object sender, RoutedEventArgs e)
    {
        int moved = SmartOrganizerService.ApplyOrganizePlan(_orgPlan);
        MessageBox.Show($"Organized {moved} file(s) into category folders.\n(You can click 'Undo Last' anytime to revert.)", "Smart Organizer", MessageBoxButton.OK, MessageBoxImage.Information);
        PreviewOrganize();
    }

    private void BtnApplySmartRename_Click(object sender, RoutedEventArgs e)
    {
        int renamed = SmartOrganizerService.ApplySmartRenames(_renamePlan);
        MessageBox.Show($"Renamed {renamed} file(s) based on file content / EXIF metadata.", "Smart Rename", MessageBoxButton.OK, MessageBoxImage.Information);
        PreviewOrganize();
    }

    private void BtnUndoOrganize_Click(object sender, RoutedEventArgs e)
    {
        int restored = SmartOrganizerService.UndoLastAction();
        MessageBox.Show(restored > 0 ? $"Restored {restored} file(s) to their original locations." : "No undo journal found.", "Undo", MessageBoxButton.OK, MessageBoxImage.Information);
        PreviewOrganize();
    }

    // BACKUP VAULT
    private void BtnPickBackupDest_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = TxtBackupDest.Text };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) TxtBackupDest.Text = dlg.SelectedPath;
    }

    private async void BtnCalcBackupSizes_Click(object sender, RoutedEventArgs e)
    {
        TxtProgressStatus.Text = "Calculating user folder sizes...";
        await BackupVaultService.CalculateSizesAsync(_backupOptions);
        GridBackupFolders.Items.Refresh();
        TxtProgressStatus.Text = $"Total selected: {_backupOptions.Where(o => o.IsSelected).Sum(o => o.TotalBytes) / (1024.0 * 1024.0):0.0} MB";
    }

    private async void BtnRunBackup_Click(object sender, RoutedEventArgs e)
    {
        var sel = _backupOptions.Where(o => o.IsSelected).ToList();
        if (sel.Count == 0) { MessageBox.Show("Select at least one folder to back up.", "Backup Vault", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var res = await BackupVaultService.RunBackupAsync(sel, TxtBackupDest.Text.Trim(), ChkIncludeBookmarks.IsChecked == true, ChkIncremental.IsChecked == true, CreateProgress(), ChkExcludeJunk.IsChecked == true ? VaultProService.DefaultExcludePatterns : null);
        MessageBox.Show($"Copied: {res.CopiedFiles:N0} file(s) ({res.CopiedBytes / (1024.0 * 1024.0):0.0} MB)\nSkipped unchanged: {res.SkippedUnchanged:N0}\n\nSaved to:\n{res.BackupPath}", "Backup Complete", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnSaveBackupZip_Click(object sender, RoutedEventArgs e)
    {
        var sel = _backupOptions.Where(o => o.IsSelected).ToList();
        if (sel.Count == 0) { MessageBox.Show("Select at least one folder first.", "ZIP Backup", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP Archive (*.zip)|*.zip", FileName = $"TidyVault_Backup_{DateTime.Now:yyyyMMdd_HHmm}.zip" };
        if (dlg.ShowDialog() != true) return;
        string tempStage = Path.Combine(Path.GetTempPath(), $"TidyVault_Stage_{Guid.NewGuid():N}");
        try
        {
            var res = await BackupVaultService.RunBackupAsync(sel, tempStage, ChkIncludeBookmarks.IsChecked == true, false, CreateProgress());
            TxtProgressStatus.Text = "Compressing ZIP archive...";
            await BackupVaultService.CreateZipFromFolderAsync(res.BackupPath, dlg.FileName);
            TxtProgressStatus.Text = $"Saved ZIP: {Path.GetFileName(dlg.FileName)}";
            MessageBox.Show($"Saved backup ZIP:\n{dlg.FileName}", "ZIP Backup Complete", MessageBoxButton.OK, MessageBoxImage.Information);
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
        MessageBox.Show($"Restored {res.RestoredFiles:N0} file(s)\nSkipped (already existed): {res.Skipped:N0}", "Restore Complete", MessageBoxButton.OK, MessageBoxImage.Information);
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
        TxtProgressStatus.Text = $"Added custom backup folder: {path}";
    }

    private void BtnDismCleanup_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Run DISM /Online /Cleanup-Image /StartComponentCleanup as Administrator?\nThis removes superseded Windows Update components safely.", "DISM Cleanup", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe", "/k DISM /Online /Cleanup-Image /StartComponentCleanup") { UseShellExecute = true, Verb = "runas" });
        }
        catch (Exception ex) { TxtProgressStatus.Text = ex.Message; }
    }

    // INSTALLED APPS & WINGET MIGRATION
    private async void BtnScanApps_Click(object sender, RoutedEventArgs e)
    {
        TxtProgressStatus.Text = "Scanning installed applications...";
        _installedApps = await MigrationAndSpaceService.GetInstalledAppsAsync();
        GridApps.ItemsSource = _installedApps;
        TxtAppsHeader.Text = $"Installed Applications ({_installedApps.Count} apps)";
        TxtProgressStatus.Text = $"Found {_installedApps.Count} installed application(s).";
    }

    private void BtnExportAppsCsv_Click(object sender, RoutedEventArgs e)
    {
        if (_installedApps.Count == 0) { MessageBox.Show("Click 'Scan Apps' first.", "Export CSV", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"installed_apps_{DateTime.Now:yyyyMMdd}.csv" };
        if (dlg.ShowDialog() != true) return;
        MigrationAndSpaceService.ExportAppsCsv(dlg.FileName, _installedApps);
        TxtProgressStatus.Text = $"Saved {Path.GetFileName(dlg.FileName)}";
    }

    private async void BtnExportWinget_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Winget JSON (*.json)|*.json", FileName = $"winget_apps_{DateTime.Now:yyyyMMdd}.json" };
        if (dlg.ShowDialog() != true) return;
        TxtProgressStatus.Text = "Running winget export (may take ~10 s)...";
        var res = await MigrationAndSpaceService.ExportWingetAsync(dlg.FileName);
        TxtProgressStatus.Text = res.Ok ? "Winget export complete." : res.Message;
        MessageBox.Show(res.Message, "Winget Export", MessageBoxButton.OK, res.Ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnImportWinget_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Winget JSON (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        MigrationAndSpaceService.LaunchWingetImport(dlg.FileName);
    }

    // LARGEST FILES & EMPTY DIRS
    private void BtnPickSpaceFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = _spaceTargetFolder };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            _spaceTargetFolder = dlg.SelectedPath;
            TxtSpaceHeader.Text = $"Largest Files Analyzer — {_spaceTargetFolder}";
        }
    }

    private async void BtnFindLargest_Click(object sender, RoutedEventArgs e)
    {
        _largeFiles = await MigrationAndSpaceService.FindLargestFilesAsync(_spaceTargetFolder, 50, CreateProgress());
        GridLargeFiles.ItemsSource = _largeFiles;
    }

    private void BtnOpenLargeFile_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) return;
        try
        {
            if (File.Exists(item.FullPath))
                Process.Start("explorer.exe", $"/select,\"{item.FullPath}\"");
            else if (Directory.Exists(item.FullPath))
                Process.Start("explorer.exe", $"\"{item.FullPath}\"");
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

        string advice;
        if (days > 365)
            advice = pl
                ? $"🟢 {item.FileName} ({item.SizeDisplay}) • Niezmieniany od {ageText}. Prawdopodobnie stara pozostałość — możesz bezpiecznie przenieść do Kosza (zawsze da się przywrócić)."
                : $"🟢 {item.FileName} ({item.SizeDisplay}) • Untouched for {ageText}. Likely safe leftover — you can move it to Recycle Bin (recoverable).";
        else if (days > 90)
            advice = pl
                ? $"🟡 {item.FileName} ({item.SizeDisplay}) • Ostatnia zmiana: {ageText}. Sprawdź zawartość przyciskiem 'Otwórz lokalizację' lub 'Co to jest?' przed usunięciem."
                : $"🟡 {item.FileName} ({item.SizeDisplay}) • Last changed {ageText}. Check with 'Open Folder' or 'What is this?' before deleting.";
        else
            advice = pl
                ? $"⚠ {item.FileName} ({item.SizeDisplay}) • Niedawno używany ({ageText})! Może należeć do aktywnej aplikacji portable lub Microsoft Store — nie usuwaj bez sprawdzenia."
                : $"⚠ {item.FileName} ({item.SizeDisplay}) • Recently modified ({ageText})! May belong to an active portable or Store app — verify first.";

        TxtSpaceAdvice.Text = advice;
    }

    private void BtnRecycleSpaceItem_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item)
        {
            MessageBox.Show("Wybierz najpierw plik lub folder z listy.", "Do Kosza", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        bool isDir = Directory.Exists(item.FullPath);
        if (!isDir && !File.Exists(item.FullPath)) return;

        bool pl = LocalizationService.CurrentCode == "pl";
        string prompt = pl
            ? $"Przenieść {(isDir ? "cały folder" : "plik")} do Kosza (możesz go później przywrócić)?\n\n{item.FileName} ({item.SizeDisplay})\n{item.FullPath}"
            : $"Move {(isDir ? "folder" : "file")} to Recycle Bin (recoverable)?\n\n{item.FileName} ({item.SizeDisplay})\n{item.FullPath}";
        if (MessageBox.Show(prompt, pl ? "Przenieś do Kosza" : "Move to Recycle Bin", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        try
        {
            if (isDir)
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(item.FullPath, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            else
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(item.FullPath, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);

            long life = MigrationAndSpaceService.AddLifetimeFreedBytes(item.SizeBytes);
            TxtFooterLeft.Text = $"Lifetime freed: {life / (1024.0 * 1024.0):0.0} MB • Portable .NET 4.8";
            _largeFiles.Remove(item);
            GridLargeFiles.Items.Refresh();
            TxtProgressStatus.Text = pl ? $"Przeniesiono do Kosza: {item.FileName} ({item.SizeDisplay})" : $"Moved to Recycle Bin: {item.FileName} ({item.SizeDisplay})";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnGoogleSpaceItem_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) return;
        string q = $"{item.FileName} AppData Roaming Windows safe to delete";
        try { Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(q)}") { UseShellExecute = true }); } catch { }
    }

    private void GridLargeFiles_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => BtnInspectSpaceItem_Click(sender, e);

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
            try { System.Windows.Clipboard.SetText(item.FullPath); TxtProgressStatus.Text = $"Copied: {item.FullPath}"; } catch { }
    }

    private void BtnQuarantineSpaceItem_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item) return;
        if (Directory.Exists(item.FullPath))
        {
            try
            {
                string destDir = Path.Combine(PowerToolsService.QuarantineRoot, DateTime.Now.ToString("yyyy-MM-dd"), item.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(destDir)!);
                Directory.Move(item.FullPath, destDir);
                _largeFiles.Remove(item);
                GridLargeFiles.Items.Refresh();
                MessageBox.Show($"Przeniesiono folder do Kwarantanny:\n{destDir}", "Kwarantanna", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Kwarantanna", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
        else if (File.Exists(item.FullPath))
        {
            var res = PowerToolsService.MoveToQuarantine(new[] { item.FullPath });
            _largeFiles.Remove(item);
            GridLargeFiles.Items.Refresh();
            MessageBox.Show($"Przeniesiono do Kwarantanny ({res.Moved}):\n{res.Folder}", "Kwarantanna", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async void BtnCleanEmptyDirs_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show($"Remove all empty subfolders inside:\n{_spaceTargetFolder}?", "Remove Empty Folders", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        int removed = await MigrationAndSpaceService.CleanEmptyFoldersAsync(_spaceTargetFolder);
        TxtProgressStatus.Text = $"Removed {removed} empty folder(s).";
        MessageBox.Show($"Removed {removed} empty folder(s).", "Empty Folders Cleaned", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnCleanBrokenShortcuts_Click(object sender, RoutedEventArgs e)
    {
        var res = await BrokenShortcutService.CleanBrokenShortcutsAsync();
        string msg = $"Scanned {res.Scanned} shortcut(s), moved {res.Removed} broken .lnk file(s) to Recycle Bin.";
        TxtProgressStatus.Text = msg;
        MessageBox.Show(msg + (res.Names.Count > 0 ? "\n\n" + string.Join("\n", res.Names.Take(15)) : ""), "Broken Shortcuts Cleaner", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnCleanOldInstallers_Click(object sender, RoutedEventArgs e)
    {
        string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var res = await DiskProService.CleanOldInstallersAsync(dl, 30);
        string msg = $"Found {res.Found} old installer(s) (>30 days), moved {res.Moved} to Recycle Bin ({res.FreedBytes / (1024.0 * 1024.0):0.0} MB).";
        TxtProgressStatus.Text = msg;
        MessageBox.Show(msg, "Old Installers Cleaner", MessageBoxButton.OK, MessageBoxImage.Information);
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
        TxtProgressStatus.Text = "Encrypting backup with AES-256...";
        await VaultProService.EncryptFileAes256Async(dlg.FileName, outPath, pw!);
        TxtProgressStatus.Text = $"Encrypted: {Path.GetFileName(outPath)}";
        MessageBox.Show($"Created encrypted backup:\n{outPath}\n\nKeep your password safe!", "AES-256 Encrypted", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnVerifyBackup_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new FolderBrowserDialog { Description = "Select a TidyVault backup folder containing manifest.csv" };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        var res = await VaultProService.VerifyBackupIntegrityAsync(dlg.SelectedPath);
        string msg = $"Verified OK: {res.Verified:N0}\nMissing: {res.Missing:N0}\nSize mismatch: {res.SizeMismatch:N0}";
        TxtProgressStatus.Text = $"Integrity: {res.Verified} OK, {res.Missing} missing, {res.SizeMismatch} mismatch";
        MessageBox.Show(msg, "Backup Integrity Check", MessageBoxButton.OK, res.Missing == 0 && res.SizeMismatch == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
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
        GridLargeFiles.ItemsSource = _largeFiles;
        TxtProgressStatus.Text = $"Found top {_largeFiles.Count} heaviest folder(s).";
    }

    private async void BtnFindOrphanAppData_Click(object sender, RoutedEventArgs e)
    {
        if (_installedApps.Count == 0) _installedApps = await MigrationAndSpaceService.GetInstalledAppsAsync();
        TxtProgressStatus.Text = "Scanning AppData for potential orphaned folders...";
        _largeFiles = await DiskProService.FindOrphanedAppDataAsync(_installedApps);
        GridLargeFiles.ItemsSource = _largeFiles;
        TxtProgressStatus.Text = $"Found {_largeFiles.Count} potential AppData leftover folder(s). Review carefully before deleting.";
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
        if (sel.Count == 0) { MessageBox.Show("Select files first.", "Quarantine", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var res = PowerToolsService.MoveToQuarantine(sel);
        _duplicates = _duplicates.Where(d => File.Exists(d.FullPath)).ToList();
        GridDuplicates.ItemsSource = _duplicates;
        MessageBox.Show($"Moved {res.Moved} file(s) to Quarantine:\n{res.Folder}", "Quarantine", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnRestoreQuarantine_Click(object sender, RoutedEventArgs e)
    {
        int restored = PowerToolsService.RestoreLatestQuarantine();
        MessageBox.Show($"Restored {restored} file(s) from latest quarantine.", "Quarantine Restored", MessageBoxButton.OK, MessageBoxImage.Information);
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
        string folder = TxtOrgFolder.Text.Trim();
        TxtProgressStatus.Text = "Shrinking JPG/PNG images (copying to Shrunk_Images/)...";
        var res = await PowerToolsService.ShrinkImagesAsync(folder, 1920, 82L);
        string msg = $"Shrunk {res.Processed} image(s), saved {res.SavedBytes / (1024.0 * 1024.0):0.0} MB.\nOutput: {res.OutDir}";
        TxtProgressStatus.Text = msg;
        MessageBox.Show(msg, "Smart Image Shrinker", MessageBoxButton.OK, MessageBoxImage.Information);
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
            MessageBox.Show($"Decrypted successfully:\n{outZip}", "AES-256 Decrypted", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show($"Decryption failed (wrong password or corrupt file):\n{ex.Message}", "Decrypt", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void BtnExportWinSettings_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Text Snapshot (*.txt)|*.txt", FileName = $"win_user_settings_{DateTime.Now:yyyyMMdd}.txt" };
        if (dlg.ShowDialog() != true) return;
        PowerToolsService.ExportWindowsUserSettings(dlg.FileName);
        MessageBox.Show($"Saved Windows user settings snapshot:\n{dlg.FileName}", "Settings Backup", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnShredSelectedFile_Click(object sender, RoutedEventArgs e)
    {
        if (GridLargeFiles.SelectedItem is not LargeFileItem item || !File.Exists(item.FullPath))
        {
            MessageBox.Show("Select a single file (not a folder) from the table first.", "File Shredder", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show($"PERMANENTLY shred (overwrite with random + zeros, cannot be undone!):\n\n{item.FullPath}?", "Secure File Shredder", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await DiskProService.ShredFileAsync(item.FullPath);
        _largeFiles.Remove(item);
        GridLargeFiles.Items.Refresh();
        TxtProgressStatus.Text = $"Shredded: {item.FileName}";
    }

    private string? PromptPassword(string title)
    {
        string? res = null;
        var win = new Window { Title = title, Width = 340, Height = 155, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this, Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A)) };
        var sp = new StackPanel { Margin = new Thickness(16) };
        var pb = new System.Windows.Controls.PasswordBox { FontSize = 13, Padding = new Thickness(6), Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)), Foreground = System.Windows.Media.Brushes.White };
        var ok = new System.Windows.Controls.Button { Content = "OK", IsDefault = true, Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 5, 12, 5), HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        ok.Click += (_, _) => { res = pb.Password; win.DialogResult = true; };
        sp.Children.Add(pb); sp.Children.Add(ok);
        win.Content = sp;
        return win.ShowDialog() == true ? res : null;
    }

    // THEME
    private void BtnToggleTheme_Click(object sender, RoutedEventArgs e) => ApplyTheme(!_isLightTheme, save: true);

    private void LoadThemePreference()
    {
        try { if (File.Exists(SettingsPath) && File.ReadAllText(SettingsPath).Contains("theme=light")) ApplyTheme(true, save: false); } catch { }
    }

    private void SaveThemePreference()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!); File.WriteAllText(SettingsPath, _isLightTheme ? "theme=light" : "theme=dark"); } catch { }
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
        if (save) SaveThemePreference();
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
        GridApps.ItemsSource = _installedApps;
        TxtAppsHeader.Text = $"Installed Applications ({_installedApps.Count} apps)";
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
