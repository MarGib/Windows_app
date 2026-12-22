using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NovaCommander.Models;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using DataGrid = System.Windows.Controls.DataGrid;
using MessageBox = System.Windows.MessageBox;
using TextBox = System.Windows.Controls.TextBox;

namespace NovaCommander.Services;

public static class PowerFeaturesService
{
    private static string BookmarksPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NovaCommander", "bookmarks.ini");

    public static List<string> LoadBookmarks()
    {
        try { if (File.Exists(BookmarksPath)) return File.ReadAllLines(BookmarksPath, Encoding.UTF8).Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); } catch { }
        return new List<string>();
    }

    public static void ToggleBookmark(string path)
    {
        if (!Directory.Exists(path)) return;
        var list = LoadBookmarks();
        if (list.Any(x => x.Equals(path, StringComparison.OrdinalIgnoreCase)))
            list.RemoveAll(x => x.Equals(path, StringComparison.OrdinalIgnoreCase));
        else list.Add(path);
        try { Directory.CreateDirectory(Path.GetDirectoryName(BookmarksPath)!); File.WriteAllLines(BookmarksPath, list, Encoding.UTF8); } catch { }
    }

    // Live Recursive Search Dialog (supports name + optional text content + Feed to Panel!)
    public static (string? JumpPath, List<FileEntryItem>? FeedItems) ShowSearchDialog(Window owner, string startFolder)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        string? jumpPath = null;
        List<FileEntryItem>? feedItems = null;
        CancellationTokenSource? cts = null;

        var win = new Window
        {
            Title = pl ? "Wyszukiwanie plików — NovaCommander" : "Find Files — NovaCommander",
            Width = 860, Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPopup")
        };

        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top1 = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        top1.Children.Add(new TextBlock { Text = pl ? "FOLDER:" : "IN:", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = (System.Windows.Media.Brush)owner.FindResource("AccentBlue"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        var tbFolder = new TextBox { Text = startFolder, Style = (Style)owner.FindResource("SearchFieldStyle") };
        top1.Children.Add(tbFolder);
        Grid.SetRow(top1, 0);
        root.Children.Add(top1);

        var top2 = new WrapPanel { Margin = new Thickness(0, 0, 0, 8), VerticalAlignment = VerticalAlignment.Center };
        top2.Children.Add(new TextBlock { Text = pl ? "Nazwa: " : "Name: ", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), VerticalAlignment = VerticalAlignment.Center });
        var tbName = new TextBox { Width = 170, Style = (Style)owner.FindResource("SearchFieldStyle"), Margin = new Thickness(0, 0, 10, 0) };
        top2.Children.Add(tbName);
        top2.Children.Add(new TextBlock { Text = pl ? "Treść: " : "Text: ", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), VerticalAlignment = VerticalAlignment.Center });
        var tbText = new TextBox { Width = 150, Style = (Style)owner.FindResource("SearchFieldStyle"), Margin = new Thickness(0, 0, 10, 0) };
        top2.Children.Add(tbText);
        var btnGo = new Button { Content = pl ? "🔍 Szukaj" : "🔍 Search", Style = (Style)owner.FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 6, 0) };
        var btnStop = new Button { Content = pl ? "⏹ Stop" : "⏹ Stop", Style = (Style)owner.FindResource("ActionButton") };
        top2.Children.Add(btnGo); top2.Children.Add(btnStop);
        Grid.SetRow(top2, 1);
        root.Children.Add(top2);

        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true };
        grid.Columns.Add(new DataGridTextColumn { Header = "", Binding = new System.Windows.Data.Binding("IconGlyph"), Width = 28 });
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Nazwa" : "Name", Binding = new System.Windows.Data.Binding("Name"), Width = 220 });
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Rozmiar" : "Size", Binding = new System.Windows.Data.Binding("SizeDisplay"), Width = 90 });
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Pełna ścieżka" : "Full Path", Binding = new System.Windows.Data.Binding("FullPath"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        Grid.SetRow(grid, 2);
        root.Children.Add(grid);

        var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var bBtns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        var btnJump = new Button { Content = pl ? "↗ Przejdź" : "↗ Go to file", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 6, 0) };
        var btnFeed = new Button { Content = pl ? "⤓ Wyślij do panelu" : "⤓ Feed to Panel", Style = (Style)owner.FindResource("PrimaryButton") };
        bBtns.Children.Add(btnJump); bBtns.Children.Add(btnFeed);
        DockPanel.SetDock(bBtns, Dock.Right);
        bottom.Children.Add(bBtns);
        var txtCount = new TextBlock { Text = pl ? "Wpisz frazę i kliknij Szukaj." : "Enter query and click Search.", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
        bottom.Children.Add(txtCount);
        Grid.SetRow(bottom, 3);
        root.Children.Add(bottom);

        var results = new List<FileEntryItem>();

        async void RunSearch()
        {
            cts?.Cancel();
            cts = new CancellationTokenSource();
            var ct = cts.Token;
            string dir = tbFolder.Text.Trim();
            string nameQ = tbName.Text.Trim();
            string textQ = tbText.Text.Trim();
            results.Clear();
            grid.ItemsSource = null;
            txtCount.Text = pl ? "Szukanie..." : "Searching...";

            var found = await Task.Run(() =>
            {
                var list = new List<FileEntryItem>();
                if (!Directory.Exists(dir)) return list;
                var stack = new Stack<string>();
                stack.Push(dir);
                while (stack.Count > 0 && !ct.IsCancellationRequested && list.Count < 1500)
                {
                    string cur = stack.Pop();
                    try
                    {
                        foreach (var f in Directory.GetFiles(cur))
                        {
                            if (ct.IsCancellationRequested) break;
                            string fn = Path.GetFileName(f);
                            if (!string.IsNullOrEmpty(nameQ) && fn.IndexOf(nameQ, StringComparison.OrdinalIgnoreCase) < 0) continue;
                            if (!string.IsNullOrEmpty(textQ))
                            {
                                try
                                {
                                    var fiCheck = new FileInfo(f);
                                    if (fiCheck.Length > 2 * 1024 * 1024) continue;
                                    if (File.ReadAllText(f, Encoding.UTF8).IndexOf(textQ, StringComparison.OrdinalIgnoreCase) < 0) continue;
                                }
                                catch { continue; }
                            }
                            var fi = new FileInfo(f);
                            list.Add(new FileEntryItem
                            {
                                Name = fi.Name, FullPath = fi.FullName,
                                Extension = fi.Extension.TrimStart('.').ToUpperInvariant(),
                                SizeBytes = fi.Length, Modified = fi.LastWriteTime
                            });
                        }
                        foreach (var sub in Directory.GetDirectories(cur))
                        {
                            string sn = Path.GetFileName(sub);
                            if (sn.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase) || sn.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase)) continue;
                            stack.Push(sub);
                        }
                    }
                    catch { }
                }
                return list;
            });

            results = found;
            grid.ItemsSource = results;
            txtCount.Text = pl ? $"Znaleziono: {results.Count} plik(ów)." : $"Found: {results.Count} file(s).";
        }

        btnGo.Click += (_, _) => RunSearch();
        btnStop.Click += (_, _) => cts?.Cancel();
        tbName.KeyDown += (_, e) => { if (e.Key == Key.Enter) RunSearch(); };
        tbText.KeyDown += (_, e) => { if (e.Key == Key.Enter) RunSearch(); };
        grid.MouseDoubleClick += (_, _) => { if (grid.SelectedItem is FileEntryItem it) { jumpPath = Path.GetDirectoryName(it.FullPath); win.DialogResult = true; } };
        grid.PreviewKeyDown += (_, e) => { if (e.Key == Key.Space && grid.SelectedItem is FileEntryItem it) { QuickLookService.Show(win, it.FullPath); e.Handled = true; } };
        btnJump.Click += (_, _) => { if (grid.SelectedItem is FileEntryItem it) { jumpPath = Path.GetDirectoryName(it.FullPath); win.DialogResult = true; } };
        btnFeed.Click += (_, _) => { if (results.Count > 0) { feedItems = results; win.DialogResult = true; } };
        win.Closed += (_, _) => cts?.Cancel();

        win.Content = root;
        tbName.Focus();
        return win.ShowDialog() == true ? (jumpPath, feedItems) : (null, null);
    }

    // Visual Sync Directories Dialog (Left ↔ Right mirror preview & execute)
    public static int ShowSyncDialog(Window owner, string leftDir, string rightDir)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        int copied = 0;

        var rows = new List<SyncRow>();
        if (Directory.Exists(leftDir) && Directory.Exists(rightDir))
        {
            var lFiles = Directory.GetFiles(leftDir).ToDictionary(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
            var rFiles = Directory.GetFiles(rightDir).ToDictionary(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
            var allNames = lFiles.Keys.Union(rFiles.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();

            foreach (var name in allNames)
            {
                bool hasL = lFiles.TryGetValue(name, out var lp);
                bool hasR = rFiles.TryGetValue(name, out var rp);
                if (hasL && !hasR)
                    rows.Add(new SyncRow { Name = name, Action = "→ L→R", LeftPath = lp!, RightPath = Path.Combine(rightDir, name), IsSelected = true, Note = pl ? "Brak po prawej" : "Missing on right" });
                else if (!hasL && hasR)
                    rows.Add(new SyncRow { Name = name, Action = "← R→L", LeftPath = Path.Combine(leftDir, name), RightPath = rp!, IsSelected = true, Note = pl ? "Brak po lewej" : "Missing on left" });
                else
                {
                    var li = new FileInfo(lp!);
                    var ri = new FileInfo(rp!);
                    if (Math.Abs((li.LastWriteTime - ri.LastWriteTime).TotalSeconds) > 2 || li.Length != ri.Length)
                    {
                        bool lNewer = li.LastWriteTime >= ri.LastWriteTime;
                        rows.Add(new SyncRow { Name = name, Action = lNewer ? "→ L→R" : "← R→L", LeftPath = lp!, RightPath = rp!, IsSelected = true, Note = lNewer ? (pl ? "Nowszy po lewej" : "Newer on left") : (pl ? "Nowszy po prawej" : "Newer on right") });
                    }
                }
            }
        }

        if (rows.Count == 0)
        {
            MessageBox.Show(pl ? "Oba katalogi są w pełni zsynchronizowane!" : "Both folders are already in sync!", "Sync", MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }

        var win = new Window
        {
            Title = pl ? $"Synchronizacja katalogów ({rows.Count} różnic)" : $"Sync Directories ({rows.Count} differences)",
            Width = 760, Height = 460,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPopup")
        };

        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        root.Children.Add(new TextBlock
        {
            Text = $"{leftDir}   ⇄   {rightDir}", FontSize = 11.5, FontWeight = FontWeights.Bold,
            Foreground = (System.Windows.Media.Brush)owner.FindResource("AccentBlue"),
            Margin = new Thickness(0, 0, 0, 8), TextTrimming = TextTrimming.CharacterEllipsis
        });

        var grid = new DataGrid { ItemsSource = rows, AutoGenerateColumns = false, IsReadOnly = false };
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = "✓", Binding = new System.Windows.Data.Binding("IsSelected") { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged }, Width = 38 });
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Plik" : "File", Binding = new System.Windows.Data.Binding("Name"), Width = 260, IsReadOnly = true });
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Akcja" : "Action", Binding = new System.Windows.Data.Binding("Action"), Width = 90, IsReadOnly = true });
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Powód" : "Reason", Binding = new System.Windows.Data.Binding("Note"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), IsReadOnly = true });
        Grid.SetRow(grid, 1);
        root.Children.Add(grid);

        var bApply = new Button { Content = pl ? "⇄ Synchronizuj zaznaczone" : "⇄ Sync Selected", Style = (Style)owner.FindResource("PrimaryButton"), HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        bApply.Click += (_, _) =>
        {
            foreach (var r in rows.Where(x => x.IsSelected))
            {
                try
                {
                    if (r.Action.StartsWith("→")) File.Copy(r.LeftPath, r.RightPath, overwrite: true);
                    else File.Copy(r.RightPath, r.LeftPath, overwrite: true);
                    copied++;
                }
                catch { }
            }
            win.DialogResult = true;
        };
        Grid.SetRow(bApply, 2);
        root.Children.Add(bApply);

        win.Content = root;
        win.ShowDialog();
        return copied;
    }

    private sealed class SyncRow
    {
        public bool IsSelected { get; set; }
        public string Name { get; set; } = "";
        public string Action { get; set; } = "";
        public string LeftPath { get; set; } = "";
        public string RightPath { get; set; } = "";
        public string Note { get; set; } = "";
    }
}
