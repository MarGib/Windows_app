using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovaCommander.Models;
using Color = System.Windows.Media.Color;

namespace NovaCommander.Services;

public static class QuickLookService
{
    public static void Show(Window owner, string path)
    {
        if (Directory.Exists(path)) { ShowFolderPreview(owner, path); return; }
        if (!File.Exists(path)) return;

        bool pl = LocalizationService.CurrentCode == "pl";
        var fi = new FileInfo(path);
        string ext = fi.Extension.ToLowerInvariant();
        string sizeText = FileEntryItem.FormatBytes(fi.Length);

        var win = new Window
        {
            Title = $"{fi.Name} — Quick Look",
            Width = 860, Height = 620,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x11, 0x20))
        };

        win.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Space || e.Key == Key.Escape) { e.Handled = true; win.Close(); }
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        UIElement body;
        string metaExtra = "";

        if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".bmp" || ext == ".gif" || ext == ".tif" || ext == ".tiff" || ext == ".ico")
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                metaExtra = $" • {bmp.PixelWidth}×{bmp.PixelHeight} px";
                body = new System.Windows.Controls.Image { Source = bmp, Stretch = Stretch.Uniform, Margin = new Thickness(12) };
            }
            catch { body = BuildFallback(fi, sizeText, pl); }
        }
        else if (ext == ".pdf")
        {
            try
            {
                var wb = new System.Windows.Controls.WebBrowser();
                wb.Navigate(new Uri(path));
                win.Closed += (_, _) => { try { wb.Dispose(); } catch { } };
                body = wb;
            }
            catch { body = BuildFallback(fi, sizeText, pl); }
        }
        else if (ext is ".mp3" or ".wav" or ".m4a" or ".mp4" or ".wmv" or ".avi" or ".mov")
        {
            var media = new System.Windows.Controls.MediaElement
            {
                Source = new Uri(path),
                LoadedBehavior = MediaState.Manual,
                UnloadedBehavior = MediaState.Stop,
                Stretch = Stretch.Uniform
            };
            var controls = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 8) };
            var bPlay = new System.Windows.Controls.Button { Content = "▶ Play", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
            var bPause = new System.Windows.Controls.Button { Content = "⏸ Pause", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
            var bStop = new System.Windows.Controls.Button { Content = "⏹ Stop", Padding = new Thickness(12, 4, 12, 4) };
            bPlay.Click += (_, _) => media.Play();
            bPause.Click += (_, _) => media.Pause();
            bStop.Click += (_, _) => media.Stop();
            controls.Children.Add(bPlay); controls.Children.Add(bPause); controls.Children.Add(bStop);
            var panel = new Grid();
            panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(media, 0); panel.Children.Add(media);
            Grid.SetRow(controls, 1); panel.Children.Add(controls);
            win.Closed += (_, _) => { try { media.Stop(); media.Close(); } catch { } };
            media.Play();
            body = panel;
        }
        else if (ext is ".txt" or ".md" or ".csv" or ".json" or ".xml" or ".log" or ".ini" or ".cs" or ".py" or ".js" or ".ts" or ".html" or ".css" or ".bat" or ".ps1" or ".yml" or ".yaml" or ".sql" or ".config")
        {
            string snippet;
            try
            {
                snippet = File.ReadAllText(path, Encoding.UTF8);
                if (snippet.Length > 24000) snippet = snippet.Substring(0, 24000) + "\n... (truncated)";
            }
            catch (Exception ex) { snippet = ex.Message; }
            body = new System.Windows.Controls.TextBox
            {
                Text = snippet, IsReadOnly = true, TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x11, 0x1A, 0x2E)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(14), FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12.5
            };
        }
        else
        {
            win.Width = 520; win.Height = 260;
            body = BuildFallback(fi, sizeText, pl);
        }

        Grid.SetRow(body, 0);
        root.Children.Add(body);
        var bottomBar = BuildBottomBar(path, $"{sizeText}{metaExtra}  •  {fi.LastWriteTime:yyyy-MM-dd HH:mm}", pl);
        Grid.SetRow(bottomBar, 1);
        root.Children.Add(bottomBar);
        win.Content = root;
        win.ShowDialog();
    }

    private static void ShowFolderPreview(Window owner, string path)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        int files = 0;
        long bytes = 0;
        var top = new List<(string Rel, long Size, DateTime Mod)>();
        var stack = new Stack<string>();
        stack.Push(path);
        while (stack.Count > 0 && files < 12000)
        {
            string d = stack.Pop();
            try
            {
                foreach (var f in Directory.GetFiles(d))
                {
                    try
                    {
                        var fi = new FileInfo(f);
                        files++; bytes += fi.Length;
                        if (top.Count < 25 || fi.Length > top[top.Count - 1].Size)
                        {
                            top.Add((f.Substring(path.Length).TrimStart('\\'), fi.Length, fi.LastWriteTime));
                            top = top.OrderByDescending(x => x.Size).Take(25).ToList();
                        }
                    }
                    catch { }
                }
                foreach (var sub in Directory.GetDirectories(d)) stack.Push(sub);
            }
            catch { }
        }

        var sb = new StringBuilder();
        sb.AppendLine(pl ? $"Folder: {path}" : $"Folder: {path}");
        sb.AppendLine(pl ? $"Razem: {files:N0} plików • {FileEntryItem.FormatBytes(bytes)}" : $"Total: {files:N0} files • {FileEntryItem.FormatBytes(bytes)}");
        sb.AppendLine(new string('-', 76));
        foreach (var t in top) sb.AppendLine($"{FileEntryItem.FormatBytes(t.Size),10}  |  {t.Mod:yyyy-MM-dd}  |  {t.Rel}");

        var win = new Window
        {
            Title = $"{Path.GetFileName(path)} — Quick Look",
            Width = 760, Height = 500,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x11, 0x20))
        };
        win.PreviewKeyDown += (_, e) => { if (e.Key == Key.Space || e.Key == Key.Escape) { e.Handled = true; win.Close(); } };
        win.Content = new System.Windows.Controls.TextBox
        {
            Text = sb.ToString(), IsReadOnly = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = new SolidColorBrush(Color.FromRgb(0x11, 0x1A, 0x2E)), Foreground = System.Windows.Media.Brushes.White,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12, Padding = new Thickness(14)
        };
        win.ShowDialog();
    }

    private static UIElement BuildBottomBar(string path, string info, bool pl)
    {
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x11, 0x1A, 0x2E)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x23, 0x32, 0x4D)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 8, 14, 8)
        };
        var dock = new DockPanel();
        var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        var bRev = new System.Windows.Controls.Button { Content = pl ? "📂 Eksplorator" : "📂 Reveal", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0), Cursor = System.Windows.Input.Cursors.Hand };
        bRev.Click += (_, _) => { try { Process.Start("explorer.exe", $"/select,\"{path}\""); } catch { } };
        var bOpen = new System.Windows.Controls.Button { Content = pl ? "↗ Otwórz" : "↗ Open", Padding = new Thickness(10, 4, 10, 4), Cursor = System.Windows.Input.Cursors.Hand };
        bOpen.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { } };
        btns.Children.Add(bRev); btns.Children.Add(bOpen);
        DockPanel.SetDock(btns, Dock.Right);
        dock.Children.Add(btns);
        dock.Children.Add(new TextBlock
        {
            Text = $"{info}  •  {(pl ? "Spacja / Esc — zamknij" : "Space / Esc — close")}",
            Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center
        });
        bar.Child = dock;
        return bar;
    }

    private static UIElement BuildFallback(FileInfo fi, string sizeText, bool pl) =>
        new TextBlock
        {
            Text = pl
                ? $"Plik: {fi.Name}\nRozmiar: {sizeText}\nZmodyfikowano: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}\nŚcieżka: {fi.FullName}"
                : $"File: {fi.Name}\nSize: {sizeText}\nModified: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}\nPath: {fi.FullName}",
            Foreground = System.Windows.Media.Brushes.White,
            Margin = new Thickness(22), TextWrapping = TextWrapping.Wrap, FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        };
}
