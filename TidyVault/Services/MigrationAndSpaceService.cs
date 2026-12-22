using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace TidyVault.Services;

public sealed class InstalledAppItem
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "—";
    public string Publisher { get; set; } = "—";
    public string InstallLocation { get; set; } = string.Empty;
    public string UninstallString { get; set; } = string.Empty;
    public string Scope { get; set; } = "System";
}

public sealed class LargeFileItem
{
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public double SizeRatio { get; set; } // 0..100 for proportional mini bar
    public DateTime Modified { get; set; }
    public string FullPath { get; set; } = string.Empty;
    public string SizeDisplay => SizeBytes >= 1024L * 1024 * 1024
        ? $"{SizeBytes / (1024.0 * 1024.0 * 1024.0):0.00} GB"
        : $"{SizeBytes / (1024.0 * 1024.0):0.0} MB";
    public string ModifiedText => Modified.ToString("yyyy-MM-dd");
    public string BadgeBgHex
    {
        get
        {
            int days = (int)(DateTime.Now - Modified).TotalDays;
            if (days > 365) return "#14382A";
            if (days > 90) return "#3E2D12";
            return "#1E293B";
        }
    }
    public string BadgeFgHex
    {
        get
        {
            int days = (int)(DateTime.Now - Modified).TotalDays;
            if (days > 365) return "#4ADE80";
            if (days > 90) return "#FBBF24";
            return "#94A3B8";
        }
    }
}

public static class MigrationAndSpaceService
{
    private static string StatsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TidyVault", "tidy_stats.ini");

    public static long GetLifetimeFreedBytes()
    {
        try
        {
            if (File.Exists(StatsPath) && long.TryParse(File.ReadAllText(StatsPath).Trim(), out long b))
                return b;
        }
        catch { }
        return 0;
    }

