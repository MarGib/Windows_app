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

        // Top Stage: Real WASAPI Loopback Rainbow Equalizer + Oscilloscope (Winamp-style!)
        const int barCount = 28;
        var bars = new Rectangle[barCount];
        var caps = new Rectangle[barCount];
        var heights = new double[barCount];
        var capHeights = new double[barCount];
        var waveBuf = new float[128];
        var specBuf = new float[barCount];
        Polyline? scopeLine = null;
        int vizMode = 0; // 0 = Bars (default), 1 = Wave, 2 = Both
        WasapiLoopbackService? wasapi = isAudio ? new WasapiLoopbackService() : null;
        wasapi?.Start();

        if (isAudio)
        {
            var stage = new Grid { Margin = new Thickness(20, 14, 20, 6) };
            stage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Track badge + title + Viz Mode toggle
            var headDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnViz = new Button
            {
                Content = "▮ Bars",
                Style = (Style)owner.FindResource("ActionButton"),
                Padding = new Thickness(9, 3, 9, 3),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(btnViz, Dock.Right);
            headDock.Children.Add(btnViz);

            var head = new StackPanel();
            head.Children.Add(new TextBlock
            {
                Text = System.IO.Path.GetFileNameWithoutExtension(fi.Name),
                FontSize = 15.5, FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            head.Children.Add(new TextBlock
            {
                Text = $"{fi.Extension.TrimStart('.').ToUpperInvariant()}  •  {(pl ? "WASAPI Live • Winamp Spectrum & Oscilloscope" : "WASAPI Live • Spectrum & Oscilloscope")}",
                FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                Margin = new Thickness(0, 2, 0, 0)
            });
            headDock.Children.Add(head);
            Grid.SetRow(headDock, 0);
            stage.Children.Add(headDock);

            // Hidden audio MediaElement
            media.Width = 0; media.Height = 0;
            stage.Children.Add(media);

            // Viz stage container
            var vizHost = new Grid { Height = 138, VerticalAlignment = VerticalAlignment.Bottom };
            var eqGrid = new Grid { VerticalAlignment = VerticalAlignment.Bottom, Height = 132 };
            for (int i = 0; i < barCount; i++)
                eqGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Classic rainbow hue-to-RGB helper
            static Color HueToRgb(double h)
            {
                h = (h % 360 + 360) % 360;
                double c = 1, x = c * (1 - Math.Abs((h / 60) % 2 - 1));
                double r = 0, g = 0, b = 0;
                if (h < 60) { r = c; g = x; }
                else if (h < 120) { r = x; g = c; }
                else if (h < 180) { g = c; b = x; }
                else if (h < 240) { g = x; b = c; }
                else if (h < 300) { r = x; b = c; }
                else { r = c; b = x; }
                return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
            }

            for (int i = 0; i < barCount; i++)
            {
                var c = HueToRgb(i * (300.0 / barCount)); // Rainbow red→orange→yellow→green→cyan→blue→violet
                var colHost = new Grid { Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Bottom, Height = 132 };
                var r = new Rectangle
                {
                    Height = 6,
                    RadiusX = 2.5, RadiusY = 2.5,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Fill = new LinearGradientBrush(c, Color.FromArgb(145, c.R, c.G, c.B), 90)
                };
                var cap = new Rectangle
                {
                    Height = 3,
                    RadiusX = 1.5, RadiusY = 1.5,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 6),
                    Fill = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
                    Opacity = 0.92
                };
                colHost.Children.Add(r);
                colHost.Children.Add(cap);
                Grid.SetColumn(colHost, i);
                eqGrid.Children.Add(colHost);
                bars[i] = r;
                caps[i] = cap;
                heights[i] = 6;
                capHeights[i] = 6;
            }
            vizHost.Children.Add(eqGrid);

            // Rainbow Line Oscilloscope overlay
            var rainbowBrush = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0.5), EndPoint = new System.Windows.Point(1, 0.5) };
            rainbowBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x4D, 0x6D), 0.0));
            rainbowBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0xFB, 0xBF, 0x24), 0.25));
            rainbowBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0x4A, 0xDE, 0x80), 0.5));
            rainbowBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0x38, 0xBD, 0xF8), 0.75));
            rainbowBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0xC0, 0x84, 0xFC), 1.0));

            scopeLine = new Polyline
            {
                Stroke = rainbowBrush,
                StrokeThickness = 2.4,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            vizHost.Children.Add(scopeLine);

            btnViz.Click += (_, _) =>
            {
                vizMode = (vizMode + 1) % 3;
                eqGrid.Visibility = vizMode == 1 ? Visibility.Collapsed : Visibility.Visible;
                scopeLine.Visibility = vizMode == 0 ? Visibility.Collapsed : Visibility.Visible;
                btnViz.Content = vizMode == 0 ? "▮ Bars" : vizMode == 1 ? "〜 Wave" : "🌈 Both";
            };

            Grid.SetRow(vizHost, 1);
            stage.Children.Add(vizHost);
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

        // Smooth ~33 FPS timer driving real WASAPI Loopback FFT Bars + Oscilloscope Line
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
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

            if (isAudio && wasapi != null)
            {
                wasapi.CopySnapshot(waveBuf, specBuf);
                for (int i = 0; i < barCount; i++)
                {
                    double target = isPlaying ? Math.Max(5, Math.Min(126, specBuf[i] * 130.0)) : 5;
                    heights[i] += (target - heights[i]) * (target > heights[i] ? 0.65 : 0.22);
                    bars[i].Height = Math.Max(5, heights[i]);

                    if (heights[i] >= capHeights[i]) capHeights[i] = heights[i];
                    else capHeights[i] = Math.Max(heights[i], capHeights[i] - 2.6);
                    caps[i].Margin = new Thickness(0, 0, 0, capHeights[i] + 2);
                }

                if (scopeLine != null)
                {
                    double w = scopeLine.ActualWidth > 10 ? scopeLine.ActualWidth : 520;
                    double h = scopeLine.ActualHeight > 10 ? scopeLine.ActualHeight : 138;
                    double mid = h * 0.5;
                    var pts = new PointCollection(waveBuf.Length);
                    for (int i = 0; i < waveBuf.Length; i++)
                    {
                        double x = (i / (double)(waveBuf.Length - 1)) * w;
                        double y = mid - Math.Max(-1f, Math.Min(1f, waveBuf[i] * 2.2f)) * (h * 0.44);
                        pts.Add(new System.Windows.Point(x, y));
                    }
                    scopeLine.Points = pts;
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

        win.Closed += (_, _) => { timer.Stop(); wasapi?.Dispose(); try { media.Stop(); media.Close(); } catch { } };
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
