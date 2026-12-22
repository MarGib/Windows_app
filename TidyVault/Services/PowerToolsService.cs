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

    // #6 Quick Preview Window (Image or text snippet)
    public static void ShowQuickPreview(Window owner, string path)
    {
        if (!File.Exists(path)) return;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        var win = new Window
        {
            Title = $"Preview — {Path.GetFileName(path)}",
            Width = 640, Height = 460,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A))
        };

        if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".bmp" || ext == ".gif")
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            win.Content = new System.Windows.Controls.Image { Source = bmp, Stretch = Stretch.Uniform, Margin = new Thickness(12) };
        }
        else if (ext == ".txt" || ext == ".md" || ext == ".csv" || ext == ".json" || ext == ".xml" || ext == ".log")
        {
            string snippet = File.ReadAllText(path, Encoding.UTF8);
            if (snippet.Length > 4000) snippet = snippet.Substring(0, 4000) + "\n... (truncated)";
            win.Content = new System.Windows.Controls.TextBox
            {
                Text = snippet, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)),
                Foreground = System.Windows.Media.Brushes.White,
                Padding = new Thickness(12), FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12
            };
        }
        else
        {
            var fi = new FileInfo(path);
            win.Width = 420; win.Height = 200;
            win.Content = new TextBlock
            {
                Text = $"File: {fi.Name}\nSize: {fi.Length / 1024.0:0.0} KB\nModified: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}\nPath: {fi.FullName}",
                Foreground = System.Windows.Media.Brushes.White, Margin = new Thickness(18), TextWrapping = TextWrapping.Wrap, FontSize = 13
            };
        }
        win.ShowDialog();
    }
}