    public static long AddLifetimeFreedBytes(long addedBytes)
    {
        long total = GetLifetimeFreedBytes() + Math.Max(0, addedBytes);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StatsPath)!);
            File.WriteAllText(StatsPath, total.ToString());
        }
        catch { }
        return total;
    }

    // 1. Discover ALL installed Windows applications (Registry Uninstall keys)
    public static Task<List<InstalledAppItem>> GetInstalledAppsAsync()
    {
        return Task.Run(() =>
        {
            var list = new List<InstalledAppItem>();
            var roots = new (RegistryKey Hive, string Path, string Scope)[]
            {
                (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "HKLM x64"),
                (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", "HKLM x86"),
                (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "User")
            };

            foreach (var (hive, path, scope) in roots)
            {
                try
                {
                    using var baseKey = hive.OpenSubKey(path);
                    if (baseKey == null) continue;
                    foreach (var subName in baseKey.GetSubKeyNames())
                    {
                        try
                        {
                            using var sub = baseKey.OpenSubKey(subName);
                            if (sub == null) continue;
                            string name = (sub.GetValue("DisplayName") as string)?.Trim() ?? "";
                            if (string.IsNullOrWhiteSpace(name)) continue;
                            if (sub.GetValue("SystemComponent") is int sc && sc == 1) continue;

                            list.Add(new InstalledAppItem
                            {
                                Name = name,
                                Version = (sub.GetValue("DisplayVersion") as string)?.Trim() ?? "—",
                                Publisher = (sub.GetValue("Publisher") as string)?.Trim() ?? "—",
                                InstallLocation = (sub.GetValue("InstallLocation") as string)?.Trim() ?? "",
                                UninstallString = (sub.GetValue("UninstallString") as string)?.Trim() ?? "",
                                Scope = scope
                            });
                        }
                        catch { }
                    }
                }
                catch { }
            }

            return list
                .GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(a => a.Name)
                .ToList();
        });
    }

    public static void ExportAppsCsv(string path, List<InstalledAppItem> apps)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Name,Version,Publisher,Scope,InstallLocation");
        foreach (var a in apps)
            sb.AppendLine($"\"{a.Name.Replace("\"", "\"\"")}\",\"{a.Version}\",\"{a.Publisher.Replace("\"", "\"\"")}\",\"{a.Scope}\",\"{a.InstallLocation.Replace("\"", "\"\"")}\"");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    public static Task<(bool Ok, string Message)> ExportWingetAsync(string outJsonPath)
    {
        return Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "winget.exe",
                    Arguments = $"export -o \"{outJsonPath}\" --include-versions --accept-source-agreements",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc == null) return (false, "winget.exe not found.");
                proc.WaitForExit(30000);
                return File.Exists(outJsonPath)
                    ? (true, $"Exported winget manifest to {Path.GetFileName(outJsonPath)}.\nRestore on a new PC with: winget import -i \"{Path.GetFileName(outJsonPath)}\"")
                    : (false, "winget export did not create the file.");
            }
            catch (Exception ex) { return (false, ex.Message); }
        });
    }

    public static void LaunchWingetImport(string jsonPath)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/k winget import -i \"{jsonPath}\" --accept-package-agreements --accept-source-agreements",
            UseShellExecute = true
        });
    }

    // 2. Discover common App Configuration paths (%AppData% / %UserProfile%)
    public static List<(string Name, string Path)> DiscoverAppConfigs()
    {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        var candidates = new (string Name, string Path)[]
        {
            ("Git Config (.gitconfig)", Path.Combine(user, ".gitconfig")),
            ("SSH Keys (.ssh)", Path.Combine(user, ".ssh")),
            ("VS Code Settings", Path.Combine(roaming, "Code", "User")),
            ("Windows Terminal", Path.Combine(local, "Packages", "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "LocalState")),
            ("Notepad++ Config", Path.Combine(roaming, "Notepad++")),
            ("FileZilla Sites", Path.Combine(roaming, "FileZilla")),
            ("Total Commander", Path.Combine(roaming, "GHISLER")),
            ("Mozilla Firefox Profiles", Path.Combine(roaming, "Mozilla", "Firefox", "Profiles")),
            ("Thunderbird Profiles", Path.Combine(roaming, "Thunderbird", "Profiles"))
        };
        return candidates.Where(c => File.Exists(c.Path) || Directory.Exists(c.Path)).ToList();
    }

    // 3. Top 50 Largest Files Finder (Space Hog Analyzer)
    public static Task<List<LargeFileItem>> FindLargestFilesAsync(
        string rootFolder,
        int topN = 50,
        IProgress<(int Pct, string Status)>? progress = null,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var top = new List<LargeFileItem>();
            if (!Directory.Exists(rootFolder)) return top;
            var stack = new Stack<string>();
            stack.Push(rootFolder);
            int scanned = 0;

            while (stack.Count > 0)
            {
                if (ct.IsCancellationRequested) break;
                string dir = stack.Pop();
                try
                {
                    foreach (var file in Directory.GetFiles(dir))
                    {
                        if (ct.IsCancellationRequested) break;
                        scanned++;
                        if (scanned % 250 == 0)
                            progress?.Report((Math.Min(95, (scanned / 200) % 90 + 5), $"Scanned {scanned:N0} files..."));
                        try
                        {
                            var fi = new FileInfo(file);
                            if (fi.Length < 1024 * 1024) continue; // >= 1 MB
                            if (top.Count < topN || fi.Length > top[top.Count - 1].SizeBytes)
                            {
                                top.Add(new LargeFileItem
                                {
                                    FileName = fi.Name,
                                    Extension = fi.Extension.ToUpperInvariant(),
                                    SizeBytes = fi.Length,
                                    Modified = fi.LastWriteTime,
                                    FullPath = fi.FullName
                                });
                                top = top.OrderByDescending(x => x.SizeBytes).Take(topN).ToList();
                            }
                        }
                        catch { }
                    }
                    foreach (var sub in Directory.GetDirectories(dir))
                    {
                        string name = Path.GetFileName(sub);
                        if (name.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
                            continue;
                        stack.Push(sub);
                    }
                }
                catch { }
            }
            long maxBytes = top.Count > 0 ? Math.Max(1, top.Max(x => x.SizeBytes)) : 1;
            foreach (var it in top) it.SizeRatio = (it.SizeBytes * 100.0) / maxBytes;
            progress?.Report((ct.IsCancellationRequested ? 0 : 100, ct.IsCancellationRequested ? "Cancelled." : $"Found top {top.Count} largest file(s) out of {scanned:N0} scanned."));
            return top;
        });
    }

    // 4. Remove empty folders cleanly inside a target root
    public static Task<int> CleanEmptyFoldersAsync(string rootFolder)
    {
        return Task.Run(() =>
        {
            if (!Directory.Exists(rootFolder)) return 0;
            int removed = 0;
            try
            {
                var dirs = Directory.GetDirectories(rootFolder, "*", SearchOption.AllDirectories)
                    .OrderByDescending(d => d.Length).ToList();
                foreach (var d in dirs)
                {
                    try
                    {
                        if (Directory.GetFileSystemEntries(d).Length == 0)
                        {
                            Directory.Delete(d, false);
                            removed++;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return removed;
        });
    }
}
