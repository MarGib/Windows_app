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
using System.Windows.Shapes;
using System.Windows.Threading;
using NovaCommander.Models;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using Orientation = System.Windows.Controls.Orientation;
using Rectangle = System.Windows.Shapes.Rectangle;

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
        bool isAudio = ext is ".mp3" or ".wav" or ".m4a" or ".ogg" or ".flac" or ".aac" or ".wma";
        bool isVideo = ext is ".mp4" or ".wmv" or ".avi" or ".mov" or ".mkv" or ".webm";

        var win = new Window
        {
            Title = $"{fi.Name} — Quick Look",
            Width = isAudio ? 560 : 860,
            Height = isAudio ? 360 : 600,
            ResizeMode = isAudio ? ResizeMode.NoResize : ResizeMode.CanResize,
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

        if (ext is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".tif" or ".tiff" or ".ico")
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
        else if (isAudio || isVideo)
        {
            body = BuildMediaPlayer(owner, win, path, fi, isAudio, pl);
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
        var bottomBar = BuildBottomBar(owner, path, $"{sizeText}{metaExtra}  •  {fi.LastWriteTime:yyyy-MM-dd HH:mm}", pl);
        Grid.SetRow(bottomBar, 1);
        root.Children.Add(bottomBar);
        win.Content = root;
        win.ShowDialog();
    }

    private static UIElement BuildMediaPlayer(Window owner, Window win, string path, FileInfo fi, bool isAudio, bool pl)
    {
        bool isPlaying = true;
        bool isDraggingSeek = false;
        var rng = new Random();

        var media = new MediaElement
        {
            Source = new Uri(path),
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Stop,
            Stretch = Stretch.Uniform,
            Volume = 0.85
        };

        var outer = new Grid { Background = new LinearGradientBrush(Color.FromRgb(0x0B, 0x12, 0x24), Color.FromRgb(0x11, 0x1A, 0x33), 90) };
        outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Top Stage: Animated 28-bar Equalizer (for Audio) or Live Video Frame
        const int barCount = 28;
        var bars = new Rectangle[barCount];
        var heights = new double[barCount];
        var targets = new double[barCount];

        if (isAudio)
        {
            var stage = new Grid { Margin = new Thickness(20, 18, 20, 6) };
            stage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Track badge + title
            var head = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            head.Children.Add(new TextBlock
            {
                Text = System.IO.Path.GetFileNameWithoutExtension(fi.Name),
                FontSize = 16, FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            head.Children.Add(new TextBlock
            {
                Text = $"{fi.Extension.TrimStart('.').ToUpperInvariant()}  •  {(pl ? "Odtwarzacz NovaCommander" : "NovaCommander Audio Player")}",
                FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0x72, 0xB6)),
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetRow(head, 0);
            stage.Children.Add(head);

            // Hidden audio MediaElement
            media.Width = 0; media.Height = 0;
            stage.Children.Add(media);

            // Animated Equalizer Canvas
            var eqGrid = new Grid { VerticalAlignment = VerticalAlignment.Bottom, Height = 128 };
            for (int i = 0; i < barCount; i++)
                eqGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            for (int i = 0; i < barCount; i++)
            {
                // Smooth cyan -> indigo -> pink gradient across spectrum
                double t = i / (double)(barCount - 1);
                var c = Color.FromRgb(
                    (byte)(0x38 + (0xF4 - 0x38) * t),
                    (byte)(0xBD + (0x72 - 0xBD) * t),
                    (byte)(0xF8 + (0xB6 - 0xF8) * t));
                var r = new Rectangle
                {
                    Height = 8,
                    RadiusX = 3, RadiusY = 3,
                    Margin = new Thickness(2, 0, 2, 0),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Fill = new LinearGradientBrush(c, Color.FromArgb(140, c.R, c.G, c.B), 90)
                };
                Grid.SetColumn(r, i);
                eqGrid.Children.Add(r);
                bars[i] = r;
                heights[i] = 10;
            }
            Grid.SetRow(eqGrid, 1);
            stage.Children.Add(eqGrid);
            Grid.SetRow(stage, 0);
            outer.Children.Add(stage);
        }
        else
        {
            Grid.SetRow(media, 0);
            outer.Children.Add(media);
        }

        // Control Deck
        var deck = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x13, 0x1D, 0x33)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x34, 0x4E)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(18, 10, 18, 12)
        };
        var deckStack = new StackPanel();

        var seekRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });

        var txtCur = new TextBlock { Text = "00:00", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), VerticalAlignment = VerticalAlignment.Center };
        var txtTot = new TextBlock { Text = "00:00", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        var sldSeek = new Slider { Minimum = 0, Maximum = 100, Value = 0, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), Cursor = System.Windows.Input.Cursors.Hand };
        Grid.SetColumn(txtCur, 0); Grid.SetColumn(sldSeek, 1); Grid.SetColumn(txtTot, 2);
        seekRow.Children.Add(txtCur); seekRow.Children.Add(sldSeek); seekRow.Children.Add(txtTot);
        deckStack.Children.Add(seekRow);

        var btnRow = new DockPanel();
        var volPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        volPanel.Children.Add(new TextBlock { Text = "🔊", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center });
        var sldVol = new Slider { Minimum = 0, Maximum = 1, Value = 0.85, Width = 86, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand };
        volPanel.Children.Add(sldVol);
        DockPanel.SetDock(volPanel, Dock.Right);
        btnRow.Children.Add(volPanel);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        var bBack = new Button { Content = "⏪ -5s", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 5, 10, 5) };
        var bPlayPause = new Button { Content = "⏸ Pause", Style = (Style)owner.FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(16, 5, 16, 5), MinWidth = 96 };
        var bStop = new Button { Content = "⏹ Stop", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 5, 10, 5) };
        var bFwd = new Button { Content = "+5s ⏩", Style = (Style)owner.FindResource("ActionButton"), Padding = new Thickness(10, 5, 10, 5) };
        btns.Children.Add(bBack); btns.Children.Add(bPlayPause); btns.Children.Add(bStop); btns.Children.Add(bFwd);
        btnRow.Children.Add(btns);
        deckStack.Children.Add(btnRow);
        deck.Child = deckStack;
        Grid.SetRow(deck, 1);
        outer.Children.Add(deck);

        // Smooth ~30 FPS timer for Equalizer animation + seek progress
        double phase = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        timer.Tick += (_, _) =>
        {
            if (media.NaturalDuration.HasTimeSpan && !isDraggingSeek)
            {
                double total = Math.Max(0.1, media.NaturalDuration.TimeSpan.TotalSeconds);
                sldSeek.Maximum = total;
                sldSeek.Value = Math.Min(total, media.Position.TotalSeconds);
                txtCur.Text = $"{media.Position:mm\\:ss}";
                txtTot.Text = $"{media.NaturalDuration.TimeSpan:mm\\:ss}";
            }

            if (isAudio)
            {
                phase += 0.24;
                for (int i = 0; i < barCount; i++)
                {
                    if (isPlaying)
                    {
                        double wave = Math.Abs(Math.Sin(phase + i * 0.42)) * 68.0
                                    + Math.Abs(Math.Cos(phase * 0.7 - i * 0.28)) * 32.0;
                        targets[i] = Math.Max(8, Math.Min(122, wave * (0.65 + rng.NextDouble() * 0.5)));
                    }
                    else targets[i] = 6;

                    heights[i] += (targets[i] - heights[i]) * (isPlaying ? 0.35 : 0.14);
                    bars[i].Height = Math.Max(5, heights[i]);
                }
            }
        };

        void TogglePlay()
        {
            if (isPlaying) { media.Pause(); isPlaying = false; bPlayPause.Content = "▶ Play"; }
            else { media.Play(); isPlaying = true; bPlayPause.Content = "⏸ Pause"; }
        }

        bPlayPause.Click += (_, _) => TogglePlay();
        bStop.Click += (_, _) => { media.Stop(); isPlaying = false; bPlayPause.Content = "▶ Play"; sldSeek.Value = 0; txtCur.Text = "00:00"; };
        bBack.Click += (_, _) => { media.Position = TimeSpan.FromSeconds(Math.Max(0, media.Position.TotalSeconds - 5)); };
        bFwd.Click += (_, _) => { if (media.NaturalDuration.HasTimeSpan) media.Position = TimeSpan.FromSeconds(Math.Min(media.NaturalDuration.TimeSpan.TotalSeconds, media.Position.TotalSeconds + 5)); };
        sldVol.ValueChanged += (_, _) => media.Volume = sldVol.Value;
        sldSeek.PreviewMouseDown += (_, _) => isDraggingSeek = true;
        sldSeek.PreviewMouseUp += (_, _) => { isDraggingSeek = false; media.Position = TimeSpan.FromSeconds(sldSeek.Value); };
        media.MediaEnded += (_, _) => { isPlaying = false; bPlayPause.Content = "▶ Play"; };

        win.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.P || e.Key == Key.K) { TogglePlay(); e.Handled = true; }
            else if (e.Key == Key.Left) { media.Position = TimeSpan.FromSeconds(Math.Max(0, media.Position.TotalSeconds - 5)); e.Handled = true; }
            else if (e.Key == Key.Right && media.NaturalDuration.HasTimeSpan) { media.Position = TimeSpan.FromSeconds(Math.Min(media.NaturalDuration.TimeSpan.TotalSeconds, media.Position.TotalSeconds + 5)); e.Handled = true; }
        };

        win.Closed += (_, _) => { timer.Stop(); try { media.Stop(); media.Close(); } catch { } };
        media.Play();
        timer.Start();
        return outer;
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
            Title = $"{System.IO.Path.GetFileName(path)} — Quick Look",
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

    private static UIElement BuildBottomBar(Window owner, string path, string info, bool pl)
    {
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x16, 0x28)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x23, 0x32, 0x4D)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 7, 14, 7)
        };
        var dock = new DockPanel();
        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        var bRev = new Button { Content = pl ? "📂 Eksplorator" : "📂 Reveal", Style = (Style)owner.FindResource("ActionButton"), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
        bRev.Click += (_, _) => { try { Process.Start("explorer.exe", $"/select,\"{path}\""); } catch { } };
        var bOpen = new Button { Content = pl ? "↗ Otwórz" : "↗ Open", Style = (Style)owner.FindResource("ActionButton"), Padding = new Thickness(10, 4, 10, 4) };
        bOpen.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { } };
        btns.Children.Add(bRev); btns.Children.Add(bOpen);
        DockPanel.SetDock(btns, Dock.Right);
        dock.Children.Add(btns);
        dock.Children.Add(new TextBlock
        {
            Text = $"{info}  •  {(pl ? "Spacja / Esc — zamknij" : "Space / Esc — close")}",
            Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontSize = 11, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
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
