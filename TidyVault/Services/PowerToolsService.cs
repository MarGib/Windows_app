using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using TidyVault.Models;
using Color = System.Windows.Media.Color;

namespace TidyVault.Services;

public static class PowerToolsService
{
    public static string QuarantineRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TidyVault", "Quarantine");

    // #10 Safe Quarantine (soft move instead of delete)
    public static (int Moved, string Folder) MoveToQuarantine(IEnumerable<string> paths)
    {
        string dayDir = Path.Combine(QuarantineRoot, DateTime.Now.ToString("yyyy-MM-dd"));
        Directory.CreateDirectory(dayDir);
        int moved = 0;
        var manifest = Path.Combine(dayDir, "quarantine_manifest.csv");
        foreach (var p in paths)
        {
            try
            {
                if (!File.Exists(p)) continue;
                string dest = Path.Combine(dayDir, $"{Guid.NewGuid():N}_{Path.GetFileName(p)}");
                File.Move(p, dest);
                File.AppendAllText(manifest, $"\"{p.Replace("\"", "\"\"")}\",\"{dest.Replace("\"", "\"\"")}\"\n", Encoding.UTF8);
                moved++;
            }
            catch { }
        }
        return (moved, dayDir);
    }

    public static int RestoreLatestQuarantine()
    {
        if (!Directory.Exists(QuarantineRoot)) return 0;
        var latest = Directory.GetDirectories(QuarantineRoot).OrderByDescending(d => d).FirstOrDefault();
        if (latest == null) return 0;
        string manifest = Path.Combine(latest, "quarantine_manifest.csv");
        if (!File.Exists(manifest)) return 0;

        int restored = 0;
        foreach (var line in File.ReadAllLines(manifest, Encoding.UTF8))
        {
            int split = line.IndexOf("\",\"", StringComparison.Ordinal);
            if (split < 0) continue;
            string orig = line.Substring(1, split - 1).Replace("\"\"", "\"");
            string qPath = line.Substring(split + 3).TrimEnd('"').Replace("\"\"", "\"");
            if (File.Exists(qPath) && !File.Exists(orig))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(orig)!);
                    File.Move(qPath, orig);
                    restored++;
                }
                catch { }
            }
        }
        return restored;
    }

    // #8 Export Windows User Settings (User PATH, Wallpaper, Theme, env info)
    public static void ExportWindowsUserSettings(string outPath)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"TidyVault Windows User Settings Snapshot ({DateTime.Now:yyyy-MM-dd HH:mm:ss})");
        sb.AppendLine(new string('=', 60));
        sb.AppendLine($"User: {Environment.UserName}");
        sb.AppendLine($"Machine: {Environment.MachineName}");
        sb.AppendLine();
        sb.AppendLine("[USER PATH]");
        sb.AppendLine(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "");
        sb.AppendLine();
        try
        {
            using var desktop = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
            sb.AppendLine("[WALLPAPER]");
            sb.AppendLine(desktop?.GetValue("WallPaper") as string ?? "—");
            using var pers = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            sb.AppendLine();
            sb.AppendLine("[THEME]");
            sb.AppendLine($"AppsUseLightTheme: {pers?.GetValue("AppsUseLightTheme")}");
            sb.AppendLine($"SystemUsesLightTheme: {pers?.GetValue("SystemUsesLightTheme")}");
        }
        catch { }
        File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
    }

    // #9 Smart Image Shrinker (safe copy to Shrunk_Images/ subfolder — never destroys originals)
    public static Task<(int Processed, long SavedBytes, string OutDir)> ShrinkImagesAsync(string folder, int maxDim = 1920, long quality = 82L)
    {
        return Task.Run(() =>
        {
            string outDir = Path.Combine(folder, "Shrunk_Images");
            Directory.CreateDirectory(outDir);
            var exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png" };
            int count = 0;
            long saved = 0;
            var jpgCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);

            foreach (var file in Directory.GetFiles(folder))
            {
                if (!exts.Contains(Path.GetExtension(file))) continue;
                try
                {
                    long origLen = new FileInfo(file).Length;
                    using var src = System.Drawing.Image.FromFile(file);
                    double scale = Math.Min(1.0, Math.Min((double)maxDim / src.Width, (double)maxDim / src.Height));
                    int w = Math.Max(1, (int)(src.Width * scale));
                    int h = Math.Max(1, (int)(src.Height * scale));

                    using var dst = new Bitmap(w, h);
                    using (var g = Graphics.FromImage(dst))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(src, 0, 0, w, h);
                    }
                    string dest = Path.Combine(outDir, Path.GetFileNameWithoutExtension(file) + ".jpg");
                    if (jpgCodec != null)
                    {
                        using var ep = new EncoderParameters(1);
                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                        dst.Save(dest, jpgCodec, ep);
                    }
                    else dst.Save(dest, ImageFormat.Jpeg);

                    long newLen = new FileInfo(dest).Length;
                    if (newLen < origLen) saved += origLen - newLen;
                    count++;
                }
                catch { }
            }
            return (count, saved, outDir);
        });
    }

    // #7 Batch Rename plan with pattern {YYYY}-{MM}-{DD}_{Name}_{###}
    public static List<SmartRenameItem> BuildBatchRenamePlan(string folder, string prefix)
    {
        var list = new List<SmartRenameItem>();
        if (!Directory.Exists(folder)) return list;
        string cleanPrefix = string.IsNullOrWhiteSpace(prefix) ? "File" : prefix.Trim();
        int idx = 1;
        foreach (var file in Directory.GetFiles(folder).OrderBy(f => File.GetLastWriteTime(f)))
        {
            string ext = Path.GetExtension(file);
            if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".ini", StringComparison.OrdinalIgnoreCase)) continue;
            var fi = new FileInfo(file);
            string suggested = $"{fi.LastWriteTime:yyyy-MM-dd}_{cleanPrefix}_{idx:000}{ext.ToLowerInvariant()}";
            idx++;
            list.Add(new SmartRenameItem
            {
                IsSelected = true,
                OldName = fi.Name,
                SuggestedName = suggested,
                Reason = "Batch pattern",
                FullPath = file,
                DirectoryPath = fi.DirectoryName ?? folder
            });
        }
        return list;
    }

    // #6 macOS-style Quick Look Window (Space/Esc closes; supports Images, PDF, Text & metadata)
    public static void ShowQuickPreview(Window owner, string path)
    {
        if (!File.Exists(path)) return;
        bool pl = LocalizationService.CurrentCode == "pl";
        var fi = new FileInfo(path);
        string ext = fi.Extension.ToLowerInvariant();
        string sizeText = fi.Length >= 1024L * 1024
            ? $"{fi.Length / (1024.0 * 1024.0):0.00} MB"
            : $"{fi.Length / 1024.0:0.0} KB";

        var win = new Window
        {
            Title = $"{fi.Name} — Quick Look",
            Width = 820, Height = 600,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x11, 0x20))
        };

        // Close immediately on Space or Esc (just like macOS Quick Look)
        win.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Space || e.Key == System.Windows.Input.Key.Escape)
            {
                e.Handled = true;
                win.Close();
            }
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
            catch
            {
                body = BuildFallbackCard(fi, sizeText, pl);
            }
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
            catch
            {
                body = BuildFallbackCard(fi, sizeText, pl);
            }
        }
        else if (ext == ".txt" || ext == ".md" || ext == ".csv" || ext == ".json" || ext == ".xml" || ext == ".log" || ext == ".ini" || ext == ".cs" || ext == ".py" || ext == ".js" || ext == ".html" || ext == ".css" || ext == ".bat" || ext == ".ps1")
        {
            string snippet;
            try
            {
                snippet = File.ReadAllText(path, Encoding.UTF8);
                if (snippet.Length > 12000) snippet = snippet.Substring(0, 12000) + "\n... (truncated)";
            }
            catch (Exception ex) { snippet = ex.Message; }
            body = new System.Windows.Controls.TextBox
            {
                Text = snippet, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x1C, 0x2E)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(14), FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12.5
            };
        }
        else
        {
            win.Width = 520; win.Height = 250;
            body = BuildFallbackCard(fi, sizeText, pl);
        }

        Grid.SetRow(body, 0);
        root.Children.Add(body);

        // Bottom macOS-style bar with info & quick actions
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x13, 0x1C, 0x2E)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x34, 0x4E)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 8, 14, 8)
        };
        var dock = new DockPanel();
        var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        var btnReveal = new System.Windows.Controls.Button
        {
            Content = pl ? "📂 Pokaż w folderze" : "📂 Reveal in Explorer",
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        btnReveal.Click += (_, _) => { try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\""); } catch { } };
        var btnOpen = new System.Windows.Controls.Button
        {
            Content = pl ? "↗ Otwórz w aplikacji" : "↗ Open with default app",
            Padding = new Thickness(10, 4, 10, 4),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        btnOpen.Click += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); } catch { } };
        btns.Children.Add(btnReveal);
        btns.Children.Add(btnOpen);
        DockPanel.SetDock(btns, Dock.Right);
        dock.Children.Add(btns);

        dock.Children.Add(new TextBlock
        {
            Text = $"{sizeText}{metaExtra}  •  {fi.LastWriteTime:yyyy-MM-dd HH:mm}  •  {(pl ? "Spacja / Esc — zamknij" : "Space / Esc — close")}",
            Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        bar.Child = dock;
        Grid.SetRow(bar, 1);
        root.Children.Add(bar);

        win.Content = root;
        win.ShowDialog();
    }

    private static UIElement BuildFallbackCard(FileInfo fi, string sizeText, bool pl) =>
        new TextBlock
        {
            Text = pl
                ? $"Plik: {fi.Name}\nRozmiar: {sizeText}\nZmodyfikowano: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}\nŚcieżka: {fi.FullName}\n\nKliknij „Otwórz w aplikacji”, aby uruchomić domyślny program."
                : $"File: {fi.Name}\nSize: {sizeText}\nModified: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}\nPath: {fi.FullName}\n\nClick 'Open with default app' to launch externally.",
            Foreground = System.Windows.Media.Brushes.White,
            Margin = new Thickness(22), TextWrapping = TextWrapping.Wrap, FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        };

    // Guided Folder Content Inspector: lists top files, file types breakdown & direct safe actions
    public static string? ShowFolderInspector(Window owner, string path, bool pl)
    {
        if (!Directory.Exists(path))
        {
            ShowQuickPreview(owner, path);
            return null;
        }

        string? action = null;
        int totalFiles = 0;
        long totalBytes = 0;
        var extStats = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var topFiles = new List<(string Rel, long Size, DateTime Mod)>();

        try
        {
            var stack = new Stack<string>();
            stack.Push(path);
            while (stack.Count > 0 && totalFiles < 15000)
            {
                string dir = stack.Pop();
                try
                {
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        try
                        {
                            var fi = new FileInfo(f);
                            totalFiles++;
                            totalBytes += fi.Length;
                            string ext = string.IsNullOrWhiteSpace(fi.Extension) ? "(no ext)" : fi.Extension.ToUpperInvariant();
                            extStats[ext] = (extStats.TryGetValue(ext, out long cur) ? cur : 0) + fi.Length;
                            string rel = f.Substring(path.Length).TrimStart('\\');
                            if (topFiles.Count < 30 || fi.Length > topFiles[topFiles.Count - 1].Size)
                            {
                                topFiles.Add((rel, fi.Length, fi.LastWriteTime));
                                topFiles = topFiles.OrderByDescending(x => x.Size).Take(30).ToList();
                            }
                        }
                        catch { }
                    }
                    foreach (var sub in Directory.GetDirectories(dir)) stack.Push(sub);
                }
                catch { }
            }
        }
        catch { }

        string FmtSize(long b) => b >= 1024L * 1024 * 1024
            ? $"{b / (1024.0 * 1024.0 * 1024.0):0.00} GB"
            : $"{b / (1024.0 * 1024.0):0.0} MB";

        string extSummary = string.Join("  •  ", extStats.OrderByDescending(k => k.Value).Take(6).Select(k => $"{k.Key}: {FmtSize(k.Value)}"));
        if (string.IsNullOrWhiteSpace(extSummary)) extSummary = pl ? "(Pusty folder)" : "(Empty folder)";

        var win = new Window
        {
            Title = (pl ? "Podgląd zawartości — " : "Inspect Folder — ") + Path.GetFileName(path),
            Width = 760, Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A))
        };
        win.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Space || e.Key == System.Windows.Input.Key.Escape)
            {
                e.Handled = true;
                win.Close();
            }
        };

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new TextBlock
        {
            Text = $"{path}",
            FontSize = 13, FontWeight = FontWeights.Bold,
            Foreground = System.Windows.Media.Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        header.Children.Add(new TextBlock
        {
            Text = pl
                ? $"Razem: {totalFiles:N0} plików • {FmtSize(totalBytes)}   |   Typy: {extSummary}"
                : $"Total: {totalFiles:N0} files • {FmtSize(totalBytes)}   |   Types: {extSummary}",
            FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0)
        });
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var sb = new StringBuilder();
        sb.AppendLine(pl ? "NAJWIĘKSZE PLIKI W ŚRODKU (TOP 30):" : "LARGEST FILES INSIDE (TOP 30):");
        sb.AppendLine(new string('-', 76));
        foreach (var f in topFiles)
            sb.AppendLine($"{FmtSize(f.Size),10}  |  {f.Mod:yyyy-MM-dd}  |  {f.Rel}");
        if (topFiles.Count == 0) sb.AppendLine(pl ? "(brak plików)" : "(no files)");

        var box = new System.Windows.Controls.TextBox
        {
            Text = sb.ToString(), IsReadOnly = true,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 11.5,
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)),
            Foreground = System.Windows.Media.Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(10)
        };
        Grid.SetRow(box, 1);
        root.Children.Add(box);

        var btns = new WrapPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        System.Windows.Controls.Button MkBtn(string text, string tag, Color bg)
        {
            var b = new System.Windows.Controls.Button
            {
                Content = text, Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(6, 0, 0, 0),
                Background = new SolidColorBrush(bg), Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand
            };
            b.Click += (_, _) => { action = tag; win.DialogResult = true; };
            return b;
        }
        btns.Children.Add(MkBtn(pl ? "📂 Otwórz folder" : "📂 Open Folder", "open", Color.FromRgb(0x33, 0x41, 0x55)));
        btns.Children.Add(MkBtn(pl ? "🔍 Szukaj w Google" : "🔍 Google", "google", Color.FromRgb(0x33, 0x41, 0x55)));
        btns.Children.Add(MkBtn(pl ? "🛡 Kwarantanna" : "🛡 Quarantine", "quarantine", Color.FromRgb(0xB4, 0x53, 0x09)));
        btns.Children.Add(MkBtn(pl ? "🗑 Przenieś do Kosza" : "🗑 Recycle Bin", "recycle", Color.FromRgb(0x25, 0x63, 0xEB)));
        Grid.SetRow(btns, 2);
        root.Children.Add(btns);

        win.Content = root;
        win.ShowDialog();
        return action;
    }
}
