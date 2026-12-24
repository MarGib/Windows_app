using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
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
using ContextMenu = System.Windows.Controls.ContextMenu;
using DataFormats = System.Windows.DataFormats;
using DataGrid = System.Windows.Controls.DataGrid;
using DataObject = System.Windows.DataObject;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MenuItem = System.Windows.Controls.MenuItem;
using MessageBox = System.Windows.MessageBox;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using Point = System.Windows.Point;
using TextBox = System.Windows.Controls.TextBox;

namespace NovaCommander;

public partial class MainWindow : Window
{
    private bool _leftActive = true;
    private bool _isLightTheme;
    private bool _showHidden;
    private bool _showPreviewPane;
    private bool _confirmDelete = true;
    private int _tooltipDelayMs = 1800;
    private double _listFontSize = 12;
    private string _defaultSort = "date_desc";
    private string _leftSortMember = "Modified";
    private System.ComponentModel.ListSortDirection _leftSortDir = System.ComponentModel.ListSortDirection.Descending;
    private string _leftSortedPath = "";
    private string _rightSortMember = "Modified";
    private System.ComponentModel.ListSortDirection _rightSortDir = System.ComponentModel.ListSortDirection.Descending;
    private string _rightSortedPath = "";
    private Point _dragStartPoint;
    private List<string> _cachedDrives = new() { @"C:\" };

    private readonly List<PanelTabState> _leftTabs = new();
    private int _leftTabIdx;
    private readonly List<PanelTabState> _rightTabs = new();
    private int _rightTabIdx;

    private List<FileEntryItem> _leftItems = new();
    private List<FileEntryItem> _rightItems = new();
    private System.Threading.CancellationTokenSource? _leftSizeCts;
    private System.Threading.CancellationTokenSource? _rightSizeCts;

    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.0) };
    private readonly DispatcherTimer _autoSyncTimer = new() { Interval = TimeSpan.FromSeconds(60) };
    private bool _autoSyncEnabled;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NovaCommander", "settings.ini");

    public MainWindow()
    {
        InitializeComponent();

        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); ToastBorder.Visibility = Visibility.Collapsed; };
        _autoSyncTimer.Tick += async (_, _) =>
        {
            if (!_leftTabs[_leftTabIdx].IsRemote && !_rightTabs[_rightTabIdx].IsRemote)
            {
                int n = PowerFeaturesService.ShowSyncDialog(this, _leftTabs[_leftTabIdx].Path, _rightTabs[_rightTabIdx].Path);
                if (n > 0) { await RefreshPanelAsync(true); await RefreshPanelAsync(false); }
            }
        };
        ListTransfers.ItemsSource = TransferService.Jobs;

        CmbLanguage.ItemsSource = LocalizationService.SupportedLanguages;
        CmbLanguage.SelectedValuePath = "Code";
        CmbLanguage.SelectedValue = LocalizationService.CurrentCode;
        LocalizationService.LanguageChanged += () => Dispatcher.Invoke(ApplyLanguage);

        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string defLeft = Path.Combine(user, "Downloads");
        string defRight = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        _leftTabs.Add(new PanelTabState { Path = Directory.Exists(defLeft) ? defLeft : user });
        _rightTabs.Add(new PanelTabState { Path = Directory.Exists(defRight) ? defRight : user });

        LoadPreferences();
        ApplyLanguage();

        WindowChromeHelper.AttachWorkAreaFix(this);
        Closing += (_, _) => SavePreferences();
        StateChanged += (_, _) =>
        {
            RootFrame.Margin = new Thickness(0);
            BtnWinMax.Content = WindowState == WindowState.Maximized ? "❐" : "☐";
        };

        ContentRendered += (_, _) =>
        {
            Cursor = System.Windows.Input.Cursors.Arrow;
            Activate();
        };

        Loaded += async (_, _) =>
        {
            Cursor = System.Windows.Input.Cursors.Arrow;
            await Task.WhenAll(
                RefreshPanelAsync(isLeft: true, focusGrid: false),
                RefreshPanelAsync(isLeft: false, focusGrid: false));
            _leftActive = true;
            UpdateActiveBorder();
            if (GridLeft.Items.Count > 0)
            {
                GridLeft.SelectedIndex = 0;
                GridLeft.CurrentCell = new DataGridCellInfo(GridLeft.Items[0], GridLeft.Columns[1]);
                GridLeft.ScrollIntoView(GridLeft.Items[0]);
            }
            FocusGridRow(GridLeft);

            // Discover extra drives asynchronously so startup never waits on cloud/network drives
            _ = Task.Run(() =>
            {
                var found = DriveInfo.GetDrives().Where(x => { try { return x.IsReady; } catch { return false; } }).Select(d => d.RootDirectory.FullName).ToList();
                if (found.Count > 0) Dispatcher.Invoke(() =>
                {
                    _cachedDrives = found;
                    BuildDriveBar(LeftDrivesBar, true);
                    BuildDriveBar(RightDrivesBar, false);
                });
            });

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

    private List<FileEntryItem> GetSelectedItems(DataGrid grid) =>
        grid.SelectedItems.OfType<FileEntryItem>().Where(x => !x.IsParentEntry).ToList();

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
        foreach (var root in _cachedDrives)
        {
            var btn = new Button
            {
                Content = $"🖴 {root.TrimEnd('\\')}",
                Style = (Style)FindResource("DriveChipButton"),
                Foreground = (Brush)FindResource("AccentBlue"),
                Padding = new Thickness(7, 2, 7, 2)
            };
            btn.Click += async (_, _) => await NavigateAsync(isLeft, root);
            bar.Children.Add(btn);
        }
        // Subtle separator between drives and quick locations
        bar.Children.Add(new Border
        {
            Width = 1, Height = 14, Margin = new Thickness(5, 0, 6, 0),
            Background = (Brush)FindResource("BorderControl"),
            VerticalAlignment = VerticalAlignment.Center
        });
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        void AddQuick(string icon, string label, string path)
        {
            if (!Directory.Exists(path)) return;
            var b = new Button
            {
                Content = $"{icon} {label}",
                Style = (Style)FindResource("DriveChipButton"),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 3, 0)
            };
            b.Click += async (_, _) => await NavigateAsync(isLeft, path);
            bar.Children.Add(b);
        }
        bool pl = LocalizationService.CurrentCode == "pl";
        AddQuick("🖥", pl ? "Pulpit" : "Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        AddQuick("⬇", pl ? "Pobrane" : "Downloads", Path.Combine(user, "Downloads"));
        AddQuick("📄", pl ? "Dokumenty" : "Docs", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        string oneDrive = Path.Combine(user, "OneDrive");
        if (Directory.Exists(oneDrive)) AddQuick("☁", "OneDrive", oneDrive);
    }

    private void RenderBreadcrumbs(bool isLeft)
    {
        var panel = isLeft ? LeftBreadcrumbs : RightBreadcrumbs;
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        panel.Children.Clear();
        if (tab.IsRemote || string.IsNullOrWhiteSpace(tab.Path)) return;

        var parts = tab.Path.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
        string running = "";
        for (int i = 0; i < parts.Length; i++)
        {
            running = i == 0 ? parts[i] + "\\" : Path.Combine(running, parts[i]);
            string cap = running;
            var b = new Button
            {
                Content = parts[i],
                Style = (Style)FindResource("DriveChipButton"),
                Padding = new Thickness(5, 1, 5, 1),
                FontSize = 10.5,
                Margin = new Thickness(0)
            };
            b.Click += async (_, _) => await NavigateAsync(isLeft, cap);
            panel.Children.Add(b);
            if (i < parts.Length - 1)
                panel.Children.Add(new TextBlock { Text = " › ", Foreground = (Brush)FindResource("TextMuted"), VerticalAlignment = VerticalAlignment.Center, FontSize = 11 });
        }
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

    private async Task NavigateAsync(bool isLeft, string path, RemoteSite? remote = null, string? password = null, bool recordHistory = true)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        if (recordHistory && !tab.IsRemote && remote == null && !string.Equals(tab.Path, path, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(tab.Path))
        {
            tab.BackStack.Push(tab.Path);
            tab.ForwardStack.Clear();
        }
        tab.Path = path;
        tab.RemoteSite = remote;
        tab.SessionPassword = password;
        if (remote == null && Directory.Exists(path)) SavePreferences();
        await RefreshPanelAsync(isLeft);
    }

    private async Task RefreshPanelAsync(bool isLeft, bool focusGrid = false, string? selectName = null, int? selectIndex = null)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        var tbPath = isLeft ? TxtLeftPath : TxtRightPath;
        var grid = isLeft ? GridLeft : GridRight;
        tbPath.Text = tab.IsRemote ? $"{tab.RemoteSite!.Protocol.ToLowerInvariant()}://{tab.RemoteSite.Host}:{tab.RemoteSite.Port}{tab.Path}" : tab.Path;
        RenderTabs(isLeft);
        RenderBreadcrumbs(isLeft);

        List<FileEntryItem> items;
        if (tab.IsRemote && tab.RemoteSite != null)
        {
            try { items = await RemoteClientService.ListFtpAsync(tab.RemoteSite, tab.Path, tab.SessionPassword); }
            catch (Exception ex) { ShowToast($"Remote error: {ex.Message}"); items = new(); }
        }
        else items = await FileSystemService.ListDirectoryAsync(tab.Path, _showHidden);

        if (isLeft) _leftItems = items; else _rightItems = items;

        // If navigated to a DIFFERENT folder -> apply configured default sort; otherwise PRESERVE user's active sort!
        string curPath = tab.IsRemote ? $"{tab.RemoteSite!.Host}:{tab.Path}" : tab.Path;
        if (isLeft)
        {
            if (!curPath.Equals(_leftSortedPath, StringComparison.OrdinalIgnoreCase))
            {
                (_leftSortMember, _leftSortDir) = ParseSortPreset(_defaultSort);
                _leftSortedPath = curPath;
            }
            SortPanelList(ref _leftItems, _leftSortMember, _leftSortDir);
            UpdateSortHeaderArrows(GridLeft, _leftSortMember, _leftSortDir);
        }
        else
        {
            if (!curPath.Equals(_rightSortedPath, StringComparison.OrdinalIgnoreCase))
            {
                (_rightSortMember, _rightSortDir) = ParseSortPreset(_defaultSort);
                _rightSortedPath = curPath;
            }
            SortPanelList(ref _rightItems, _rightSortMember, _rightSortDir);
            UpdateSortHeaderArrows(GridRight, _rightSortMember, _rightSortDir);
        }

        ApplyFilter(isLeft);
        UpdatePanelFooter(isLeft);

        if (grid.Items.Count > 0)
        {
            int targetIdx = 0;
            if (!string.IsNullOrEmpty(selectName))
            {
                for (int i = 0; i < grid.Items.Count; i++)
                {
                    if (grid.Items[i] is FileEntryItem fe && fe.Name.Equals(selectName, StringComparison.OrdinalIgnoreCase))
                    { targetIdx = i; break; }
                }
            }
            else if (selectIndex.HasValue)
            {
                targetIdx = Math.Max(0, Math.Min(selectIndex.Value, grid.Items.Count - 1));
            }
            grid.SelectedIndex = targetIdx;
            grid.CurrentCell = new DataGridCellInfo(grid.Items[targetIdx], grid.Columns[1]);
            grid.ScrollIntoView(grid.Items[targetIdx]);
        }
        if (focusGrid)
            FocusGridRow(grid);

        // Automatically compute folder sizes in background (cached & instantly cancelled on navigation)
        if (!tab.IsRemote && items.Any(x => x.IsDirectory && !x.IsParentEntry && x.SizeBytes == 0))
        {
            if (isLeft) { _leftSizeCts?.Cancel(); _leftSizeCts = new System.Threading.CancellationTokenSource(); }
            else { _rightSizeCts?.Cancel(); _rightSizeCts = new System.Threading.CancellationTokenSource(); }
            var ct = (isLeft ? _leftSizeCts : _rightSizeCts)!.Token;
            var snapshot = items;
            _ = FileSystemService.CalculateFolderSizesAsync(snapshot, ct, () =>
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    if (ct.IsCancellationRequested) return;
                    if (isLeft && _leftSortMember == "SizeBytes") { SortPanelList(ref _leftItems, _leftSortMember, _leftSortDir); ApplyFilter(true); }
                    else if (!isLeft && _rightSortMember == "SizeBytes") { SortPanelList(ref _rightItems, _rightSortMember, _rightSortDir); ApplyFilter(false); }
                    UpdatePanelFooter(isLeft);
                }));
            });
        }
    }

    private void FocusGridRow(DataGrid grid)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            if (grid.Items.Count == 0)
            {
                grid.Focus();
                FocusManager.SetFocusedElement(this, grid);
                Keyboard.Focus(grid);
                return;
            }
            if (grid.SelectedIndex < 0) grid.SelectedIndex = 0;
            var item = grid.SelectedItem;
            if (item != null) grid.ScrollIntoView(item);
            grid.CurrentCell = new DataGridCellInfo(grid.Items[grid.SelectedIndex], grid.Columns[1]);
            grid.Focus();
            FocusManager.SetFocusedElement(this, grid);
            if (grid.ItemContainerGenerator.ContainerFromIndex(grid.SelectedIndex) is DataGridRow row)
            {
                row.IsSelected = true;
                row.Focus();
                Keyboard.Focus(row);
                // Force cell-level focus so Arrow Up/Down and Enter work on first keypress
                var req = new TraversalRequest(FocusNavigationDirection.First);
                row.MoveFocus(req);
            }
            else
            {
                Keyboard.Focus(grid);
            }
        }));
    }

    private void Row_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        if (sender is DataGridRow row && row.Item is FileEntryItem item)
        {
            ToolTipService.SetInitialShowDelay(row, _tooltipDelayMs);
            bool pl = LocalizationService.CurrentCode == "pl";
            row.ToolTip = FileSystemService.BuildHoverTooltip(item, pl);
        }
    }

    private static (string Member, System.ComponentModel.ListSortDirection Dir) ParseSortPreset(string preset) => preset switch
    {
        "date_asc" => ("Modified", System.ComponentModel.ListSortDirection.Ascending),
        "name_asc" => ("Name", System.ComponentModel.ListSortDirection.Ascending),
        "size_desc" => ("SizeBytes", System.ComponentModel.ListSortDirection.Descending),
        "ext_asc" => ("Extension", System.ComponentModel.ListSortDirection.Ascending),
        _ => ("Modified", System.ComponentModel.ListSortDirection.Descending)
    };

    private static void SortPanelList(ref List<FileEntryItem> items, string member, System.ComponentModel.ListSortDirection dir)
    {
        bool desc = dir == System.ComponentModel.ListSortDirection.Descending;
        var parent = items.Where(x => x.IsParentEntry).ToList();
        var rest = items.Where(x => !x.IsParentEntry);

        IEnumerable<FileEntryItem> ordered = member switch
        {
            "SizeBytes" => desc
                ? rest.OrderByDescending(x => x.SizeBytes).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance)
                : rest.OrderBy(x => x.SizeBytes).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance),
            "Modified" => desc
                ? rest.OrderByDescending(x => x.Modified).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance)
                : rest.OrderBy(x => x.Modified).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance),
            "Extension" => desc
                ? rest.OrderByDescending(x => x.IsDirectory).ThenByDescending(x => x.Extension, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance)
                : rest.OrderByDescending(x => x.IsDirectory).ThenBy(x => x.Extension, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance),
            "FileKind" => desc
                ? rest.OrderByDescending(x => x.FileKind).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance)
                : rest.OrderBy(x => x.FileKind).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance),
            _ => desc
                ? rest.OrderByDescending(x => x.IsDirectory).ThenByDescending(x => x.Name, ProToolsService.NaturalSortComparer.Instance)
                : rest.OrderByDescending(x => x.IsDirectory).ThenBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance)
        };
        items = parent.Concat(ordered).ToList();
    }

    private static void UpdateSortHeaderArrows(DataGrid grid, string member, System.ComponentModel.ListSortDirection dir)
    {
        foreach (var col in grid.Columns)
        {
            string m = col.SortMemberPath ?? "";
            if (string.IsNullOrEmpty(m) && col is DataGridBoundColumn bc && bc.Binding is System.Windows.Data.Binding b)
                m = b.Path?.Path ?? "";
            col.SortDirection = m.Equals(member, StringComparison.OrdinalIgnoreCase) ? dir : null;
        }
    }

    private void GridLeft_Sorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        string m = e.Column.SortMemberPath ?? "Name";
        var dir = (_leftSortMember == m && _leftSortDir == System.ComponentModel.ListSortDirection.Ascending)
            ? System.ComponentModel.ListSortDirection.Descending
            : System.ComponentModel.ListSortDirection.Ascending;
        _leftSortMember = m; _leftSortDir = dir;
        SortPanelList(ref _leftItems, m, dir);
        UpdateSortHeaderArrows(GridLeft, m, dir);
        ApplyFilter(true);
    }

    private void GridRight_Sorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        string m = e.Column.SortMemberPath ?? "Name";
        var dir = (_rightSortMember == m && _rightSortDir == System.ComponentModel.ListSortDirection.Ascending)
            ? System.ComponentModel.ListSortDirection.Descending
            : System.ComponentModel.ListSortDirection.Ascending;
        _rightSortMember = m; _rightSortDir = dir;
        SortPanelList(ref _rightItems, m, dir);
        UpdateSortHeaderArrows(GridRight, m, dir);
        ApplyFilter(false);
    }

    private void ApplyFilter(bool isLeft)
    {
        var src = isLeft ? _leftItems : _rightItems;
        var q = (isLeft ? TxtLeftFilter : TxtRightFilter).Text.Trim();
        var grid = isLeft ? GridLeft : GridRight;
        grid.ItemsSource = string.IsNullOrEmpty(q)
            ? src
            : src.Where(x => x.IsParentEntry || x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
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
        long totalBytes = items.Where(x => !x.IsParentEntry).Sum(x => x.SizeBytes);
        var sel = GetSelectedItems(grid);
        long selBytes = sel.Sum(x => x.SizeBytes);

        txtStatus.Text = sel.Count > 0
            ? (pl ? $"Zazn.: {sel.Count}/{realCount} ({FileEntryItem.FormatBytes(selBytes)})  •  Razem: {FileEntryItem.FormatBytes(totalBytes)}"
                  : $"Sel: {sel.Count}/{realCount} ({FileEntryItem.FormatBytes(selBytes)})  •  Total: {FileEntryItem.FormatBytes(totalBytes)}")
            : (totalBytes > 0
                ? (pl ? $"{realCount} elem.  •  Razem: {FileEntryItem.FormatBytes(totalBytes)}" : $"{realCount} items  •  Total: {FileEntryItem.FormatBytes(totalBytes)}")
                : (pl ? $"{realCount} elem." : $"{realCount} items"));
        if (tab.IsRemote) txtFree.Text = tab.RemoteSite!.Protocol;
        else
        {
            string p = tab.Path;
            _ = Task.Run(() => FileSystemService.GetDriveFreeText(p)).ContinueWith(t =>
                Dispatcher.Invoke(() => { if (t.Status == TaskStatus.RanToCompletion) txtFree.Text = t.Result; }));
        }
    }

    private void UpdateInlinePreview(FileEntryItem? item)
    {
        if (!_showPreviewPane || item == null || item.IsParentEntry || item.IsRemote)
        {
            ImgLivePreview.Visibility = Visibility.Collapsed;
            TxtLivePreview.Visibility = Visibility.Collapsed;
            return;
        }
        TxtPreviewTitle.Text = item.Name;
        TxtPreviewMeta.Text = $"{item.SizeDisplay} • {item.ModifiedDisplay}\n{item.FullPath}";

        string ext = item.Extension.ToLowerInvariant();
        if (!item.IsDirectory && (ext is "jpg" or "jpeg" or "png" or "bmp" or "gif" or "ico" or "tif" or "tiff"))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(item.FullPath);
                bmp.DecodePixelWidth = 360;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                ImgLivePreview.Source = bmp;
                ImgLivePreview.Visibility = Visibility.Visible;
                TxtLivePreview.Visibility = Visibility.Collapsed;
                return;
            }
            catch { }
        }
        if (!item.IsDirectory && (ext is "txt" or "md" or "csv" or "json" or "xml" or "log" or "ini" or "cs" or "py" or "js" or "ts" or "html" or "css" or "bat" or "ps1" or "yml"))
        {
            try
            {
                string s = File.ReadAllText(item.FullPath, Encoding.UTF8);
                TxtLivePreview.Text = s.Length > 4000 ? s.Substring(0, 4000) + "\n..." : s;
                TxtLivePreview.Visibility = Visibility.Visible;
                ImgLivePreview.Visibility = Visibility.Collapsed;
                return;
            }
            catch { }
        }
        ImgLivePreview.Visibility = Visibility.Collapsed;
        TxtLivePreview.Text = item.IsDirectory ? (LocalizationService.CurrentCode == "pl" ? "Folder — naciśnij Spację, aby podejrzeć zawartość." : "Folder — press Space to inspect contents.") : (LocalizationService.CurrentCode == "pl" ? "Naciśnij Spację, aby otworzyć Quick Look." : "Press Space for Quick Look.");
        TxtLivePreview.Visibility = Visibility.Visible;
    }

    // DRAG & DROP (Left <-> Right AND from Windows Explorer)
    private void Grid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
    }

    private void Grid_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        Point pos = e.GetPosition(null);
        Vector diff = _dragStartPoint - pos;
        if (Math.Abs(diff.X) < 10 && Math.Abs(diff.Y) < 10) return;

        if (sender is not DataGrid grid) return;
        var sel = GetSelectedItems(grid).Where(i => !i.IsRemote).Select(i => i.FullPath).ToArray();
        if (sel.Length == 0) return;

        var data = new DataObject(DataFormats.FileDrop, sel);
        DragDrop.DoDragDrop(grid, data, DragDropEffects.Copy | DragDropEffects.Move);
    }

    private void Grid_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effects = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? DragDropEffects.Move : DragDropEffects.Copy;
        else e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private async void GridLeft_Drop(object sender, DragEventArgs e) => await HandleDropAsync(true, e);
    private async void GridRight_Drop(object sender, DragEventArgs e) => await HandleDropAsync(false, e);

    private async Task HandleDropAsync(bool toLeft, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        var destTab = toLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        if (destTab.IsRemote) { ShowToast("Drop onto local panel."); return; }

        bool isMove = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var entries = paths.Where(p => File.Exists(p) || Directory.Exists(p)).Select(p =>
        {
            bool isDir = Directory.Exists(p);
            return new FileEntryItem { Name = Path.GetFileName(p), FullPath = p, IsDirectory = isDir, SizeBytes = isDir ? 0 : new FileInfo(p).Length };
        }).ToList();

        QueueBorder.Visibility = Visibility.Visible;
        await TransferService.RunLocalCopyOrMoveAsync(
            entries, destTab.Path, isMove,
            job => Dispatcher.Invoke(() => TransferService.Jobs.Insert(0, job)),
            () => Dispatcher.Invoke(async () => { await RefreshPanelAsync(true); await RefreshPanelAsync(false); }));
    }

    // EVENTS
    private void LeftPanel_MouseDown(object sender, MouseButtonEventArgs e) { _leftActive = true; UpdateActiveBorder(); }
    private void RightPanel_MouseDown(object sender, MouseButtonEventArgs e) { _leftActive = false; UpdateActiveBorder(); }
    private void GridLeft_GotFocus(object sender, RoutedEventArgs e) { _leftActive = true; UpdateActiveBorder(); }
    private void GridRight_GotFocus(object sender, RoutedEventArgs e) { _leftActive = false; UpdateActiveBorder(); }
    private void GridLeft_SelectionChanged(object sender, SelectionChangedEventArgs e) { UpdatePanelFooter(true); if (_leftActive) UpdateInlinePreview(GridLeft.SelectedItem as FileEntryItem); }
    private void GridRight_SelectionChanged(object sender, SelectionChangedEventArgs e) { UpdatePanelFooter(false); if (!_leftActive) UpdateInlinePreview(GridRight.SelectedItem as FileEntryItem); }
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
    private async void BtnLeftBack_Click(object sender, RoutedEventArgs e) => await GoBackAsync(true);
    private async void BtnRightBack_Click(object sender, RoutedEventArgs e) => await GoBackAsync(false);
    private async void BtnLeftForward_Click(object sender, RoutedEventArgs e) => await GoForwardAsync(true);
    private async void BtnRightForward_Click(object sender, RoutedEventArgs e) => await GoForwardAsync(false);

    private void BtnLeftBookmark_Click(object sender, RoutedEventArgs e) => ShowBookmarksMenu(sender as Button, true);
    private void BtnRightBookmark_Click(object sender, RoutedEventArgs e) => ShowBookmarksMenu(sender as Button, false);

    private void ShowBookmarksMenu(Button? anchor, bool isLeft)
    {
        if (anchor == null) return;
        bool pl = LocalizationService.CurrentCode == "pl";
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        var menu = new ContextMenu();
        var miToggle = new MenuItem { Header = pl ? "★ Dodaj / usuń bieżący folder" : "★ Toggle current folder" };
        miToggle.Click += (_, _) => { if (!tab.IsRemote) { PowerFeaturesService.ToggleBookmark(tab.Path); ShowToast(pl ? "Zaktualizowano zakładki." : "Bookmarks updated."); } };
        menu.Items.Add(miToggle);
        var bms = PowerFeaturesService.LoadBookmarks();
        if (bms.Count > 0) menu.Items.Add(new Separator());
        foreach (var bm in bms)
        {
            var mi = new MenuItem { Header = $"📁 {bm}" };
            mi.Click += async (_, _) => await NavigateAsync(isLeft, bm);
            menu.Items.Add(mi);
        }
        menu.PlacementTarget = anchor;
        menu.IsOpen = true;
    }

    private async Task GoBackAsync(bool isLeft)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        if (tab.BackStack.Count == 0) return;
        tab.ForwardStack.Push(tab.Path);
        await NavigateAsync(isLeft, tab.BackStack.Pop(), recordHistory: false);
    }

    private async Task GoForwardAsync(bool isLeft)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        if (tab.ForwardStack.Count == 0) return;
        tab.BackStack.Push(tab.Path);
        await NavigateAsync(isLeft, tab.ForwardStack.Pop(), recordHistory: false);
    }

    private async Task GoUpAsync(bool isLeft)
    {
        var tab = isLeft ? _leftTabs[_leftTabIdx] : _rightTabs[_rightTabIdx];
        string leavingName = Path.GetFileName(tab.Path.TrimEnd('\\', '/'));
        if (tab.IsRemote)
        {
            string trimmed = tab.Path.TrimEnd('/');
            int idx = trimmed.LastIndexOf('/');
            await NavigateAsync(isLeft, idx <= 0 ? "/" : trimmed.Substring(0, idx), tab.RemoteSite, tab.SessionPassword);
            return;
        }
        var p = Directory.GetParent(tab.Path);
        if (p != null)
        {
            tab.BackStack.Push(tab.Path);
            tab.ForwardStack.Clear();
            tab.Path = p.FullName;
            SavePreferences();
            await RefreshPanelAsync(isLeft, focusGrid: true, selectName: leavingName);
        }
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
        if (item.IsParentEntry) { await GoUpAsync(isLeft); return; }
        if (item.IsDirectory)
        {
            tab.BackStack.Push(tab.Path);
            tab.ForwardStack.Clear();
            tab.Path = item.FullPath;
            SavePreferences();
            await RefreshPanelAsync(isLeft, focusGrid: true);
            return;
        }
        if (!tab.IsRemote && item.Extension.Equals("ZIP", StringComparison.OrdinalIgnoreCase))
        {
            ProDialogsService.ShowZipBrowser(this, item.FullPath, OppositeTab.Path);
            await RefreshPanelAsync(!isLeft);
            return;
        }
        if (tab.IsRemote) { ShowToast("Use F5 Copy to download remote file."); return; }
        try { Process.Start(new ProcessStartInfo(item.FullPath) { UseShellExecute = true }); } catch { }
    }

    // KEYBOARD SHORTCUTS
    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool typing = Keyboard.FocusedElement is TextBox;

        if (e.Key == Key.F2) { BtnF2Rename_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F3) { BtnQuickLook_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F4) { BtnF4Edit_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F5) { if (Keyboard.Modifiers == ModifierKeys.Control) await RefreshPanelAsync(_leftActive); else BtnF5Copy_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F6) { BtnF6Move_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F7) { BtnF7MkDir_Click(sender, e); e.Handled = true; return; }
        if (e.Key == Key.F8) { BtnF8Delete_Click(sender, e); e.Handled = true; return; }

        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.F) { BtnSearch_Click(sender, e); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { var box = _leftActive ? TxtLeftFilter : TxtRightFilter; box.Focus(); box.SelectAll(); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.H) { BtnToggleHidden_Click(sender, e); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Q) { BtnTogglePreviewPane_Click(sender, e); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.R) { await RefreshPanelAsync(_leftActive); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D) { BtnDuplicateHere_Click(sender, e); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.T) { if (_leftActive) BtnLeftAddTab_Click(sender, e); else BtnRightAddTab_Click(sender, e); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.W) { await CloseActiveTabAsync(); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Tab) { await NextTabAsync(); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey == Key.Left) { await GoBackAsync(_leftActive); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey == Key.Right) { await GoForwardAsync(_leftActive); e.Handled = true; return; }
        if (typing) return;

        if (e.Key == Key.Tab) { _leftActive = !_leftActive; UpdateActiveBorder(); FocusGridRow(ActiveGrid); e.Handled = true; }
        else if (e.Key == Key.Space) { BtnQuickLook_Click(sender, e); e.Handled = true; }
        else if (e.Key == Key.Back) { await GoUpAsync(_leftActive); e.Handled = true; }
        else if (e.Key == Key.Enter) { await OpenSelectedAsync(_leftActive); e.Handled = true; }
        else if (e.Key == Key.Insert)
        {
            var g = ActiveGrid;
            if (g.SelectedItem is FileEntryItem cur && !cur.IsParentEntry)
            {
                if (g.SelectedItems.Contains(cur)) g.SelectedItems.Remove(cur);
                else g.SelectedItems.Add(cur);
                int next = Math.Min(g.Items.Count - 1, g.SelectedIndex + 1);
                g.SelectedIndex = next;
                if (g.Items[next] != null) g.ScrollIntoView(g.Items[next]);
                FocusGridRow(g);
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Delete) { BtnF8Delete_Click(sender, e); e.Handled = true; }
    }

    // CORE ACTIONS
    private void BtnQuickLook_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) { ShowToast("Quick Look works on local files (F5 to download)."); return; }
        if (ActiveGrid.SelectedItem is FileEntryItem item && !item.IsParentEntry) QuickLookService.Show(this, item.FullPath);
    }

    private async void BtnF4Edit_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || ActiveGrid.SelectedItem is not FileEntryItem item || item.IsDirectory)
        {
            string? name = DialogsService.PromptText(this, "New File", "File name:", "notes.txt");
            if (string.IsNullOrWhiteSpace(name)) return;
            string p = Path.Combine(ActiveTab.Path, name!.Trim());
            if (!File.Exists(p)) File.WriteAllText(p, "");
            EditorService.OpenEditor(this, p);
            await RefreshPanelAsync(_leftActive);
            return;
        }
        if (EditorService.OpenEditor(this, item.FullPath))
            await RefreshPanelAsync(_leftActive);
    }

    private async void BtnDuplicateHere_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote || ActiveGrid.SelectedItem is not FileEntryItem item || item.IsParentEntry || item.IsDirectory) return;
        try
        {
            string dir = Path.GetDirectoryName(item.FullPath)!;
            string dst = Path.Combine(dir, Path.GetFileNameWithoutExtension(item.Name) + "_copy" + Path.GetExtension(item.Name));
            File.Copy(item.FullPath, dst, overwrite: false);
            await RefreshPanelAsync(_leftActive, focusGrid: true, selectName: Path.GetFileName(dst));
            ShowToast($"Duplicated → {Path.GetFileName(dst)}");
        }
        catch (Exception ex) { ShowToast(ex.Message); }
    }

    private async void MiOpen_Click(object sender, RoutedEventArgs e) => await OpenSelectedAsync(_leftActive);
    private void MiReveal_Click(object sender, RoutedEventArgs e) { if (!ActiveTab.IsRemote && ActiveGrid.SelectedItem is FileEntryItem item && !item.IsParentEntry) try { Process.Start("explorer.exe", $"/select,\"{item.FullPath}\""); } catch { } }
    private void MiCopyPath_Click(object sender, RoutedEventArgs e) { if (ActiveGrid.SelectedItem is FileEntryItem item) try { System.Windows.Clipboard.SetText(item.FullPath); ShowToast("Copied path."); } catch { } }

    private async void BtnF2Rename_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote || ActiveGrid.SelectedItem is not FileEntryItem item || item.IsParentEntry) return;
        string? newName = DialogsService.PromptText(this, "Rename", item.Name, item.Name);
        if (string.IsNullOrWhiteSpace(newName) || newName == item.Name) { FocusGridRow(ActiveGrid); return; }
        try
        {
            string cleanName = newName!.Trim();
            string dest = Path.Combine(Path.GetDirectoryName(item.FullPath)!, cleanName);
            if (item.IsDirectory) Directory.Move(item.FullPath, dest); else File.Move(item.FullPath, dest);
            await RefreshPanelAsync(_leftActive, focusGrid: true, selectName: cleanName);
            ShowToast($"Renamed → {cleanName}");
        }
        catch (Exception ex) { ShowToast(ex.Message); FocusGridRow(ActiveGrid); }
    }

    private async void BtnF7MkDir_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        string? name = DialogsService.PromptText(this, "New Folder", "Folder name:", "New Folder");
        if (string.IsNullOrWhiteSpace(name)) { FocusGridRow(ActiveGrid); return; }
        try
        {
            string cleanName = name!.Trim();
            Directory.CreateDirectory(Path.Combine(ActiveTab.Path, cleanName));
            await RefreshPanelAsync(_leftActive, focusGrid: true, selectName: cleanName);
            ShowToast($"Created: {cleanName}");
        }
        catch (Exception ex) { ShowToast(ex.Message); FocusGridRow(ActiveGrid); }
    }

    private async void BtnF5Copy_Click(object sender, RoutedEventArgs e) => await StartTransferAsync(false);
    private async void BtnF6Move_Click(object sender, RoutedEventArgs e) => await StartTransferAsync(true);

    private async Task StartTransferAsync(bool isMove)
    {
        var items = GetSelectedItems(ActiveGrid);
        if (items.Count == 0) { ShowToast("Select files or folders first."); return; }

        if (ActiveTab.IsRemote && !OppositeTab.IsRemote && !isMove)
        {
            foreach (var it in items.Where(i => !i.IsDirectory))
                try { await RemoteClientService.DownloadFtpFileAsync(ActiveTab.RemoteSite!, it.FullPath, Path.Combine(OppositeTab.Path, it.Name), ActiveTab.SessionPassword); } catch (Exception ex) { ShowToast(ex.Message); }
            await RefreshPanelAsync(!_leftActive);
            ShowToast($"Downloaded {items.Count} file(s).");
            return;
        }
        if (!ActiveTab.IsRemote && OppositeTab.IsRemote && !isMove)
        {
            foreach (var it in items.Where(i => !i.IsDirectory))
                try { await RemoteClientService.UploadFtpFileAsync(OppositeTab.RemoteSite!, it.FullPath, OppositeTab.Path, OppositeTab.SessionPassword); } catch (Exception ex) { ShowToast(ex.Message); }
            await RefreshPanelAsync(!_leftActive);
            ShowToast($"Uploaded {items.Count} file(s).");
            return;
        }
        if (ActiveTab.IsRemote || OppositeTab.IsRemote) { ShowToast("Use local ↔ FTP or local ↔ local."); return; }

        QueueBorder.Visibility = Visibility.Visible;
        bool wasLeftActive = _leftActive;
        int prevActiveIdx = Math.Max(0, ActiveGrid.SelectedIndex);
        string? prevActiveName = (ActiveGrid.SelectedItem as FileEntryItem)?.Name;
        string srcDir = ActiveTab.Path;
        string dstDir = OppositeTab.Path;
        TransferJob? addedJob = null;
        await TransferService.RunLocalCopyOrMoveAsync(
            items, dstDir, isMove,
            job => Dispatcher.Invoke(() =>
            {
                addedJob = job;
                TransferService.Jobs.Insert(0, job);
                TxtActiveBadge.Text = $"Queue: {TransferService.Jobs.Count(j => !j.IsDone && !j.IsFailed)}";
            }),
            () => Dispatcher.Invoke(async () =>
            {
                FileSystemService.InvalidateFolderSize(srcDir);
                FileSystemService.InvalidateFolderSize(dstDir);
                int oppIdx = Math.Max(0, (wasLeftActive ? GridRight : GridLeft).SelectedIndex);
                if (isMove)
                {
                    await Task.WhenAll(
                        RefreshPanelAsync(wasLeftActive, focusGrid: true, selectIndex: prevActiveIdx),
                        RefreshPanelAsync(!wasLeftActive, focusGrid: false, selectIndex: oppIdx));
                }
                else
                {
                    await Task.WhenAll(
                        RefreshPanelAsync(wasLeftActive, focusGrid: true, selectName: prevActiveName, selectIndex: prevActiveIdx),
                        RefreshPanelAsync(!wasLeftActive, focusGrid: false, selectIndex: oppIdx));
                }
                int active = TransferService.Jobs.Count(j => !j.IsDone && !j.IsFailed);
                bool pl = LocalizationService.CurrentCode == "pl";
                TxtActiveBadge.Text = active > 0 ? $"Queue: {active}" : (pl ? "v3.0 • Gotowy" : "v3.0 • Ready");

                // Auto-dismiss completed job after 15 s & auto-collapse drawer when empty
                if (addedJob != null)
                {
                    var jRef = addedJob;
                    _ = Task.Delay(15000).ContinueWith(_ => Dispatcher.Invoke(() =>
                    {
                        TransferService.Jobs.Remove(jRef);
                        if (TransferService.Jobs.Count == 0)
                            QueueBorder.Visibility = Visibility.Collapsed;
                    }));
                }
            }));
    }

    private async void BtnF8Delete_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        var items = GetSelectedItems(ActiveGrid);
        if (items.Count == 0) return;
        bool pl = LocalizationService.CurrentCode == "pl";
        bool permanent = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        string title = permanent
            ? (pl ? "Trwałe usunięcie" : "Permanent Delete")
            : (pl ? "Przenoszenie do Kosza" : "Move to Recycle Bin");
        string msg = permanent
            ? (pl ? $"TRWALE usunąć {items.Count} element(ów)?\nTej operacji nie można cofnąć!" : $"PERMANENTLY delete {items.Count} item(s)?\nThis cannot be undone!")
            : (pl ? $"Przenieść {items.Count} element(ów) do Kosza?" : $"Move {items.Count} item(s) to Recycle Bin?");
        if ((permanent || _confirmDelete) && !DialogsService.ShowConfirm(this, title, msg, isDanger: permanent)) return;
        int prevIdx = Math.Max(0, ActiveGrid.SelectedIndex);
        var res = FileSystemService.DeleteItems(items, permanent);
        FileSystemService.InvalidateFolderSize(ActiveTab.Path);
        await RefreshPanelAsync(_leftActive, focusGrid: true, selectIndex: prevIdx);
        ShowToast($"Deleted {res.Deleted} item(s).");
    }

    // POWER TOOLS
    private async void BtnSites_Click(object sender, RoutedEventArgs e)
    {
        var (site, pw) = DialogsService.ShowSiteManager(this);
        if (site == null) return;
        if (site.Protocol.Equals("SFTP", StringComparison.OrdinalIgnoreCase)) { RemoteClientService.LaunchBuiltInSftp(site); ShowToast($"SFTP: {site.Host}"); return; }
        await NavigateAsync(_leftActive, site.RemotePath, site, pw);
    }

    private async void BtnSearch_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        var (jump, feed) = PowerFeaturesService.ShowSearchDialog(this, ActiveTab.Path);
        if (!string.IsNullOrEmpty(jump)) await NavigateAsync(_leftActive, jump!);
        else if (feed != null)
        {
            if (_leftActive) _leftItems = feed; else _rightItems = feed;
            ApplyFilter(_leftActive);
            ShowToast($"Fed {feed.Count} result(s) to panel.");
        }
    }

    private async void BtnSync_Click(object sender, RoutedEventArgs e)
    {
        if (_leftTabs[_leftTabIdx].IsRemote || _rightTabs[_rightTabIdx].IsRemote) return;
        int n = PowerFeaturesService.ShowSyncDialog(this, _leftTabs[_leftTabIdx].Path, _rightTabs[_rightTabIdx].Path);
        if (n > 0) { await RefreshPanelAsync(true); await RefreshPanelAsync(false); ShowToast($"Synced {n} file(s)."); }
    }

    private void BtnCompare_Click(object sender, RoutedEventArgs e)
    {
        var (uL, uR, diff) = FileSystemService.ComparePanels(_leftItems, _rightItems);
        GridLeft.Items.Refresh(); GridRight.Items.Refresh();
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
        if (items.Count == 0) return;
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
        if (ActiveGrid.SelectedItem is not FileEntryItem item || !item.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) { ShowToast("Select a .zip file first."); return; }
        string dest = Path.Combine(OppositeTab.Path, Path.GetFileNameWithoutExtension(item.Name));
        await FileSystemService.UnpackZipAsync(item.FullPath, dest);
        await RefreshPanelAsync(!_leftActive);
        ShowToast($"Unpacked → {Path.GetFileName(dest)}");
    }

    private async void BtnToggleHidden_Click(object sender, RoutedEventArgs e)
    {
        _showHidden = !_showHidden;
        BtnHidden.Style = (Style)FindResource(_showHidden ? "PrimaryButton" : "ActionButton");
        await RefreshPanelAsync(true); await RefreshPanelAsync(false);
        ShowToast(_showHidden ? "Hidden files: ON" : "Hidden files: OFF");
    }

    private void BtnTogglePreviewPane_Click(object sender, RoutedEventArgs e)
    {
        _showPreviewPane = !_showPreviewPane;
        PreviewCol.Width = _showPreviewPane ? new GridLength(290) : new GridLength(0);
        PreviewPaneBorder.Visibility = _showPreviewPane ? Visibility.Visible : Visibility.Collapsed;
        BtnPreviewPane.Style = (Style)FindResource(_showPreviewPane ? "PrimaryButton" : "ActionButton");
        if (_showPreviewPane) UpdateInlinePreview(ActiveGrid.SelectedItem as FileEntryItem);
    }

    private void BtnTerminal_Click(object sender, RoutedEventArgs e)
    {
        if (!ActiveTab.IsRemote) try { Process.Start(new ProcessStartInfo("powershell.exe", $"-NoExit -Command \"Set-Location -LiteralPath '{ActiveTab.Path}'\"") { UseShellExecute = true }); } catch { }
    }

    private void BtnCancelJob_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.Tag is TransferJob job) job.Cts.Cancel(); }
    private void BtnPauseJob_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.Tag is TransferJob job) job.IsPaused = !job.IsPaused; }

    private async void TxtCmdBar_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        string cmd = TxtCmdBar.Text.Trim();
        if (string.IsNullOrEmpty(cmd)) return;
        TxtCmdBar.Clear();
        if (cmd.StartsWith("cd ", StringComparison.OrdinalIgnoreCase))
        {
            string target = cmd.Substring(3).Trim().Trim('"');
            if (!Path.IsPathRooted(target)) target = Path.Combine(ActiveTab.Path, target);
            if (Directory.Exists(target)) await NavigateAsync(_leftActive, Path.GetFullPath(target));
            return;
        }
        try { Process.Start(new ProcessStartInfo("cmd.exe", $"/k {cmd}") { WorkingDirectory = ActiveTab.Path, UseShellExecute = true }); } catch (Exception ex) { ShowToast(ex.Message); }
    }

    // PRO MENU HANDLERS (v3.0 — all 25 features)
    private async void BtnBrowseZip_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveGrid.SelectedItem is FileEntryItem it && it.Extension.Equals("ZIP", StringComparison.OrdinalIgnoreCase))
        {
            ProDialogsService.ShowZipBrowser(this, it.FullPath, OppositeTab.Path);
            await RefreshPanelAsync(!_leftActive);
        }
        else ShowToast("Select a .zip archive first.");
    }

    private async void BtnShaCreate_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        string outFile = Path.Combine(ActiveTab.Path, "checksums.sha256");
        int n = await ProToolsService.CreateSha256ManifestAsync(ActiveTab.Path, outFile);
        await RefreshPanelAsync(_leftActive);
        ShowToast($"Created checksums.sha256 ({n} files).");
    }

    private async void BtnShaVerify_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveGrid.SelectedItem is not FileEntryItem it || !File.Exists(it.FullPath)) return;
        var (ok, fail, miss) = await ProToolsService.VerifySha256ManifestAsync(it.FullPath);
        DialogsService.ShowInfo(this, "SHA-256 Verify", $"OK: {ok}\nMISMATCH: {fail}\nMISSING: {miss}", fail == 0 && miss == 0 ? "✓" : "⚠", fail == 0 && miss == 0 ? "#22C55E" : "#F59E0B");
    }

    private void BtnMetadata_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveGrid.SelectedItem is FileEntryItem it && !it.IsDirectory && !it.IsRemote)
            ProDialogsService.ShowMetadataDialog(this, it.FullPath);
    }

    private async void BtnEncrypt_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveGrid.SelectedItem is not FileEntryItem it || it.IsDirectory || it.IsRemote) return;
        string? pw = DialogsService.PromptText(this, "AES-256 Encrypt", "Password:");
        if (string.IsNullOrWhiteSpace(pw)) return;
        await ProToolsService.EncryptFileAsync(it.FullPath, it.FullPath + ".ncenc", pw!);
        await RefreshPanelAsync(_leftActive);
        ShowToast($"Encrypted → {it.Name}.ncenc");
    }

    private async void BtnDecrypt_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveGrid.SelectedItem is not FileEntryItem it || !it.Name.EndsWith(".ncenc", StringComparison.OrdinalIgnoreCase)) return;
        string? pw = DialogsService.PromptText(this, "AES-256 Decrypt", "Password:");
        if (string.IsNullOrWhiteSpace(pw)) return;
        string outPath = it.FullPath.Substring(0, it.FullPath.Length - 6);
        try { await ProToolsService.DecryptFileAsync(it.FullPath, outPath, pw!); await RefreshPanelAsync(_leftActive); ShowToast($"Decrypted → {Path.GetFileName(outPath)}"); }
        catch (Exception ex) { DialogsService.ShowInfo(this, "Decrypt Error", ex.Message, "✕", "#EF4444"); }
    }

    private async void BtnSplit_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveGrid.SelectedItem is not FileEntryItem it || it.IsDirectory || it.IsRemote) return;
        string? mbStr = DialogsService.PromptText(this, "Split File", "Part size (MB):", "10");
        if (!int.TryParse(mbStr, out int mb) || mb < 1) return;
        int parts = await ProToolsService.SplitFileAsync(it.FullPath, OppositeTab.Path, mb);
        await RefreshPanelAsync(!_leftActive);
        ShowToast($"Split into {parts} part(s).");
    }

    private async void BtnJoin_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveGrid.SelectedItem is not FileEntryItem it || it.IsDirectory || it.IsRemote) return;
        string outFile = Path.Combine(OppositeTab.Path, System.Text.RegularExpressions.Regex.Replace(it.Name, @"\.\d{3}$", ""));
        int parts = await ProToolsService.JoinFilesAsync(it.FullPath, outFile);
        await RefreshPanelAsync(!_leftActive);
        ShowToast($"Joined {parts} part(s) → {Path.GetFileName(outFile)}");
    }

    private void BtnExportList_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "CSV (*.csv)|*.csv|Markdown (*.md)|*.md|Text (*.txt)|*.txt", FileName = "file_list.csv" };
        if (dlg.ShowDialog() != true) return;
        string fmt = dlg.FileName.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? "md" : dlg.FileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? "txt" : "csv";
        ProToolsService.ExportFileList(dlg.FileName, ActiveItems, fmt);
        ShowToast($"Exported {Path.GetFileName(dlg.FileName)}");
    }

    private async void BtnSetTag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem mi || mi.Tag is not string color) return;
        foreach (var it in GetSelectedItems(ActiveGrid)) ProToolsService.SetTag(it.FullPath, color);
        await RefreshPanelAsync(_leftActive);
    }

    private void BtnSelectPattern_Click(object sender, RoutedEventArgs e)
    {
        string? pat = DialogsService.PromptText(this, "Select by Pattern", "Pattern (*.jpg, *.pdf, >10MB, <50KB):", "*.jpg");
        if (string.IsNullOrWhiteSpace(pat)) return;
        var g = ActiveGrid;
        g.SelectedItems.Clear();
        foreach (var it in g.Items.OfType<FileEntryItem>())
            if (ProToolsService.MatchesPattern(it, pat!)) g.SelectedItems.Add(it);
        ShowToast($"Selected {g.SelectedItems.Count} matching item(s).");
    }

    private void BtnInvertSelection_Click(object sender, RoutedEventArgs e)
    {
        var g = ActiveGrid;
        var cur = g.SelectedItems.OfType<FileEntryItem>().ToHashSet();
        g.SelectedItems.Clear();
        foreach (var it in g.Items.OfType<FileEntryItem>())
            if (!it.IsParentEntry && !cur.Contains(it)) g.SelectedItems.Add(it);
    }

    private void BtnDiffFiles_Click(object sender, RoutedEventArgs e)
    {
        if (GridLeft.SelectedItem is FileEntryItem l && GridRight.SelectedItem is FileEntryItem r && !l.IsDirectory && !r.IsDirectory)
            ProDialogsService.ShowDiffDialog(this, l.FullPath, r.FullPath);
        else ShowToast("Select one file in Left and one in Right panel.");
    }

    private async void BtnFindDupes_Click(object sender, RoutedEventArgs e)
    {
        var dupes = await ProToolsService.FindDuplicatesInPanelsAsync(_leftItems, _rightItems);
        DialogsService.ShowInfo(this, "Duplicates (L+R)", dupes.Count == 0 ? "No duplicate files found across visible panels." : $"Found {dupes.Count} duplicate file(s):\n\n" + string.Join("\n", dupes.Take(25).Select(d => $"{d.SizeDisplay} — {d.FullPath}")), "⧉", "#38BDF8");
    }

    private void BtnAutoSync_Click(object sender, RoutedEventArgs e)
    {
        _autoSyncEnabled = !_autoSyncEnabled;
        if (_autoSyncEnabled) _autoSyncTimer.Start(); else _autoSyncTimer.Stop();
        ShowToast(_autoSyncEnabled ? "Auto-Sync: ON (every 60s)" : "Auto-Sync: OFF");
    }

    private void BtnMacros_Click(object sender, RoutedEventArgs e) => ProDialogsService.ShowMacrosDialog(this, ActiveTab.Path);

    private async void BtnConnectSmb_Click(object sender, RoutedEventArgs e)
    {
        string? share = DialogsService.PromptText(this, "Connect SMB / LAN Share", @"Network path (\\server\share):", @"\\");
        if (string.IsNullOrWhiteSpace(share)) return;
        await NavigateAsync(_leftActive, share!.Trim());
    }

    private void BtnThemePresets_Click(object sender, RoutedEventArgs e)
    {
        string? preset = ProDialogsService.ShowThemePicker(this);
        if (preset == null) return;
        if (preset == "light") { ApplyTheme(true, true); return; }
        ApplyTheme(false, false);
        var res = System.Windows.Application.Current.Resources;
        if (preset == "dracula")
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x28, 0x2A, 0x36), Color.FromRgb(0x21, 0x22, 0x2C), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x30, 0x33, 0x41), Color.FromRgb(0x28, 0x2A, 0x36), 45);
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0xBD, 0x93, 0xF9));
        }
        else if (preset == "solarized")
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x00, 0x2B, 0x36), Color.FromRgb(0x00, 0x21, 0x2B), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x07, 0x36, 0x42), Color.FromRgb(0x04, 0x2B, 0x35), 45);
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x2A, 0xA1, 0x98));
        }
        else if (preset == "contrast")
        {
            res["WindowBgGradient"] = new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x00));
            res["CardBgGradient"] = new SolidColorBrush(Color.FromRgb(0x0A, 0x0A, 0x0A));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0x00));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x00, 0xFF, 0xFF));
        }
        UpdateActiveBorder();
        ShowToast($"Theme: {preset}");
    }
    private void BtnClearDoneJobs_Click(object sender, RoutedEventArgs e)
    {
        foreach (var done in TransferService.Jobs.Where(j => j.IsDone || j.IsFailed).ToList())
            TransferService.Jobs.Remove(done);
        if (TransferService.Jobs.Count == 0) QueueBorder.Visibility = Visibility.Collapsed;
    }
    private void BtnHideQueue_Click(object sender, RoutedEventArgs e) => QueueBorder.Visibility = Visibility.Collapsed;

    private async Task CloseActiveTabAsync()
    {
        var tabs = _leftActive ? _leftTabs : _rightTabs;
        if (tabs.Count <= 1) return;
        int idx = _leftActive ? _leftTabIdx : _rightTabIdx;
        tabs.RemoveAt(idx);
        if (_leftActive) _leftTabIdx = Math.Max(0, Math.Min(_leftTabIdx, tabs.Count - 1));
        else _rightTabIdx = Math.Max(0, Math.Min(_rightTabIdx, tabs.Count - 1));
        await RefreshPanelAsync(_leftActive, focusGrid: true);
    }

    private async Task NextTabAsync()
    {
        var tabs = _leftActive ? _leftTabs : _rightTabs;
        if (tabs.Count <= 1) return;
        if (_leftActive) _leftTabIdx = (_leftTabIdx + 1) % tabs.Count;
        else _rightTabIdx = (_rightTabIdx + 1) % tabs.Count;
        await RefreshPanelAsync(_leftActive, focusGrid: true);
    }

    private void BtnWinMin_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void BtnWinMax_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void BtnWinClose_Click(object sender, RoutedEventArgs e) => Close();

    // TOP MENU BAR HANDLERS
    private void TmExit_Click(object sender, RoutedEventArgs e) => Close();
    private void TmSelectAll_Click(object sender, RoutedEventArgs e) => ActiveGrid.SelectAll();
    private async void TmRefresh_Click(object sender, RoutedEventArgs e) => await RefreshPanelAsync(_leftActive, focusGrid: true);
    private void TmSwitch_Click(object sender, RoutedEventArgs e) { _leftActive = !_leftActive; UpdateActiveBorder(); FocusGridRow(ActiveGrid); }

    private async void BtnNewFile_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTab.IsRemote) return;
        string? name = DialogsService.PromptText(this, "New File", "File name:", "notes.txt");
        if (string.IsNullOrWhiteSpace(name)) { FocusGridRow(ActiveGrid); return; }
        string cleanName = name!.Trim();
        string p = Path.Combine(ActiveTab.Path, cleanName);
        if (!File.Exists(p)) File.WriteAllText(p, "");
        EditorService.OpenEditor(this, p);
        await RefreshPanelAsync(_leftActive, focusGrid: true, selectName: cleanName);
    }

    private async void BtnSetup_Click(object sender, RoutedEventArgs e)
    {
        var cfg = new DialogsService.AppSetup
        {
            IsLightTheme = _isLightTheme,
            ShowHidden = _showHidden,
            ConfirmDelete = _confirmDelete,
            TooltipDelayMs = _tooltipDelayMs,
            BufferSizeKb = TransferService.BufferSizeKb,
            FontSize = _listFontSize,
            DefaultSort = _defaultSort
        };
        if (!DialogsService.ShowSetupDialog(this, cfg)) return;
        _showHidden = cfg.ShowHidden;
        _confirmDelete = cfg.ConfirmDelete;
        _tooltipDelayMs = cfg.TooltipDelayMs;
        TransferService.BufferSizeKb = cfg.BufferSizeKb;
        _listFontSize = cfg.FontSize;
        _defaultSort = cfg.DefaultSort;
        _leftSortedPath = ""; _rightSortedPath = "";
        GridLeft.FontSize = _listFontSize;
        GridRight.FontSize = _listFontSize;
        ApplyTheme(cfg.IsLightTheme, save: true);
        await RefreshPanelAsync(true);
        await RefreshPanelAsync(false);
        ShowToast(LocalizationService.CurrentCode == "pl" ? "Zapisano konfigurację." : "Configuration saved.");
    }

    private void BtnShortcutsHelp_Click(object sender, RoutedEventArgs e)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        string text = pl
            ? "Enter — otwórz folder / uruchom plik\nBackspace — katalog wyżej (zaznacza poprzedni folder)\nTab — przełącz lewy/prawy panel\nInsert — zaznacz i przejdź niżej\nSpacja — Quick Look (zdjęcia, PDF, tekst, foldery)\nF2 — zmień nazwę\nF3 — podgląd Quick Look\nF4 — edytuj plik (Shift+F4: nowy plik)\nF5 — kopiuj w tle\nF6 — przenieś w tle\nF7 — nowy folder\nF8 / Del — do Kosza (Shift+Del: trwale)\nCtrl+F — filtr na żywo\nCtrl+Shift+F — wyszukiwarka plików\nCtrl+Q — boczny podgląd na żywo\nCtrl+H — pliki ukryte\nCtrl+D — duplikuj plik\nCtrl+T — nowa karta\nAlt+← / Alt+→ — Wstecz / Dalej"
            : "Enter — open folder / launch file\nBackspace — parent folder (re-selects previous)\nTab — switch left/right panel\nInsert — toggle selection & move down\nSpace — Quick Look (images, PDF, text, folders)\nF2 — rename\nF3 — Quick Look preview\nF4 — edit file (Shift+F4: new file)\nF5 — copy in background\nF6 — move in background\nF7 — new folder\nF8 / Del — Recycle Bin (Shift+Del: permanent)\nCtrl+F — live filter\nCtrl+Shift+F — search files\nCtrl+Q — live inline preview pane\nCtrl+H — toggle hidden files\nCtrl+D — duplicate file\nCtrl+T — new tab\nAlt+← / Alt+→ — Back / Forward";
        DialogsService.ShowInfo(this, pl ? "Skróty klawiaturowe — NovaCommander" : "Keyboard Shortcuts — NovaCommander", text, "⌨", "#38BDF8");
    }

    private void BtnAbout_Click(object sender, RoutedEventArgs e)
    {
        DialogsService.ShowInfo(this,
            "About NovaCommander",
            "NovaCommander v3.0\nPortable Dual-Pane File Manager (.NET Framework 4.8)\n\nAuthor: Mariusz Gibki (MarGib)\nGitHub: https://github.com/MarGib/Windows_app\nBlog: https://margib.blogspot.com\n\nLicense: GPL-3.0 • 100% Free & Open Source",
            "★", "#38BDF8");
    }

    // LANGUAGE, THEME & SESSION
    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (CmbLanguage.SelectedValue is string code) LocalizationService.SetLanguage(code); }

    private void ApplyLanguage()
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        TxtSubtitle.Text = pl ? "Dwupanelowy menedżer • Karty • Kolejka • Edytor • FTP/SFTP" : "Dual-pane manager • Tabs • Queue • Editor • FTP/SFTP";
        TxtActiveBadge.Text = pl ? "v3.0 • Gotowy" : "v3.0 • Ready";
        BtnSites.Content = "🌐 FTP/SFTP";
        BtnSearch.Content = pl ? "🔍 Szukaj" : "🔍 Search";
        BtnSync.Content = "⇄ Sync";
        BtnCompare.Content = pl ? "≠ Porównaj" : "≠ Compare";
        BtnMultiRename.Content = pl ? "⇄ Nazwy" : "⇄ Rename";
        BtnFolderSizes.Content = pl ? "◔ Rozmiary" : "◔ Sizes";
        BtnHash.Content = "# Hash";
        BtnZip.Content = "📦 ZIP";
        BtnUnzip.Content = pl ? "📂 Rozpakuj" : "📂 Unzip";
        BtnPreviewPane.Content = pl ? "◫ Podgląd" : "◫ Preview";
        BtnF2.Content = LocalizationService.T("F2");
        BtnF3.Content = LocalizationService.T("F3");
        BtnF4.Content = pl ? "F4 Edytuj" : "F4 Edit";
        BtnF5.Content = LocalizationService.T("F5");
        BtnF6.Content = LocalizationService.T("F6");
        BtnF7.Content = LocalizationService.T("F7");
        BtnF8.Content = LocalizationService.T("F8");
        BtnSpaceQL.Content = LocalizationService.T("Space");
        RunAuthorPrefix.Text = LocalizationService.T("AuthorPrefix");
        TxtQueueTitle.Text = pl ? "Kolejka transferów w tle (auto-znikanie po 15 s)" : "Background Transfer Queue (auto-clears after 15 s)";
        BtnClearQueue.Content = pl ? "Wyczyść" : "Clear";
        TxtFooterLeft.Text = LocalizationService.T("FooterTag");
        TxtFooterRight.Text = pl
            ? "Tab: Zmień  •  Spacja: Quick Look  •  Ctrl+Q: Podgląd  •  Ctrl+Shift+F: Szukaj"
            : "Tab: Switch  •  Space: Quick Look  •  Ctrl+Q: Preview  •  Ctrl+Shift+F: Search";

        // Localize ContextMenus in both panels
        void LocMenu(MenuItem ql, MenuItem ed, MenuItem op, MenuItem rev, MenuItem cp, MenuItem mv, MenuItem rn, MenuItem dup, MenuItem pk, MenuItem hs, MenuItem cpath, MenuItem del, string arrowCopy, string arrowMove)
        {
            ql.Header = pl ? "👁 Quick Look" : "👁 Quick Look";
            ed.Header = pl ? "✎ Edytuj plik" : "✎ Edit file";
            op.Header = pl ? "↗ Otwórz / Wejdź" : "↗ Open / Enter";
            rev.Header = pl ? "📂 Pokaż w Eksploratorze" : "📂 Reveal in Explorer";
            cp.Header = pl ? $"{arrowCopy} Kopiuj do drugiego panelu" : $"{arrowCopy} Copy to opposite";
            mv.Header = pl ? $"{arrowMove} Przenieś do drugiego panelu" : $"{arrowMove} Move to opposite";
            rn.Header = pl ? "✎ Zmień nazwę" : "✎ Rename";
            dup.Header = pl ? "⧉ Duplikuj tutaj" : "⧉ Duplicate here";
            pk.Header = pl ? "📦 Spakuj do ZIP" : "📦 Pack to ZIP";
            hs.Header = pl ? "# Sumy kontrolne (SHA-256 / MD5)" : "# Checksums (SHA-256 / MD5)";
            cpath.Header = pl ? "📋 Kopiuj pełną ścieżkę" : "📋 Copy full path";
            del.Header = pl ? "🗑 Przenieś do Kosza" : "🗑 Move to Recycle Bin";
        }
        LocMenu(MiLQuickLook, MiLEdit, MiLOpen, MiLReveal, MiLCopy, MiLMove, MiLRename, MiLDup, MiLPack, MiLHash, MiLCopyPath, MiLDelete, "➡", "➜");
        LocMenu(MiRQuickLook, MiREdit, MiROpen, MiRReveal, MiRCopy, MiRMove, MiRRename, MiRDup, MiRPack, MiRHash, MiRCopyPath, MiRDelete, "⬅", "←");

        // Localize Top Menu Bar
        TopMenuFile.Header = pl ? "_Plik" : "_File";
        TmNewFile.Header = pl ? "Nowy plik" : "New file";
        TmNewDir.Header = pl ? "Nowy folder" : "New folder";
        TmEdit.Header = pl ? "Edytuj plik" : "Edit file";
        TmQuickLook.Header = "Quick Look";
        TmRename.Header = pl ? "Zmień nazwę" : "Rename";
        TmDup.Header = pl ? "Duplikuj tutaj" : "Duplicate here";
        TmPack.Header = pl ? "Spakuj do ZIP" : "Pack to ZIP";
        TmUnpack.Header = pl ? "Rozpakuj ZIP" : "Unpack ZIP";
        TmZipBrowse.Header = pl ? "Przeglądaj wnętrze ZIP..." : "Browse inside ZIP...";
        TmHash.Header = pl ? "Sumy kontrolne (SHA-256 / MD5)" : "Checksums (SHA-256 / MD5)";
        TmShaCreate.Header = pl ? "Utwórz plik .sha256" : "Create .sha256 manifest";
        TmShaVerify.Header = pl ? "Weryfikuj plik .sha256..." : "Verify .sha256 manifest...";
        TmMeta.Header = pl ? "Metadane / EXIF..." : "Metadata / EXIF...";
        TmEncrypt.Header = pl ? "Szyfruj AES-256 (.ncenc)" : "Encrypt AES-256 (.ncenc)";
        TmDecrypt.Header = pl ? "Odszyfruj (.ncenc)" : "Decrypt (.ncenc)";
        TmSplit.Header = pl ? "Podziel duży plik..." : "Split large file...";
        TmJoin.Header = pl ? "Połącz części (.001)..." : "Join split files (.001)...";
        TmExportList.Header = pl ? "Eksport listy (CSV/MD/TXT)..." : "Export file list (CSV/MD/TXT)...";
        TmTag.Header = pl ? "Ustaw kolorowy tag" : "Set Color Tag";
        TmDelete.Header = pl ? "Przenieś do Kosza" : "Delete to Recycle Bin";
        TmExit.Header = pl ? "Zakończ" : "Exit";

        TopMenuEdit.Header = pl ? "_Edycja" : "_Edit";
        TmCopy.Header = pl ? "Kopiuj do drugiego panelu" : "Copy to opposite";
        TmMove.Header = pl ? "Przenieś do drugiego panelu" : "Move to opposite";
        TmCopyPath.Header = pl ? "Kopiuj pełną ścieżkę" : "Copy full path";
        TmSelAll.Header = pl ? "Zaznacz wszystko" : "Select all";
        TmSelPattern.Header = pl ? "Zaznacz wzorcem (*.jpg, >10MB)..." : "Select by pattern (*.jpg, >10MB)...";
        TmInvertSel.Header = pl ? "Odwróć zaznaczenie" : "Invert selection";
        TmMultiRename.Header = pl ? "Masowa zmiana nazw..." : "Multi-Rename tool...";

        TopMenuCmd.Header = pl ? "_Polecenia" : "_Commands";
        TmSearch.Header = pl ? "Szukaj plików..." : "Search files...";
        TmSync.Header = pl ? "Synchronizuj katalogi..." : "Sync directories...";
        TmCompare.Header = pl ? "Porównaj panele" : "Compare panels";
        TmDiff.Header = pl ? "Porównaj treść plików (L ↔ R)" : "Diff selected text files (L ↔ R)";
        TmDupes.Header = pl ? "Znajdź duplikaty (L + R)" : "Find duplicates (L + R)";
        TmAutoSync.Header = pl ? "Auto-Sync (co 60 s)" : "Toggle Auto-Sync (60s)";
        TmMacros.Header = pl ? "Własne makra / skrypty..." : "Custom Macros / Scripts...";
        TmSizes.Header = pl ? "Oblicz rozmiary folderów" : "Calculate folder sizes";
        TmTerm.Header = pl ? "Otwórz PowerShell tutaj" : "Open PowerShell here";

        TopMenuView.Header = pl ? "_Widok" : "_View";
        TmPreview.Header = pl ? "Boczny podgląd na żywo" : "Live preview pane";
        TmHidden.Header = pl ? "Pokaż pliki ukryte" : "Show hidden files";
        TmTheme.Header = pl ? "Przełącz motyw Dark / Light" : "Toggle Dark / Light theme";
        TmRefresh.Header = pl ? "Odśwież aktywny panel" : "Refresh active panel";
        TmSwitch.Header = pl ? "Przełącz panel" : "Switch panel";

        TopMenuNet.Header = pl ? "_Sieć" : "_Network";
        TmSites.Header = pl ? "Menedżer serwerów FTP / FTPS / SFTP..." : "FTP / FTPS / SFTP Site Manager...";
        TmSmb.Header = pl ? "Połącz z udziałem SMB / NAS (\\\\server\\share)..." : "Connect SMB / LAN Share (\\\\server\\share)...";

        TopMenuOpt.Header = pl ? "_Konfiguracja" : "_Options";
        TmSetup.Header = pl ? "Ustawienia / Konfiguracja..." : "Setup / Configuration...";
        TmThemes.Header = pl ? "Motywy (Dark Ocean / Dracula / Solarized)..." : "Theme Presets (Dark Ocean / Dracula / Solarized)...";

        TopMenuHelp.Header = pl ? "P_omoc" : "_Help";
        TmKeys.Header = pl ? "Skróty klawiaturowe..." : "Keyboard shortcuts...";
        TmAbout.Header = pl ? "O programie NovaCommander..." : "About NovaCommander...";

        BuildDriveBar(LeftDrivesBar, true);
        BuildDriveBar(RightDrivesBar, false);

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

    private void LoadPreferences()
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
            if (map.TryGetValue("theme", out var th) && th == "light") ApplyTheme(true, false);
            if (map.TryGetValue("hidden", out var hd) && hd == "1") _showHidden = true;
            if (map.TryGetValue("confirmDelete", out var cd)) _confirmDelete = cd != "0";
            if (map.TryGetValue("tooltipDelay", out var td) && int.TryParse(td, out int ms) && ms >= 200) _tooltipDelayMs = ms;
            if (map.TryGetValue("bufferKb", out var bk) && int.TryParse(bk, out int kb) && kb >= 64) TransferService.BufferSizeKb = kb;
            if (map.TryGetValue("fontSize", out var fs) && double.TryParse(fs, out double fsv) && fsv >= 10 && fsv <= 18) { _listFontSize = fsv; GridLeft.FontSize = fsv; GridRight.FontSize = fsv; }
            if (map.TryGetValue("defaultSort", out var ds) && !string.IsNullOrWhiteSpace(ds)) _defaultSort = ds;
            if (map.TryGetValue("left", out var lp) && Directory.Exists(lp)) _leftTabs[0].Path = lp;
            if (map.TryGetValue("right", out var rp) && Directory.Exists(rp)) _rightTabs[0].Path = rp;
        }
        catch { }
    }

    private void SavePreferences()
    {
        var lines = new List<string>
        {
            $"theme={(_isLightTheme ? "light" : "dark")}",
            $"hidden={(_showHidden ? "1" : "0")}",
            $"confirmDelete={(_confirmDelete ? "1" : "0")}",
            $"tooltipDelay={_tooltipDelayMs}",
            $"bufferKb={TransferService.BufferSizeKb}",
            $"fontSize={_listFontSize}",
            $"defaultSort={_defaultSort}"
        };
        if (!_leftTabs[_leftTabIdx].IsRemote) lines.Add($"left={_leftTabs[_leftTabIdx].Path}");
        if (!_rightTabs[_rightTabIdx].IsRemote) lines.Add($"right={_rightTabs[_rightTabIdx].Path}");
        _ = Task.Run(() =>
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
                File.WriteAllLines(SettingsPath, lines);
            }
            catch { }
        });
    }

    private void ApplyTheme(bool isLight, bool save)
    {
        _isLightTheme = isLight;
        var res = System.Windows.Application.Current.Resources;
        if (isLight)
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xF1, 0xF5, 0xF9), Color.FromRgb(0xE2, 0xE8, 0xF0), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF8, 0xFA, 0xFC), 45);
            res["BgPrimary"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
            res["BgCard"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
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
            res["TypeDirFg"] = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            res["TypeDirBg"] = new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7));
            res["TypeExeFg"] = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
            res["TypeExeBg"] = new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7));
            res["TypePdfFg"] = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            res["TypePdfBg"] = new SolidColorBrush(Color.FromRgb(0xFE, 0xE2, 0xE2));
            res["TypeImgFg"] = new SolidColorBrush(Color.FromRgb(0x03, 0x69, 0xA1));
            res["TypeImgBg"] = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));
            res["TypeDocFg"] = new SolidColorBrush(Color.FromRgb(0x1D, 0x4E, 0xD8));
            res["TypeDocBg"] = new SolidColorBrush(Color.FromRgb(0xDB, 0xEA, 0xFE));
            res["TypeZipFg"] = new SolidColorBrush(Color.FromRgb(0x7E, 0x22, 0xCE));
            res["TypeZipBg"] = new SolidColorBrush(Color.FromRgb(0xF3, 0xE8, 0xFF));
            res["TypeAudioFg"] = new SolidColorBrush(Color.FromRgb(0xBE, 0x18, 0x5D));
            res["TypeAudioBg"] = new SolidColorBrush(Color.FromRgb(0xFC, 0xE7, 0xF3));
            res["TypeVideoFg"] = new SolidColorBrush(Color.FromRgb(0xC2, 0x41, 0x0C));
            res["TypeVideoBg"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xED, 0xD5));
            res["TypeCodeFg"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x76, 0x6E));
            res["TypeCodeBg"] = new SolidColorBrush(Color.FromRgb(0xCC, 0xFB, 0xF1));
            res["TypeLnkFg"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["TypeLnkBg"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            BtnToggleTheme.Content = "☾";
        }
        else
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x07, 0x0D, 0x1A), Color.FromRgb(0x07, 0x0B, 0x16), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x14, 0x1F, 0x34), Color.FromRgb(0x0E, 0x17, 0x28), 45);
            res["BgPrimary"] = new SolidColorBrush(Color.FromRgb(0x09, 0x0F, 0x1D));
            res["BgCard"] = new SolidColorBrush(Color.FromRgb(0x11, 0x1A, 0x2E));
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
            res["TypeDirFg"] = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
            res["TypeDirBg"] = new SolidColorBrush(Color.FromRgb(0x3A, 0x2D, 0x12));
            res["TypeExeFg"] = new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80));
            res["TypeExeBg"] = new SolidColorBrush(Color.FromRgb(0x14, 0x38, 0x2A));
            res["TypePdfFg"] = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
            res["TypePdfBg"] = new SolidColorBrush(Color.FromRgb(0x3E, 0x1B, 0x1F));
            res["TypeImgFg"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
            res["TypeImgBg"] = new SolidColorBrush(Color.FromRgb(0x12, 0x32, 0x4A));
            res["TypeDocFg"] = new SolidColorBrush(Color.FromRgb(0x60, 0xA5, 0xFA));
            res["TypeDocBg"] = new SolidColorBrush(Color.FromRgb(0x17, 0x2C, 0x4D));
            res["TypeZipFg"] = new SolidColorBrush(Color.FromRgb(0xC0, 0x84, 0xFC));
            res["TypeZipBg"] = new SolidColorBrush(Color.FromRgb(0x2F, 0x1B, 0x4A));
            res["TypeAudioFg"] = new SolidColorBrush(Color.FromRgb(0xF4, 0x72, 0xB6));
            res["TypeAudioBg"] = new SolidColorBrush(Color.FromRgb(0x3D, 0x1A, 0x32));
            res["TypeVideoFg"] = new SolidColorBrush(Color.FromRgb(0xFB, 0x92, 0x3C));
            res["TypeVideoBg"] = new SolidColorBrush(Color.FromRgb(0x3F, 0x24, 0x14));
            res["TypeCodeFg"] = new SolidColorBrush(Color.FromRgb(0x2D, 0xD4, 0xBF));
            res["TypeCodeBg"] = new SolidColorBrush(Color.FromRgb(0x12, 0x36, 0x34));
            res["TypeLnkFg"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["TypeLnkBg"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
            BtnToggleTheme.Content = "◐";
        }
        UpdateActiveBorder();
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
        SavePng(Path.Combine(outDir, "01-dual-pane.png"));

        BtnCompare_Click(this, new RoutedEventArgs());
        GridLeft.Items.Refresh(); GridRight.Items.Refresh();
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "02-compare.png"));

        foreach (var it in _leftItems) it.CompareTag = "";
        foreach (var it in _rightItems) it.CompareTag = "";
        GridLeft.Items.Refresh(); GridRight.Items.Refresh();

        BtnTogglePreviewPane_Click(this, new RoutedEventArgs());
        var firstImg = _rightItems.FirstOrDefault(x => x.Extension.Equals("JPG", StringComparison.OrdinalIgnoreCase));
        if (firstImg != null) { GridRight.SelectedItem = firstImg; UpdateInlinePreview(firstImg); }
        await Task.Delay(300);
        SavePng(Path.Combine(outDir, "03-preview-pane.png"));

        BtnTogglePreviewPane_Click(this, new RoutedEventArgs());
        bool origLight = _isLightTheme;
        ApplyTheme(!origLight, false);
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "04-light-mode.png"));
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
