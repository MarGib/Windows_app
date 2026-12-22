using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using NovaCommander.Models;
using NovaCommander.Services;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using DataGrid = System.Windows.Controls.DataGrid;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using TextBox = System.Windows.Controls.TextBox;

namespace NovaCommander;

public partial class MainWindow : Window
{
    private bool _leftActive = true;
    private bool _isLightTheme;

    private readonly List<PanelTabState> _leftTabs = new();
    private int _leftTabIdx;
    private readonly List<PanelTabState> _rightTabs = new();
    private int _rightTabIdx;

    private List<FileEntryItem> _leftItems = new();
    private List<FileEntryItem> _rightItems = new();

    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.0) };

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NovaCommander", "settings.ini");

    public MainWindow()
    {
        InitializeComponent();

        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); ToastBorder.Visibility = Visibility.Collapsed; };
        ListTransfers.ItemsSource = TransferService.Jobs;

        CmbLanguage.ItemsSource = LocalizationService.SupportedLanguages;
        CmbLanguage.SelectedValuePath = "Code";
        CmbLanguage.SelectedValue = LocalizationService.CurrentCode;
        LocalizationService.LanguageChanged += () => Dispatcher.Invoke(ApplyLanguage);

        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string downloads = Path.Combine(user, "Downloads");
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        _leftTabs.Add(new PanelTabState { Path = Directory.Exists(downloads) ? downloads : user });
        _rightTabs.Add(new PanelTabState { Path = Directory.Exists(desktop) ? desktop : user });

        BuildDriveBar(LeftDrivesBar, isLeft: true);
        BuildDriveBar(RightDrivesBar, isLeft: false);
        ApplyLanguage();
        LoadThemePreference();

        Loaded += async (_, _) =>
        {
            await RefreshPanelAsync(isLeft: true);
            await RefreshPanelAsync(isLeft: false);
            UpdateActiveBorder();

            var args = Environment.GetCommandLineArgs();
            int capIdx = Array.IndexOf(args, "--capture-screenshots");
            if (capIdx >= 0 && capIdx + 1 < args.Length)
                await CaptureScreenshotsAsync(args[capIdx + 1]);
        };
    }

    private PanelTabState ActiveTab => _leftActive ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
    private PanelTabState OppositeTab => _leftActive ? _rightTabs[_rightTabIdx] : _leftTabs[_leftTabIdx];
    private DataGrid ActiveGrid => _leftActive ? GridLeft : GridRight;
    private List<FileEntryItem> ActiveItems => _leftActive ? _leftItems : _rightItems;

    private List<FileEntryItem> GetSelectedItems(DataGrid grid)
    {
        var sel = grid.SelectedItems.OfType<FileEntryItem>().Where(x => !x.IsParentEntry).ToList();
        return sel;
    }

    private void ShowToast(string msg)
    {
        TxtToast.Text = msg;
        ToastBorder.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void UpdateActiveBorder()
    {
        var activeBrush = (Brush)FindResource("AccentBlue");
        var idleBrush = (Brush)FindResource("BorderSubtle");
        LeftPanelBorder.BorderBrush = _leftActive ? activeBrush : idleBrush;
        LeftPanelBorder.BorderThickness = _leftActive ? new Thickness(1.8) : new Thickness(1.1);
        RightPanelBorder.BorderBrush = !_leftActive ? activeBrush : idleBrush;
        RightPanelBorder.BorderThickness = !_leftActive ? new Thickness(1.8) : new Thickness(1.1);
    }

    private void BuildDriveBar(WrapPanel bar, bool isLeft)
    {
        bar.Children.Clear();
        foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady))
        {
            string root = d.RootDirectory.FullName;
            var btn = new Button { Content = $"💾 {root.TrimEnd('\\')}", Style = (Style)FindResource("DriveChipButton"), Tag = root };
            btn.Click += async (_, _) => await NavigateAsync(isLeft, root);
            bar.Children.Add(btn);
        }
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        void AddQuick(string label, string path)
        {
            if (!Directory.Exists(path)) return;
            var b = new Button { Content = label, Style = (Style)FindResource("DriveChipButton") };
            b.Click += async (_, _) => await NavigateAsync(isLeft, path);
            bar.Children.Add(b);
        }
        AddQuick("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        AddQuick("Downloads", Path.Combine(user, "Downloads"));
        AddQuick("Docs", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        string oneDrive = Path.Combine(user, "OneDrive");
        if (Directory.Exists(oneDrive)) AddQuick("OneDrive", oneDrive);
    }

    private void RenderTabs(bool isLeft)
    {
        var bar = isLeft ? LeftTabsBar : RightTabsBar;
        var tabs = isLeft ? _leftTabs : _rightTabs;
        int idx = isLeft ? _leftTabIdx : _rightTabIdx;
        bar.Children.Clear();

        for (int i = 0; i < tabs.Count; i++)
        {
            int cap = i;
            var t = tabs[i];
            var btn = new Button
            {
                Content = t.IsRemote ? $"🌐 {t.RemoteSite!.Host}" : t.Label,
                Style = (Style)FindResource(i == idx ? "PrimaryButton" : "DriveChipButton"),
                Padding = new Thickness(8, 2, 8, 2),
                FontSize = 11,
                Margin = new Thickness(0, 0, 3, 0)
            };
            btn.Click += async (_, _) =>
            {
                if (isLeft) _leftTabIdx = cap; else _rightTabIdx = cap;
                await RefreshPanelAsync(isLeft);
            };
            if (tabs.Count > 1)
            {
                btn.MouseRightButtonUp += async (_, _) =>
                {
                    tabs.RemoveAt(cap);
                    if (isLeft) _leftTabIdx = Math.Max(0, Math.Min(_leftTabIdx, tabs.Count - 1));
                    else _rightTabIdx = Math.Max(0, Math.Min(_rightTabIdx, tabs.Count - 1));
                    await RefreshPanelAsync(isLeft);
                };
            }
            bar.Children.Add(btn);
        }
    }

    private async Task NavigateAsync(bool isLeft, string path, RemoteSite? remote = null, string? password = null)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        tab.Path = path;
        tab.RemoteSite = remote;
        tab.SessionPassword = password;
        await RefreshPanelAsync(isLeft);
    }

    private async Task RefreshPanelAsync(bool isLeft)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        var tbPath = isLeft ? TxtLeftPath : TxtRightPath;
        tbPath.Text = tab.IsRemote ? $"{tab.RemoteSite!.Protocol.ToLowerInvariant()}://{tab.RemoteSite.Host}:{tab.RemoteSite.Port}{tab.Path}" : tab.Path;
        RenderTabs(isLeft);

        List<FileEntryItem> items;
        if (tab.IsRemote && tab.RemoteSite != null)
        {
            try
            {
                items = await RemoteClientService.ListFtpAsync(tab.RemoteSite, tab.Path, tab.SessionPassword);
            }
            catch (Exception ex)
            {
                ShowToast($"Remote error: {ex.Message}");
                items = new();
            }
        }
        else
        {
            items = FileSystemService.ListDirectory(tab.Path);
        }

        if (isLeft) _leftItems = items; else _rightItems = items;
        ApplyFilter(isLeft);
        UpdatePanelFooter(isLeft);
    }

    private void ApplyFilter(bool isLeft)
    {
        var src = isLeft ? _leftItems : _rightItems;
        var q = (isLeft ? TxtLeftFilter : TxtRightFilter).Text.Trim();
        var grid = isLeft ? GridLeft : GridRight;
        if (string.IsNullOrEmpty(q)) grid.ItemsSource = src;
        else grid.ItemsSource = src.Where(x => x.IsParentEntry || x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
    }

    private void UpdatePanelFooter(bool isLeft)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        var items = isLeft ? _leftItems : _rightItems;
        var grid = isLeft ? GridLeft : GridRight;
        var txtStatus = isLeft ? TxtLeftStatus : TxtRightStatus;
        var txtFree = isLeft ? TxtLeftFree : TxtRightFree;
        bool pl = LocalizationService.CurrentCode == "pl";

        int realCount = items.Count(x => !x.IsParentEntry);
        var sel = GetSelectedItems(grid);
        long selBytes = sel.Sum(x => x.SizeBytes);

        txtStatus.Text = sel.Count > 0
            ? (pl ? $"Zazn.: {sel.Count}/{realCount} ({FileEntryItem.FormatBytes(selBytes)})" : $"Sel: {sel.Count}/{realCount} ({FileEntryItem.FormatBytes(selBytes)})")
            : (pl ? $"{realCount} elem." : $"{realCount} items");
        txtFree.Text = tab.IsRemote ? tab.RemoteSite!.Protocol : FileSystemService.GetDriveFreeText(tab.Path);
    }

    // EVENTS — PANEL FOCUS & NAV
    private void LeftPanel_MouseDown(object sender, MouseButtonEventArgs e) { _leftActive = true; UpdateActiveBorder(); }
    private void RightPanel_MouseDown(object sender, MouseButtonEventArgs e) { _leftActive = false; UpdateActiveBorder(); }
    private void GridLeft_GotFocus(object sender, RoutedEventArgs e) { _leftActive = true; UpdateActiveBorder(); }
    private void GridRight_GotFocus(object sender, RoutedEventArgs e) { _leftActive = false; UpdateActiveBorder(); }
    private void GridLeft_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePanelFooter(true);
    private void GridRight_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePanelFooter(false);
    private void TxtLeftFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter(true);
    private void TxtRightFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter(false);

    private async void BtnLeftAddTab_Click(object sender, RoutedEventArgs e) { _leftTabs.Add(new PanelTabState { Path = _leftTabs[_leftTabIdx].Path }); _leftTabIdx = _leftTabs.Count - 1; await RefreshPanelAsync(true); }
    private async void BtnRightAddTab_Click(object sender, RoutedEventArgs e) { _rightTabs.Add(new PanelTabState { Path = _rightTabs[_rightTabIdx].Path }); _rightTabIdx = _rightTabs.Count - 1; await RefreshPanelAsync(false); }

    private async void BtnLeftRefresh_Click(object sender, RoutedEventArgs e) => await RefreshPanelAsync(true);
    private async void BtnRightRefresh_Click(object sender, RoutedEventArgs e) => await RefreshPanelAsync(false);
    private async void BtnSyncLeftToRight_Click(object sender, RoutedEventArgs e) { if (!_leftTabs[_leftTabIdx].IsRemote) await NavigateAsync(false, _leftTabs[_leftTabIdx].Path); }
    private async void BtnSyncRightToLeft_Click(object sender, RoutedEventArgs e) { if (!_rightTabs[_rightTabIdx].IsRemote) await NavigateAsync(true, _rightTabs[_rightTabIdx].Path); }

    private async void BtnLeftUp_Click(object sender, RoutedEventArgs e) => await GoUpAsync(true);
    private async void BtnRightUp_Click(object sender, RoutedEventArgs e) => await GoUpAsync(false);

    private async Task GoUpAsync(bool isLeft)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        if (tab.IsRemote)
        {
            string trimmed = tab.Path.TrimEnd('/');
            int idx = trimmed.LastIndexOf('/');
            await NavigateAsync(isLeft, idx <= 0 ? "/" : trimmed.Substring(0, idx), tab.RemoteSite, tab.SessionPassword);
            return;
        }
        var p = Directory.GetParent(tab.Path);
        if (p != null) await NavigateAsync(isLeft, p.FullName);
    }

    private async void TxtLeftPath_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) await NavigateAsync(true, TxtLeftPath.Text.Trim()); }
    private async void TxtRightPath_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) await NavigateAsync(false, TxtRightPath.Text.Trim()); }

    private async void GridLeft_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await OpenSelectedAsync(true);
    private async void GridRight_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await OpenSelectedAsync(false);

    private async Task OpenSelectedAsync(bool isLeft)
    {
        var grid = isLeft ? GridLeft : GridRight;
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        if (grid.SelectedItem is not FileEntryItem item) return;
        if (item.IsDirectory)
        {
            await NavigateAsync(isLeft, item.FullPath, tab.RemoteSite, tab.SessionPassword);
            return;
        }
        if (tab.IsRemote)
        {
            ShowToast("Use F5 Copy to download remote file.");
            return;
        }
        try { Process.Start(new ProcessStartInfo(item.FullPath) { UseShellExecute = true }); } catch { }
    }

    // KEYBOARD SHORTCUTS
    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool typing = Keyboard.FocusedElement is TextBox;

        if (e.Key == Key.F2) { BtnF2Rename_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F3) { BtnQuickLook_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F4) { BtnF4NewFile_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F5)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control) await RefreshPanelAsync(_leftActive);
            else BtnF5Copy_Click(sender, e);
            e.Handled = true; return;
        }
        if (e.Key == Key.F6) { BtnF6Move_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F7) { BtnF7MkDir_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F8) { BtnF8Delete_Click(sender, e); e.Handled = true; return; }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            var box = _leftActive ? TxtLeftFilter : TxtRightFilter;
            box.Focus(); box.SelectAll(); e.Handled = true; return;
        }
        if (typing) return;

        if (e.Key == Key.Tab)
        {
            _leftActive = !_leftActive;
            UpdateActiveBorder();
            ActiveGrid.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Space)
        {
            BtnQuickLook_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Back)
        {
            await GoUpAsync(_leftActive);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            await OpenSelectedAsync(_leftActive);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete)
        {
            BtnF8Delete_Click(sender, e);
            e.Handled = true;
        }
    }

    // CORE COMMANDS
    private void BtnQuickLook_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) { ShowToast("Quick Look works on local files (F5 to download first)."); return; }
        if (ActiveGrid.SelectedItem is FileEntryItem item && !item.IsParentEntry)
            QuickLookService.Show(this, item.FullPath);
    }

    private async void MiOpen_Click(object sender, RoutedEventArgs e) => await OpenSelectedAsync(_leftActive);

    private void MiReveal_Click(object sender, RoutedEventArgs e)
    {
        if (!ActiveTab.IsRemote && ActiveGrid.SelectedItem is FileEntryItem item && !item.IsParentEntry)
            try { Process.Start("explorer.exe", $"/select,\"{item.FullPath}\""); } catch { }
    }

    private void MiCopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveGrid.SelectedItem is FileEntryItem item)
            try { System.Windows.Clipboard.SetText(item.FullPath); ShowToast("Copied path."); } catch { }
    }

    private async void BtnF2Rename_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        if (ActiveGrid.SelectedItem is not FileEntryItem item || item.IsParentEntry) return;
        string? newName = DialogsService.PromptText(this, "Rename", item.Name, item.Name);
        if (string.IsNullOrWhiteSpace(newName) || newName == item.Name) return;
        try
        {
            string dest = Path.Combine(Path.GetDirectoryName(item.FullPath)!, newName!.Trim());
            if (item.IsDirectory) Directory.Move(item.FullPath, dest);
            else File.Move(item.FullPath, dest);
            await RefreshPanelAsync(_leftActive);
            ShowToast($"Renamed → {newName}");
        }
        catch (Exception ex) { ShowToast(ex.Message); }
    }

    private async void BtnF4NewFile_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        string? name = DialogsService.PromptText(this, "New File", "File name:", "notes.txt");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            string p = Path.Combine(ActiveTab.Path, name!.Trim());
            if (!File.Exists(p)) File.WriteAllText(p, "");
            await RefreshPanelAsync(_leftActive);
            ShowToast($"Created {name}");
        }
        catch (Exception ex) { ShowToast(ex.Message); }
    }

    private async void BtnF7MkDir_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        string? name = DialogsService.PromptText(this, "New Folder", "Folder name:", "New Folder");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            Directory.CreateDirectory(Path.Combine(ActiveTab.Path, name!.Trim()));
            await RefreshPanelAsync(_leftActive);
            ShowToast($"Created folder: {name}");
        }
        catch (Exception ex) { ShowToast(ex.Message); }
    }

    private async void BtnF5Copy_Click(object sender, RoutedEventArgs e) => await StartTransferAsync(isMove: false);
    private async void BtnF6Move_Click(object sender, RoutedEventArgs e) => await StartTransferAsync(isMove: true);

    private async Task StartTransferAsync(bool isMove)
    {
        var items = GetSelectedItems(ActiveGrid);
        if (items.Count == 0) { ShowToast("Select files or folders first."); return; }

        // FTP download / upload support
        if (ActiveTab.IsRemote && !OppositeTab.IsRemote && !isMove)
        {
            foreach (var it in items.Where(i => !i.IsDirectory))
            {
                try
                {
                    await RemoteClientService.DownloadFtpFileAsync(ActiveTab.RemoteSite!, it.FullPath, Path.Combine(OppositeTab.Path, it.Name), ActiveTab.SessionPassword);
                }
                catch (Exception ex) { ShowToast(ex.Message); }
            }
            await RefreshPanelAsync(!_leftActive);
            ShowToast($"Downloaded {items.Count} file(s).");
            return;
        }
        if (!ActiveTab.IsRemote && OppositeTab.IsRemote && !isMove)
        {
            foreach (var it in items.Where(i => !i.IsDirectory))
            {
                try
                {
                    await RemoteClientService.UploadFtpFileAsync(OppositeTab.RemoteSite!, it.FullPath, OppositeTab.Path, OppositeTab.SessionPassword);
                }
                catch (Exception ex) { ShowToast(ex.Message); }
            }
            await RefreshPanelAsync(!_leftActive);
            ShowToast($"Uploaded {items.Count} file(s).");
            return;
        }

        if (ActiveTab.IsRemote || OppositeTab.IsRemote) { ShowToast("Select local ↔ FTP or local ↔ local."); return; }

        QueueBorder.Visibility = Visibility.Visible;
        await TransferService.RunLocalCopyOrMoveAsync(
            items,
            OppositeTab.Path,
            isMove,
            job => Dispatcher.Invoke(() => { TransferService.Jobs.Insert(0, job); TxtActiveBadge.Text = $"Queue: {TransferService.Jobs.Count(j => !j.IsDone && !j.IsFailed)} active"; }),
            () => Dispatcher.Invoke(async () =>
            {
                await RefreshPanelAsync(true);
                await RefreshPanelAsync(false);
                int active = TransferService.Jobs.Count(j => !j.IsDone && !j.IsFailed);
                TxtActiveBadge.Text = active > 0 ? $"Queue: {active} active" : "Dual-Pane • Ready";
            }));
    }

    private async void BtnF8Delete_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        var items = GetSelectedItems(ActiveGrid);
        if (items.Count == 0) return;
        bool permanent = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        string msg = permanent
            ? $"PERMANENTLY delete {items.Count} item(s)?"
            : $"Move {items.Count} item(s) to Recycle Bin?";
        if (MessageBox.Show(msg, "Confirm Delete", MessageBoxButton.YesNo, permanent ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var res = FileSystemService.DeleteItems(items, permanent);
        await RefreshPanelAsync(_leftActive);
        ShowToast($"Deleted {res.Deleted} item(s).");
    }

    // POWER TOOLS
    private async void BtnSites_Click(object sender, RoutedEventArgs e)
    {
        var (site, pw) = DialogsService.ShowSiteManager(this);
        if (site == null) return;
        if (site.Protocol.Equals("SFTP", StringComparison.OrdinalIgnoreCase))
        {
            RemoteClientService.LaunchBuiltInSftp(site);
            ShowToast($"Launched Windows OpenSSH SFTP: {site.Host}");
            return;
        }
        await NavigateAsync(_leftActive, site.RemotePath, site, pw);
    }

    private void BtnCompare_Click(object sender, RoutedEventArgs e)
    {
        var (uL, uR, diff) = FileSystemService.ComparePanels(_leftItems, _rightItems);
        GridLeft.Items.Refresh();
        GridRight.Items.Refresh();
        ShowToast($"Compare: Left unique {uL} • Right unique {uR} • Different {diff}");
    }

    private async void BtnMultiRename_Click(object sender, RoutedEventArgs e)
    {
        var items = GetSelectedItems(ActiveGrid);
        if (items.Count == 0) items = ActiveItems.Where(x => !x.IsParentEntry).ToList();
        int n = DialogsService.ShowMultiRenameDialog(this, items);
        if (n > 0) { await RefreshPanelAsync(_leftActive); ShowToast($"Renamed {n} item(s)."); }
    }

    private async void BtnFolderSizes_Click(object sender, RoutedEventArgs e)
    {
        ShowToast("Calculating folder sizes...");
        await FileSystemService.CalculateFolderSizesAsync(ActiveItems);
        ActiveGrid.Items.Refresh();
        ShowToast("Folder sizes updated.");
    }

    private async void BtnHash_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote || ActiveGrid.SelectedItem is not FileEntryItem item || item.IsDirectory) { ShowToast("Select a local file first."); return; }
        var (sha, md5) = await FileSystemService.ComputeHashesAsync(item.FullPath);
        DialogsService.ShowHashesDialog(this, item.Name, sha, md5);
    }

    private async void BtnPackZip_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote || OppositeTab.IsRemote) return;
        var items = GetSelectedItems(ActiveGrid);
        if (items.Count == 0) { ShowToast("Select files to pack."); return; }
        string? name = DialogsService.PromptText(this, "Pack ZIP", "Archive name:", items[0].Name + ".zip");
        if (string.IsNullOrWhiteSpace(name)) return;
        if (!name!.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) name += ".zip";
        await FileSystemService.PackToZipAsync(items, Path.Combine(OppositeTab.Path, name));
        await RefreshPanelAsync(!_leftActive);
        ShowToast($"Created {name}");
    }

    private async void BtnUnpackZip_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote || OppositeTab.IsRemote) return;
        if (ActiveGrid.SelectedItem is not FileEntryItem item || !item.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) { ShowToast("Select a .zip archive first."); return; }
        string dest = Path.Combine(OppositeTab.Path, Path.GetFileNameWithoutExtension(item.Name));
        await FileSystemService.UnpackZipAsync(item.FullPath, dest);
        await RefreshPanelAsync(!_leftActive);
        ShowToast($"Unpacked → {Path.GetFileName(dest)}");
    }

    private void BtnTerminal_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        try { Process.Start(new ProcessStartInfo("powershell.exe", $"-NoExit -Command \"Set-Location -LiteralPath '{ActiveTab.Path}'\"") { UseShellExecute = true }); } catch { }
    }

    private void BtnCancelJob_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is TransferJob job) job.Cts.Cancel();
    }

    private void BtnHideQueue_Click(object sender, RoutedEventArgs e) => QueueBorder.Visibility = Visibility.Collapsed;

    // LANGUAGE & THEME
    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbLanguage.SelectedValue is string code) LocalizationService.SetLanguage(code);
    }

    private void ApplyLanguage()
    {
        TxtSubtitle.Text = LocalizationService.T("Subtitle");
        BtnSites.Content = LocalizationService.T("BtnSites");
        BtnCompare.Content = LocalizationService.T("BtnCompare");
        BtnMultiRename.Content = LocalizationService.T("BtnMultiRename");
        BtnFolderSizes.Content = LocalizationService.T("BtnFolderSizes");
        BtnHash.Content = LocalizationService.T("BtnHash");
        BtnZip.Content = LocalizationService.T("BtnZip");
        BtnUnzip.Content = LocalizationService.T("BtnUnzip");
        BtnTerminal.Content = LocalizationService.T("BtnTerminal");
        BtnF2.Content = LocalizationService.T("F2");
        BtnF3.Content = LocalizationService.T("F3");
        BtnF4.Content = LocalizationService.T("F4");
        BtnF5.Content = LocalizationService.T("F5");
        BtnF6.Content = LocalizationService.T("F6");
        BtnF7.Content = LocalizationService.T("F7");
        BtnF8.Content = LocalizationService.T("F8");
        BtnSpaceQL.Content = LocalizationService.T("Space");
        RunAuthorPrefix.Text = LocalizationService.T("AuthorPrefix");
        TxtFooterLeft.Text = LocalizationService.T("FooterTag");
        TxtFooterRight.Text = LocalizationService.CurrentCode == "pl"
            ? "Tab: Zmień panel  •  Spacja: Quick Look  •  Ctrl+F: Filtr"
            : "Tab: Switch Panel  •  Space: Quick Look  •  Ctrl+F: Filter";

        void SetCols(DataGrid g)
        {
            g.Columns[1].Header = LocalizationService.T("ColName");
            g.Columns[2].Header = LocalizationService.T("ColExt");
            g.Columns[3].Header = LocalizationService.T("ColSize");
            g.Columns[4].Header = LocalizationService.T("ColMod");
            g.Columns[5].Header = LocalizationService.T("ColAttr");
        }
        SetCols(GridLeft); SetCols(GridRight);
    }

    private void BtnToggleTheme_Click(object sender, RoutedEventArgs e) => ApplyTheme(!_isLightTheme, true);

    private void LoadThemePreference()
    {
        try { if (File.Exists(SettingsPath) && File.ReadAllText(SettingsPath).Contains("theme=light")) ApplyTheme(true, false); } catch { }
    }

    private void ApplyTheme(bool isLight, bool save)
    {
        _isLightTheme = isLight;
        var res = System.Windows.Application.Current.Resources;
        if (isLight)
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xF1, 0xF5, 0xF9), Color.FromRgb(0xE2, 0xE8, 0xF0), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF8, 0xFA, 0xFC), 45);
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));
            res["BgPopup"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7));
            res["CmpUniqueBg"] = new SolidColorBrush(Color.FromRgb(0xDB, 0xEA, 0xFE));
            res["CmpNewerBg"] = new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7));
            res["CmpDiffBg"] = new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7));
            BtnToggleTheme.Content = "☾";
        }
        else
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x07, 0x0D, 0x1A), Color.FromRgb(0x07, 0x0B, 0x16), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x14, 0x1F, 0x34), Color.FromRgb(0x0E, 0x17, 0x28), 45);
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0x1B, 0x26, 0x3B));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0x28, 0x37, 0x50));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0x0D, 0x15, 0x26));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0x14, 0x1F, 0x33));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0x15, 0x20, 0x36));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0x16, 0x23, 0x3A));
            res["BgPopup"] = new SolidColorBrush(Color.FromRgb(0x12, 0x1C, 0x2E));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0x23, 0x32, 0x4D));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0x1B, 0x28, 0x40));
            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
            res["CmpUniqueBg"] = new SolidColorBrush(Color.FromRgb(0x1A, 0x32, 0x52));
            res["CmpNewerBg"] = new SolidColorBrush(Color.FromRgb(0x14, 0x38, 0x2A));
            res["CmpDiffBg"] = new SolidColorBrush(Color.FromRgb(0x3E, 0x2D, 0x12));
            BtnToggleTheme.Content = "◐";
        }
        UpdateActiveBorder();
        if (save) try { Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!); File.WriteAllText(SettingsPath, isLight ? "theme=light" : "theme=dark"); } catch { }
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
        SavePng(Path.Combine(outDir, "01-dual-pane.png"));

        BtnCompare_Click(this, new RoutedEventArgs());
        GridLeft.Items.Refresh();
        GridRight.Items.Refresh();
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "02-compare.png"));

        foreach (var it in _leftItems) it.CompareTag = "";
        foreach (var it in _rightItems) it.CompareTag = "";
        GridLeft.Items.Refresh();
        GridRight.Items.Refresh();
        bool origLight = _isLightTheme;
        ApplyTheme(!origLight, false);
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "03-light-mode.png"));
        ApplyTheme(origLight, false);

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
