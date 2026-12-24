using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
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
            Width = isAudio ? 560 : isVideo ? 980 : 860,
            Height = isAudio ? 370 : isVideo ? 640 : 600,
            MinWidth = 440, MinHeight = 280,
            WindowStyle = WindowStyle.None,
            ResizeMode = isAudio ? ResizeMode.NoResize : ResizeMode.CanResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = new SolidColorBrush(Color.FromRgb(0x09, 0x0F, 0x1D))
        };
        WindowChromeHelper.AttachWorkAreaFix(win);
        System.Windows.Shell.WindowChrome.SetWindowChrome(win, new System.Windows.Shell.WindowChrome
        {
            CaptionHeight = 32,
            ResizeBorderThickness = new Thickness(isAudio ? 0 : 6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });

        var frame = new Grid();
        frame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Custom title bar
        frame.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
        frame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom bar

        // Custom frameless dark title bar
        var titleBar = new Border
        {
            Height = 32,
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x16, 0x28)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x23, 0x32, 0x4D)),
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        var tbDock = new DockPanel();
        var winBtns = new StackPanel { Orientation = Orientation.Horizontal };
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(winBtns, true);
        Button MakeCap(string txt, Action onClick, bool isClose = false)
        {
            var b = new Button
            {
                Content = txt, Width = 38, Height = 32,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5, Cursor = System.Windows.Input.Cursors.Hand
            };
            b.Click += (_, _) => onClick();
            if (isClose)
            {
                b.MouseEnter += (_, _) => { b.Background = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26)); b.Foreground = System.Windows.Media.Brushes.White; };
                b.MouseLeave += (_, _) => { b.Background = System.Windows.Media.Brushes.Transparent; b.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)); };
            }
            return b;
        }
        Button? btnMax = null;
        if (!isAudio)
        {
            btnMax = MakeCap("☐", () => win.WindowState = win.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            winBtns.Children.Add(btnMax);
        }
        winBtns.Children.Add(MakeCap("✕", () => win.Close(), true));
        win.StateChanged += (_, _) =>
        {
            if (btnMax != null) btnMax.Content = win.WindowState == WindowState.Maximized ? "❐" : "☐";
        };
        DockPanel.SetDock(winBtns, Dock.Right);
        tbDock.Children.Add(winBtns);
        tbDock.Children.Add(new TextBlock
        {
            Text = $"{fi.Name}",
            Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
            FontSize = 12, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 10, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        titleBar.Child = tbDock;
        Grid.SetRow(titleBar, 0);
        frame.Children.Add(titleBar);

        bool isFullscreen = false;
        var bottomBar = BuildBottomBar(owner, path, "", pl);

        win.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (isFullscreen) ToggleFullscreen(false);
                else win.Close();
            }
            else if (e.Key == Key.Space && !isVideo)
            {
                e.Handled = true;
                win.Close();
            }
        };

        void ToggleFullscreen(bool on)
        {
            isFullscreen = on;
            titleBar.Visibility = Visibility.Visible;
            if (on)
            {
                bottomBar.Visibility = Visibility.Collapsed;
                win.WindowState = WindowState.Maximized;
            }
            else
            {
                bottomBar.Visibility = Visibility.Visible;
                win.WindowState = WindowState.Normal;
            }
        }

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
            body = BuildMediaPlayer(owner, win, path, fi, isAudio, pl, () => ToggleFullscreen(!isFullscreen));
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
            win.Width = 520; win.Height = 270;
            body = BuildFallback(fi, sizeText, pl);
        }

        Grid.SetRow(body, 1);
        frame.Children.Add(body);
        bottomBar = BuildBottomBar(owner, path, $"{sizeText}{metaExtra}  •  {fi.LastWriteTime:yyyy-MM-dd HH:mm}", pl);
        Grid.SetRow(bottomBar, 2);
        frame.Children.Add(bottomBar);
        win.Content = frame;
        win.ShowDialog();
    }

    private static string FmtTime(TimeSpan t)
        => t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";

    private sealed class SubCue { public TimeSpan Start; public TimeSpan End; public string Text = ""; }

    private static List<SubCue> LoadSubtitlesForMedia(string mediaPath)
    {
        var cues = new List<SubCue>();
        try
        {
            string dir = System.IO.Path.GetDirectoryName(mediaPath) ?? "";
            string stem = System.IO.Path.GetFileNameWithoutExtension(mediaPath);
            string[] candidates = {
                System.IO.Path.Combine(dir, stem + ".srt"),
                System.IO.Path.Combine(dir, stem + ".vtt"),
                System.IO.Path.Combine(dir, stem + ".pl.srt"),
                System.IO.Path.Combine(dir, stem + ".en.srt")
            };
            string? found = candidates.FirstOrDefault(File.Exists);
            if (found == null && Directory.Exists(dir))
                found = Directory.GetFiles(dir, "*.srt").FirstOrDefault();
            if (found == null) return cues;

            string raw = File.ReadAllText(found, Encoding.UTF8);
            var rx = new Regex(@"(\d{2}:\d{2}:\d{2}[,\.]\d{3})\s*-->\s*(\d{2}:\d{2}:\d{2}[,\.]\d{3})\s*\r?\n([\s\S]*?)(?=\r?\n\r?\n|\z)");
            foreach (Match m in rx.Matches(raw))
            {
                if (TimeSpan.TryParse(m.Groups[1].Value.Replace(',', '.'), out var st) &&
                    TimeSpan.TryParse(m.Groups[2].Value.Replace(',', '.'), out var en))
                {
                    string txt = Regex.Replace(m.Groups[3].Value, "<.*?>", "").Trim();
                    if (!string.IsNullOrEmpty(txt)) cues.Add(new SubCue { Start = st, End = en, Text = txt });
                }
            }
        }
        catch { }
        return cues;
    }

    private static int DetectMp4RotationDegrees(string path)
    {
        try
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext is not ".mp4" and not ".mov" and not ".m4v" and not ".3gp") return 0;

            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return FindMoovRotation(fs, 0, fs.Length);
        }
        catch { return 0; }
    }

    private static uint ReadUInt32BE(Stream s)
    {
        int b0 = s.ReadByte(), b1 = s.ReadByte(), b2 = s.ReadByte(), b3 = s.ReadByte();
        if (b3 < 0) return 0;
        return ((uint)b0 << 24) | ((uint)b1 << 16) | ((uint)b2 << 8) | (uint)b3;
    }

    private static long ReadInt64BE(Stream s)
    {
        long hi = ReadUInt32BE(s);
        long lo = ReadUInt32BE(s);
        return (hi << 32) | (lo & 0xFFFFFFFFL);
    }

    private static int ReadInt32BE(Stream s) => unchecked((int)ReadUInt32BE(s));

    private static string ReadFourCC(Stream s)
    {
        var buf = new byte[4];
        if (s.Read(buf, 0, 4) < 4) return "";
        return Encoding.ASCII.GetString(buf);
    }

    private static int FindMoovRotation(FileStream fs, long start, long end)
    {
        long pos = start;
        while (pos + 8 <= end)
        {
            fs.Position = pos;
            uint sz32 = ReadUInt32BE(fs);
            string type = ReadFourCC(fs);
            long hdr = 8;
            long size = sz32;
            if (sz32 == 1)
            {
                if (pos + 16 > end) break;
                size = ReadInt64BE(fs);
                hdr = 16;
            }
            else if (sz32 == 0)
            {
                size = end - pos;
            }
            if (size < hdr || pos + size > end) break;

            if (type == "moov")
                return FindTrakRotation(fs, pos + hdr, pos + size);

            pos += size;
        }
        return 0;
    }

    private static int FindTrakRotation(FileStream fs, long start, long end)
    {
        long pos = start;
        while (pos + 8 <= end)
        {
            fs.Position = pos;
            uint sz32 = ReadUInt32BE(fs);
            string type = ReadFourCC(fs);
            long hdr = 8;
            long size = sz32;
            if (sz32 == 1) { if (pos + 16 > end) break; size = ReadInt64BE(fs); hdr = 16; }
            else if (sz32 == 0) size = end - pos;
            if (size < hdr || pos + size > end) break;

            if (type == "trak")
            {
                int rot = ReadTrakBox(fs, pos + hdr, pos + size);
                if (rot >= 0) return rot;
            }
            pos += size;
        }
        return 0;
    }

    private static int ReadTrakBox(FileStream fs, long start, long end)
    {
        bool isVideoTrack = false;
        int rotation = 0;
        long pos = start;
        while (pos + 8 <= end)
        {
            fs.Position = pos;
            uint sz32 = ReadUInt32BE(fs);
            string type = ReadFourCC(fs);
            long hdr = 8;
            long size = sz32;
            if (sz32 == 1) { if (pos + 16 > end) break; size = ReadInt64BE(fs); hdr = 16; }
            else if (sz32 == 0) size = end - pos;
            if (size < hdr || pos + size > end) break;

            long payload = pos + hdr;
            if (type == "tkhd" && payload + 60 <= pos + size)
            {
                fs.Position = payload;
                int version = fs.ReadByte();
                // matrix starts after: version(1)+flags(3) + creation/mod/trackId/reserved/duration + reserved(8)+layer(2)+altGroup(2)+volume(2)+reserved(2)
                long matrixOffset = payload + (version == 1 ? 52 : 40);
                if (matrixOffset + 16 <= pos + size)
                {
                    fs.Position = matrixOffset;
                    double a = ReadInt32BE(fs) / 65536.0;
                    double b = ReadInt32BE(fs) / 65536.0;
                    if (Math.Abs(a) > 0.001 || Math.Abs(b) > 0.001)
                    {
                        int deg = (int)Math.Round(Math.Atan2(b, a) * (180.0 / Math.PI));
                        deg = ((deg % 360) + 360) % 360;
                        // Snap to nearest 90° increment
                        rotation = (((deg + 45) / 90) * 90) % 360;
                    }
                }
            }
            else if (type == "mdia")
            {
                if (HasVideoHandler(fs, payload, pos + size)) isVideoTrack = true;
            }
            pos += size;
        }
        return isVideoTrack ? rotation : -1;
    }

    private static bool HasVideoHandler(FileStream fs, long start, long end)
    {
        long pos = start;
        while (pos + 8 <= end)
        {
            fs.Position = pos;
            uint sz32 = ReadUInt32BE(fs);
            string type = ReadFourCC(fs);
            long hdr = 8;
            long size = sz32;
            if (sz32 == 1) { if (pos + 16 > end) break; size = ReadInt64BE(fs); hdr = 16; }
            else if (sz32 == 0) size = end - pos;
            if (size < hdr || pos + size > end) break;

            if (type == "hdlr" && pos + hdr + 12 <= pos + size)
            {
                fs.Position = pos + hdr + 8; // version(1)+flags(3)+pre_defined(4)
                return ReadFourCC(fs) == "vide";
            }
            pos += size;
        }
        return false;
    }

    private static UIElement BuildMediaPlayer(Window owner, Window win, string path, FileInfo fi, bool isAudio, bool pl, Action toggleFullscreen)
    {
        bool isPlaying = true;
        bool isMuted = false;
        bool isProgrammaticSeek = false;
        bool isDraggingSeek = false;
        bool showSubs = true;
        double prevVol = 0.85;
        int rotationDeg = isAudio ? 0 : DetectMp4RotationDegrees(path);
        var subs = isAudio ? new List<SubCue>() : LoadSubtitlesForMedia(path);

        var media = new MediaElement
        {
            Source = new Uri(path),
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Stop,
            Stretch = Stretch.Uniform,
            Volume = 0.85,
            ScrubbingEnabled = true
        };
        if (!isAudio && rotationDeg != 0)
            media.LayoutTransform = new RotateTransform(rotationDeg);

        var outer = new Grid { Background = new LinearGradientBrush(Color.FromRgb(0x07, 0x0D, 0x1A), Color.FromRgb(0x0F, 0x17, 0x2A), 90) };
        outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        const int barCount = 56;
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

        TextBlock? txtSub = null;

        if (isAudio)
        {
            var stage = new Grid { Margin = new Thickness(20, 14, 20, 6) };
            stage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var headDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnViz = new Button { Content = "▮ Bars", Style = (Style)owner.FindResource("ActionButton"), Padding = new Thickness(9, 3, 9, 3), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(btnViz, Dock.Right);
            headDock.Children.Add(btnViz);

            var head = new StackPanel();
            head.Children.Add(new TextBlock { Text = System.IO.Path.GetFileNameWithoutExtension(fi.Name), FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = System.Windows.Media.Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis });
            head.Children.Add(new TextBlock { Text = $"{fi.Extension.TrimStart('.').ToUpperInvariant()}  •  WASAPI Live Spectrum", FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)), Margin = new Thickness(0, 2, 0, 0) });
            headDock.Children.Add(head);
            Grid.SetRow(headDock, 0);
            stage.Children.Add(headDock);

            media.Width = 0; media.Height = 0;
            stage.Children.Add(media);

            var vizHost = new Grid { Height = 138, VerticalAlignment = VerticalAlignment.Bottom };
            var eqGrid = new Grid { VerticalAlignment = VerticalAlignment.Bottom, Height = 132 };
            for (int i = 0; i < barCount; i++) eqGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            static Color HueToRgb(double h)
            {
                h = (h % 360 + 360) % 360;
                double c = 1, x = c * (1 - Math.Abs((h / 60) % 2 - 1));
                double r = 0, g = 0, b = 0;
                if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; } else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
                return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
            }

            for (int i = 0; i < barCount; i++)
            {
                var c = HueToRgb(i * (300.0 / barCount));
                var colHost = new Grid { Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Bottom, Height = 132 };
                var r = new Rectangle { Height = 6, RadiusX = 1.2, RadiusY = 1.2, VerticalAlignment = VerticalAlignment.Bottom, Fill = new LinearGradientBrush(c, Color.FromArgb(150, c.R, c.G, c.B), 90) };
                var cap = new Rectangle { Height = 2, RadiusX = 1, RadiusY = 1, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 6), Fill = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)), Opacity = 0.92 };
                colHost.Children.Add(r); colHost.Children.Add(cap);
                Grid.SetColumn(colHost, i); eqGrid.Children.Add(colHost);
                bars[i] = r; caps[i] = cap; heights[i] = 6; capHeights[i] = 6;
            }
            vizHost.Children.Add(eqGrid);

            var rainbow = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0.5), EndPoint = new System.Windows.Point(1, 0.5) };
            rainbow.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x4D, 0x6D), 0.0));
            rainbow.GradientStops.Add(new GradientStop(Color.FromRgb(0xFB, 0xBF, 0x24), 0.25));
            rainbow.GradientStops.Add(new GradientStop(Color.FromRgb(0x4A, 0xDE, 0x80), 0.5));
            rainbow.GradientStops.Add(new GradientStop(Color.FromRgb(0x38, 0xBD, 0xF8), 0.75));
            rainbow.GradientStops.Add(new GradientStop(Color.FromRgb(0xC0, 0x84, 0xFC), 1.0));

            scopeLine = new Polyline { Stroke = rainbow, StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            vizHost.Children.Add(scopeLine);

            btnViz.Click += (_, _) =>
            {
                vizMode = (vizMode + 1) % 3;
                eqGrid.Visibility = vizMode == 1 ? Visibility.Collapsed : Visibility.Visible;
                scopeLine.Visibility = vizMode == 0 ? Visibility.Collapsed : Visibility.Visible;
                btnViz.Content = vizMode == 0 ? "▮ Bars" : vizMode == 1 ? "〜 Wave" : "🌈 Both";
            };
            Grid.SetRow(vizHost, 1); stage.Children.Add(vizHost);
            Grid.SetRow(stage, 0); outer.Children.Add(stage);
        }
        else
        {
            var videoStage = new Grid { Background = System.Windows.Media.Brushes.Black };
            videoStage.Children.Add(media);
            txtSub = new TextBlock
            {
                Text = "", FontSize = 20, FontWeight = FontWeights.SemiBold,
                Foreground = System.Windows.Media.Brushes.White,
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(40, 0, 40, 22),
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 8, ShadowDepth = 2, Opacity = 1 }
            };
            videoStage.Children.Add(txtSub);
            videoStage.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) toggleFullscreen(); };
            Grid.SetRow(videoStage, 0); outer.Children.Add(videoStage);
        }

        // Modern Control Deck
        var deck = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x11, 0x1A, 0x2E)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x23, 0x32, 0x4D)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10)
        };
        var deckStack = new StackPanel();

        var seekRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });

        var txtCur = new TextBlock { Text = "00:00", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), VerticalAlignment = VerticalAlignment.Center };
        var txtTot = new TextBlock { Text = "00:00", FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        var sldSeek = new Slider { Minimum = 0, Maximum = 100, Value = 0, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), Cursor = System.Windows.Input.Cursors.Hand };
        Grid.SetColumn(txtCur, 0); Grid.SetColumn(sldSeek, 1); Grid.SetColumn(txtTot, 2);
        seekRow.Children.Add(txtCur); seekRow.Children.Add(sldSeek); seekRow.Children.Add(txtTot);
        deckStack.Children.Add(seekRow);

        var btnRow = new DockPanel();
        var rightControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        Button? bRotate = null;
        Action<int>? applyRotation = null;

        if (!isAudio)
        {
            var speeds = new[] { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 };
            int spIdx = 2;
            var bSpeed = new Button { Content = "1×", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 4, 8, 4) };
            bSpeed.Click += (_, _) => { spIdx = (spIdx + 1) % speeds.Length; media.SpeedRatio = speeds[spIdx]; bSpeed.Content = $"{speeds[spIdx]}×"; };
            rightControls.Children.Add(bSpeed);

            bRotate = new Button
            {
                Content = rotationDeg == 0 ? "↻" : $"↻ {rotationDeg}°",
                Style = (Style)owner.FindResource(rotationDeg == 0 ? "ActionButton" : "PrimaryButton"),
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(8, 4, 8, 4),
                ToolTip = pl ? "Obróć wideo (R / Shift+R)" : "Rotate video (R / Shift+R)"
            };
            applyRotation = delta =>
            {
                rotationDeg = ((rotationDeg + delta) % 360 + 360) % 360;
                media.LayoutTransform = rotationDeg == 0 ? Transform.Identity : new RotateTransform(rotationDeg);
                bRotate.Content = rotationDeg == 0 ? "↻" : $"↻ {rotationDeg}°";
                bRotate.Style = (Style)owner.FindResource(rotationDeg == 0 ? "ActionButton" : "PrimaryButton");
            };
            bRotate.Click += (_, _) => applyRotation(90);
            rightControls.Children.Add(bRotate);

            if (subs.Count > 0)
            {
                var bCc = new Button { Content = "CC", Style = (Style)owner.FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 4, 8, 4), ToolTip = $"Subtitles ({subs.Count} cues)" };
                bCc.Click += (_, _) => { showSubs = !showSubs; bCc.Style = (Style)owner.FindResource(showSubs ? "PrimaryButton" : "ActionButton"); if (!showSubs && txtSub != null) txtSub.Text = ""; };
                rightControls.Children.Add(bCc);
            }

            var bFs = new Button { Content = "⛶", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 4, 8, 4), ToolTip = "Fullscreen (F)" };
            bFs.Click += (_, _) => toggleFullscreen();
            rightControls.Children.Add(bFs);
        }

        var bMute = new Button { Content = "🔊", Style = (Style)owner.FindResource("ActionButton"), Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(0, 0, 4, 0) };
        var sldVol = new Slider { Minimum = 0, Maximum = 1, Value = 0.85, Width = 80, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand };
        bMute.Click += (_, _) =>
        {
            isMuted = !isMuted;
            if (isMuted) { prevVol = sldVol.Value; sldVol.Value = 0; bMute.Content = "🔇"; }
            else { sldVol.Value = prevVol > 0 ? prevVol : 0.85; bMute.Content = "🔊"; }
        };
        rightControls.Children.Add(bMute); rightControls.Children.Add(sldVol);
        DockPanel.SetDock(rightControls, Dock.Right);
        btnRow.Children.Add(rightControls);

        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        var bBack = new Button { Content = "⏪ -10s", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 5, 0), Padding = new Thickness(9, 4, 9, 4) };
        var bPlayPause = new Button { Content = "⏸ Pause", Style = (Style)owner.FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 5, 0), Padding = new Thickness(15, 4, 15, 4), MinWidth = 94 };
        var bStop = new Button { Content = "⏹ Stop", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 5, 0), Padding = new Thickness(9, 4, 9, 4) };
        var bFwd = new Button { Content = "+10s ⏩", Style = (Style)owner.FindResource("ActionButton"), Padding = new Thickness(9, 4, 9, 4) };
        btns.Children.Add(bBack); btns.Children.Add(bPlayPause); btns.Children.Add(bStop); btns.Children.Add(bFwd);
        btnRow.Children.Add(btns);
        deckStack.Children.Add(btnRow);
        deck.Child = deckStack;
        Grid.SetRow(deck, 1);
        outer.Children.Add(deck);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(isAudio ? 30 : 120) };
        timer.Tick += (_, _) =>
        {
            if (media.NaturalDuration.HasTimeSpan && !isDraggingSeek)
            {
                double total = Math.Max(0.1, media.NaturalDuration.TimeSpan.TotalSeconds);
                isProgrammaticSeek = true;
                sldSeek.Maximum = total;
                sldSeek.Value = Math.Min(total, media.Position.TotalSeconds);
                isProgrammaticSeek = false;
                txtCur.Text = FmtTime(media.Position);
                txtTot.Text = FmtTime(media.NaturalDuration.TimeSpan);
            }

            if (txtSub != null && showSubs && subs.Count > 0)
            {
                var pos = media.Position;
                var cue = subs.FirstOrDefault(c => pos >= c.Start && pos <= c.End);
                txtSub.Text = cue != null ? cue.Text : "";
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
                if (scopeLine != null && scopeLine.Visibility == Visibility.Visible)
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

        void SeekTo(double seconds)
        {
            if (!media.NaturalDuration.HasTimeSpan) return;
            double clamped = Math.Max(0, Math.Min(media.NaturalDuration.TimeSpan.TotalSeconds, seconds));
            media.Position = TimeSpan.FromSeconds(clamped);
            txtCur.Text = FmtTime(media.Position);
        }

        void TogglePlay()
        {
            if (isPlaying) { media.Pause(); isPlaying = false; bPlayPause.Content = "▶ Play"; }
            else { media.Play(); isPlaying = true; bPlayPause.Content = "⏸ Pause"; }
        }

        // Reliable drag + click-on-track seek on large MKV/MP4 files!
        sldSeek.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => isDraggingSeek = true));
        sldSeek.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) => { isDraggingSeek = false; SeekTo(sldSeek.Value); }));
        sldSeek.ValueChanged += (_, e) => { if (!isProgrammaticSeek && !isDraggingSeek && media.NaturalDuration.HasTimeSpan && Math.Abs(e.NewValue - media.Position.TotalSeconds) > 1.2) SeekTo(e.NewValue); };

        bPlayPause.Click += (_, _) => TogglePlay();
        bStop.Click += (_, _) => { media.Stop(); isPlaying = false; bPlayPause.Content = "▶ Play"; isProgrammaticSeek = true; sldSeek.Value = 0; isProgrammaticSeek = false; txtCur.Text = "00:00"; };
        bBack.Click += (_, _) => SeekTo(media.Position.TotalSeconds - 10);
        bFwd.Click += (_, _) => SeekTo(media.Position.TotalSeconds + 10);
        sldVol.ValueChanged += (_, _) => media.Volume = sldVol.Value;
        media.MediaEnded += (_, _) => { isPlaying = false; bPlayPause.Content = "▶ Play"; };

        win.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.P || e.Key == Key.K || (!isAudio && e.Key == Key.Space)) { TogglePlay(); e.Handled = true; }
            else if (e.Key == Key.R && !isAudio && applyRotation != null) { applyRotation(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -90 : 90); e.Handled = true; }
            else if (e.Key == Key.F && !isAudio) { toggleFullscreen(); e.Handled = true; }
            else if (e.Key == Key.C && !isAudio && subs.Count > 0) { showSubs = !showSubs; if (!showSubs && txtSub != null) txtSub.Text = ""; e.Handled = true; }
            else if (e.Key == Key.Left) { SeekTo(media.Position.TotalSeconds - (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 60 : 10)); e.Handled = true; }
            else if (e.Key == Key.Right) { SeekTo(media.Position.TotalSeconds + (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 60 : 10)); e.Handled = true; }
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
            Text = $"{info}  •  {(pl ? "Esc — zamknij  •  F — pełny ekran" : "Esc — close  •  F — fullscreen")}",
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
