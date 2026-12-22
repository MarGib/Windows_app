using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using TidyVault.Models;

namespace TidyVault.Services;

public static class CleanerService
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    private const uint SHERB_NOCONFIRMATION = 0x00000001;
    private const uint SHERB_NOPROGRESSUI = 0x00000002;
    private const uint SHERB_NOSOUND = 0x00000004;

    public static List<CleanCategoryItem> BuildDefaultCategories()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        var items = new List<CleanCategoryItem>
        {
            new()
            {
                Id = "user_temp", Category = "Windows", Name = "User Temp Files", RiskLevel = "Safe", IsSelected = true,
                Description = "Temporary files created by user applications (%TEMP%).",
                Paths = new() { Path.GetTempPath() }
            },
            new()
            {
                Id = "win_temp", Category = "Windows", Name = "System Temp Folder", RiskLevel = "Safe", IsSelected = true,
                Description = "Windows temporary folder (C:\\Windows\\Temp).",
                Paths = new() { Path.Combine(win, "Temp") }
            },
            new()
            {
                Id = "thumb_cache", Category = "Windows", Name = "Explorer Thumbnail Cache", RiskLevel = "Safe", IsSelected = true,
                Description = "Rebuilt automatically when browsing image/video folders.",
                Paths = new() { Path.Combine(local, "Microsoft", "Windows", "Explorer") },
                FilePattern = "thumbcache_*.db"
            },
            new()
            {
                Id = "wer_dumps", Category = "Windows", Name = "Crash Dumps & Error Reports", RiskLevel = "Safe", IsSelected = true,
                Description = "Old Windows Error Reporting logs and crash dump files.",
                Paths = new()
                {
                    Path.Combine(local, "CrashDumps"),
                    Path.Combine(local, "Microsoft", "Windows", "WER"),
                    Path.Combine(progData, "Microsoft", "Windows", "WER")
                }
            },
            new()
            {
                Id = "shader_cache", Category = "Windows", Name = "DirectX / GPU Shader Cache", RiskLevel = "Safe", IsSelected = true,
                Description = "Compiled shader cache (safely rebuilt on next app/game launch).",
                Paths = new()
                {
                    Path.Combine(local, "D3DSCache"),
                    Path.Combine(local, "NVIDIA", "DXCache"),
                    Path.Combine(local, "AMD", "DxCache")
                }
            },
            new()
            {
                Id = "wu_cache", Category = "System Update", Name = "Windows Update Download Cache", RiskLevel = "Admin", IsSelected = false,
                Description = "Leftover downloaded Windows Update installers (requires Admin; safe after updates complete).",
                Paths = new() { Path.Combine(win, "SoftwareDistribution", "Download") }
            },
            new()
            {
                Id = "prefetch", Category = "System", Name = "Windows Prefetch Cache", RiskLevel = "Caution", IsSelected = false,
                Description = "Startup acceleration traces. Deleting temporarily slows first app launch; rebuilds automatically.",
                Paths = new() { Path.Combine(win, "Prefetch") }
            },
            new()
            {
                Id = "chrome_cache", Category = "Browsers", Name = "Google Chrome Cache", RiskLevel = "Safe", IsSelected = true,
                Description = "Only web cache (keeps passwords, history, and cookies untouched).",
                Paths = FindBrowserCaches(Path.Combine(local, "Google", "Chrome", "User Data"))
            },
            new()
            {
                Id = "edge_cache", Category = "Browsers", Name = "Microsoft Edge Cache", RiskLevel = "Safe", IsSelected = true,
                Description = "Only web cache (keeps passwords, history, and cookies untouched).",
                Paths = FindBrowserCaches(Path.Combine(local, "Microsoft", "Edge", "User Data"))
            },
            new()
            {
                Id = "brave_cache", Category = "Browsers", Name = "Brave Browser Cache", RiskLevel = "Safe", IsSelected = true,
                Description = "Only web cache (keeps passwords, history, and cookies untouched).",
                Paths = FindBrowserCaches(Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data"))
            },
            new()
            {
                Id = "firefox_cache", Category = "Browsers", Name = "Mozilla Firefox Cache", RiskLevel = "Safe", IsSelected = true,
                Description = "Only Firefox cache2 folder (keeps bookmarks, logins, and tabs).",
                Paths = FindFirefoxCaches(Path.Combine(local, "Mozilla", "Firefox", "Profiles"))
            },
            new()
            {
                Id = "recycle_bin", Category = "Windows", Name = "Recycle Bin", RiskLevel = "Caution", IsSelected = false, IsRecycleBin = true,
                Description = "Permanently deletes files currently inside the Windows Recycle Bin!"
            },
            new()
            {
                Id = "windows_old", Category = "System Update", Name = "Windows.old (Previous Windows)", RiskLevel = "Admin", IsSelected = false,
                Description = "Old Windows installation left after feature upgrade (requires Admin; prevents rollback!).",
                Paths = new() { @"C:\Windows.old" }
            },
            new()
            {
                Id = "dev_npm", Category = "Developer", Name = "npm / pip / NuGet Caches", RiskLevel = "Safe", IsSelected = false,
                Description = "Package manager download caches (re-downloaded automatically if needed).",
                Paths = new()
                {
                    Path.Combine(local, "npm-cache"),
                    Path.Combine(local, "pip", "Cache"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages")
                }
            }
        };

        return items;
    }

    private static List<string> FindBrowserCaches(string userDataRoot)
    {
        var dirs = new List<string>();
        try
        {
            if (!Directory.Exists(userDataRoot)) return dirs;
            foreach (var prof in Directory.GetDirectories(userDataRoot))
            {
                string name = Path.GetFileName(prof);
                if (name == "Default" || name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var sub in new[] { "Cache\\Cache_Data", "Cache", "Code Cache", "GPUCache" })
                    {
                        string p = Path.Combine(prof, sub);
                        if (Directory.Exists(p)) dirs.Add(p);
                    }
                }
            }
        }
        catch { }
        return dirs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string> FindFirefoxCaches(string profilesRoot)
    {
        var dirs = new List<string>();
        try
        {
            if (!Directory.Exists(profilesRoot)) return dirs;
            foreach (var prof in Directory.GetDirectories(profilesRoot))
            {
                string c2 = Path.Combine(prof, "cache2");
                if (Directory.Exists(c2)) dirs.Add(c2);
            }
        }
        catch { }
        return dirs;
    }

    public static Task ScanAsync(List<CleanCategoryItem> categories, IProgress<(int Pct, string Status)>? progress = null, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            int total = Math.Max(1, categories.Count);
            for (int i = 0; i < categories.Count; i++)
            {
                if (ct.IsCancellationRequested) break;
                var cat = categories[i];
                progress?.Report(((i * 100) / total, $"Scanning: {cat.Name}..."));

                if (cat.IsRecycleBin)
                {
                    var rb = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
                    if (SHQueryRecycleBin(null, ref rb) == 0)
                    {
                        cat.TotalBytes = Math.Max(0, rb.i64Size);
                        cat.FileCount = (int)Math.Max(0, Math.Min(int.MaxValue, rb.i64NumItems));
                    }
                    else { cat.TotalBytes = 0; cat.FileCount = 0; }
                    continue;
                }

                long bytes = 0;
                int count = 0;
                foreach (var dir in cat.Paths)
                {
                    if (ct.IsCancellationRequested) break;
                    if (!Directory.Exists(dir)) continue;
                    foreach (var file in EnumerateFilesSafe(dir, cat.FilePattern))
                    {
                        if (ct.IsCancellationRequested) break;
                        try
                        {
                            var fi = new FileInfo(file);
                            bytes += fi.Length;
                            count++;
                        }
                        catch { }
                    }
                }
                cat.TotalBytes = bytes;
                cat.FileCount = count;
            }
            long maxBytes = Math.Max(1, categories.Max(c => c.TotalBytes));
            foreach (var c in categories)
                c.SizeRatio = c.TotalBytes > 0 ? Math.Max(2, (c.TotalBytes * 100.0) / maxBytes) : 0;

            progress?.Report((ct.IsCancellationRequested ? 0 : 100, ct.IsCancellationRequested ? "Cancelled." : "Scan complete."));
        });
    }

    public static Task<(int DeletedFiles, int SkippedFiles, long FreedBytes)> CleanAsync(
        List<CleanCategoryItem> selectedCategories,
        IProgress<(int Pct, string Status)>? progress = null)
    {
        return Task.Run(() =>
        {
            int deleted = 0, skipped = 0;
            long freed = 0;
            int total = Math.Max(1, selectedCategories.Count);

            for (int i = 0; i < selectedCategories.Count; i++)
            {
                var cat = selectedCategories[i];
                progress?.Report(((i * 100) / total, $"Cleaning: {cat.Name}..."));

                if (cat.IsRecycleBin)
                {
                    long prevBytes = cat.TotalBytes;
                    int prevCount = cat.FileCount;
                    try
                    {
                        if (SHEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND) == 0)
                        {
                            freed += prevBytes;
                            deleted += prevCount;
                            cat.TotalBytes = 0;
                            cat.FileCount = 0;
                        }
                    }
                    catch { }
                    continue;
                }

                foreach (var dir in cat.Paths)
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var file in EnumerateFilesSafe(dir, cat.FilePattern))
                    {
                        try
                        {
                            long len = new FileInfo(file).Length;
                            File.Delete(file);
                            freed += len;
                            deleted++;
                        }
                        catch { skipped++; }
                    }
                }
                cat.FileCount = 0;
                cat.TotalBytes = 0;
            }

            progress?.Report((100, $"Cleaned {deleted} file(s), freed {freed / (1024.0 * 1024.0):0.0} MB."));
            return (deleted, skipped, freed);
        });
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root, string pattern)
    {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string dir = stack.Pop();
            string[] files = Array.Empty<string>();
            try { files = Directory.GetFiles(dir, pattern); } catch { }
            foreach (var f in files) yield return f;

            string[] subDirs = Array.Empty<string>();
            try { subDirs = Directory.GetDirectories(dir); } catch { }
            foreach (var s in subDirs) stack.Push(s);
        }
    }
}
