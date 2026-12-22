using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;
using TidyVault.Models;

namespace TidyVault.Services;

public static class DiskProService
{
    // #3 Auto-clean old installers (>30 days) in Downloads to Recycle Bin
    public static Task<(int Found, int Moved, long FreedBytes)> CleanOldInstallersAsync(string downloadsDir, int olderThanDays = 30)
    {
        return Task.Run(() =>
        {
            int found = 0, moved = 0;
            long freed = 0;
            if (!Directory.Exists(downloadsDir)) return (0, 0, 0L);
            var cutoff = DateTime.Now.AddDays(-olderThanDays);
            var exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".exe", ".msi", ".msix" };

            foreach (var file in Directory.GetFiles(downloadsDir))
            {
                try
                {
                    if (!exts.Contains(Path.GetExtension(file))) continue;
                    var fi = new FileInfo(file);
                    if (fi.LastWriteTime >= cutoff) continue;
                    found++;
                    FileSystem.DeleteFile(file, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                    moved++;
                    freed += fi.Length;
                }
                catch { }
            }
            return (found, moved, freed);
        });
    }

    // #4 Top 20 Heaviest Subfolders (Disk Tree) — fast bounded single-pass accumulator
    public static Task<List<LargeFileItem>> GetTopFoldersAsync(string rootFolder, int topN = 20)
    {
        return Task.Run(() =>
        {
            var results = new List<LargeFileItem>();
            if (!Directory.Exists(rootFolder)) return results;

            var topDirs = Array.Empty<string>();
            try { topDirs = Directory.GetDirectories(rootFolder); } catch { }

            foreach (var sub in topDirs)
            {
                string name = Path.GetFileName(sub);
                if (name.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
                    continue;

                long bytes = 0;
                int count = 0;
                var stack = new Stack<string>();
                stack.Push(sub);
                while (stack.Count > 0)
                {
                    string d = stack.Pop();
                    try
                    {
                        foreach (var f in Directory.GetFiles(d))
                        {
                            try { bytes += new FileInfo(f).Length; count++; } catch { }
                        }
                        foreach (var s in Directory.GetDirectories(d)) stack.Push(s);
                    }
                    catch { }
                }

                results.Add(new LargeFileItem
                {
                    FileName = name,
                    Extension = $"{count:N0} files",
                    SizeBytes = bytes,
                    Modified = Directory.GetLastWriteTime(sub),
                    FullPath = sub
                });
            }

            return results.OrderByDescending(x => x.SizeBytes).Take(topN).ToList();
        });
    }

    // #5 Secure File Shredder (zero + CSPRNG overwrite in constant 64 KB chunks)
    public static Task ShredFileAsync(string path)
    {
        return Task.Run(() =>
        {
            if (!File.Exists(path)) return;
            File.SetAttributes(path, FileAttributes.Normal);
            long len = new FileInfo(path).Length;
            byte[] buf = new byte[65536];

            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None, 65536))
            {
                // Pass 1: random CSPRNG bytes
                using var rng = new RNGCryptoServiceProvider();
                long rem = len;
                while (rem > 0)
                {
                    rng.GetBytes(buf);
                    int chunk = (int)Math.Min(buf.Length, rem);
                    fs.Write(buf, 0, chunk);
                    rem -= chunk;
                }
                fs.Flush(true);

                // Pass 2: zeros
                Array.Clear(buf, 0, buf.Length);
                fs.Position = 0;
                rem = len;
                while (rem > 0)
                {
                    int chunk = (int)Math.Min(buf.Length, rem);
                    fs.Write(buf, 0, chunk);
                    rem -= chunk;
                }
                fs.Flush(true);
            }
            File.Delete(path);
        });
    }

    // #6 Orphaned AppData leftover folders scanner (safe discovery, user chooses)
    public static Task<List<LargeFileItem>> FindOrphanedAppDataAsync(List<InstalledAppItem> installedApps)
    {
        return Task.Run(() =>
        {
            var results = new List<LargeFileItem>();
            var safeAllow = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Microsoft", "Windows", "Packages", "Temp", "Programs", "ConnectedDevicesPlatform",
                "CrashDumps", "D3DSCache", "Publishers", "CEF", "Comms", "Diagnostics", "SquirrelTemp",
                "Google", "Mozilla", "BraveSoftware", "NVIDIA", "AMD", "Intel", "Git", "Code", "TidyVault", "WifiBluetoothRadar", "SystemInspector", "BatteryHealthMonitor"
            };
            var appTokens = installedApps
                .SelectMany(a => (a.Name + " " + a.Publisher).Split(new[] { ' ', '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries))
                .Where(t => t.Length >= 4)
                .Select(t => t.ToLowerInvariant())
                .Distinct()
                .ToList();

            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (!Directory.Exists(roaming)) return results;

            foreach (var dir in Directory.GetDirectories(roaming))
            {
                string name = Path.GetFileName(dir);
                if (safeAllow.Contains(name)) continue;
                string low = name.ToLowerInvariant();
                bool matchesApp = appTokens.Any(t => low.Contains(t) || t.Contains(low));
                if (matchesApp) continue;

                long bytes = 0;
                try
                {
                    foreach (var f in Directory.GetFiles(dir, "*", System.IO.SearchOption.AllDirectories).Take(2000))
                        try { bytes += new FileInfo(f).Length; } catch { }
                }
                catch { }
                if (bytes < 50 * 1024) continue;

                var mod = Directory.GetLastWriteTime(dir);
                double ageDays = (DateTime.Now - mod).TotalDays;
                string tag = ageDays > 365 ? "Stary >1r (bezpieczny?)" : ageDays > 90 ? "Nieaktywny >90d" : "Niedawno używany!";
                results.Add(new LargeFileItem
                {
                    FileName = name,
                    Extension = tag,
                    SizeBytes = bytes,
                    Modified = mod,
                    FullPath = dir
                });
            }
            return results.OrderByDescending(x => x.SizeBytes).Take(30).ToList();
        });
    }

    // #7 Organize Photos by Year / Month (EXIF DateTaken fallback to Modified)
    public static List<OrganizePlanItem> BuildPhotoDatePlan(string folder)
    {
        var plan = new List<OrganizePlanItem>();
        if (!Directory.Exists(folder)) return plan;
        var exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".heic" };

        foreach (var file in Directory.GetFiles(folder))
        {
            if (!exts.Contains(Path.GetExtension(file))) continue;
            try
            {
                var fi = new FileInfo(file);
                DateTime dt = fi.LastWriteTime;
                if (Path.GetExtension(file).Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                    Path.GetExtension(file).Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using var img = Image.FromFile(file);
                        if (img.PropertyIdList.Contains(0x9003))
                        {
                            string raw = Encoding.ASCII.GetString(img.GetPropertyItem(0x9003).Value).TrimEnd('\0');
                            if (raw.Length >= 10 && DateTime.TryParseExact(raw.Substring(0, 10), "yyyy:MM:dd", null, System.Globalization.DateTimeStyles.None, out var exifDt))
                                dt = exifDt;
                        }
                    }
                    catch { }
                }
                string relFolder = Path.Combine(dt.ToString("yyyy"), dt.ToString("yyyy-MM"));
                string target = Path.Combine(folder, relFolder, fi.Name);
                plan.Add(new OrganizePlanItem
                {
                    IsSelected = true,
                    FileName = fi.Name,
                    Category = relFolder.Replace('\\', '/'),
                    SourcePath = file,
                    TargetPath = target,
                    TargetFolderDisplay = relFolder.Replace('\\', '/'),
                    SizeBytes = fi.Length
                });
            }
            catch { }
        }
        return plan.OrderBy(x => x.TargetFolderDisplay).ThenBy(x => x.FileName).ToList();
    }
}
