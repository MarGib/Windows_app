using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TidyVault.Models;

namespace TidyVault.Services;

public static class BackupVaultService
{
    public static List<BackupFolderOption> GetDefaultFolders()
    {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var list = new List<BackupFolderOption>
        {
            new() { Name = "Desktop", SourcePath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), IsSelected = true },
            new() { Name = "Documents", SourcePath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), IsSelected = true },
            new() { Name = "Pictures", SourcePath = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), IsSelected = true },
            new() { Name = "Downloads", SourcePath = Path.Combine(user, "Downloads"), IsSelected = false },
            new() { Name = "Music", SourcePath = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), IsSelected = false },
            new() { Name = "Videos", SourcePath = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), IsSelected = false }
        };
        foreach (var (name, path) in MigrationAndSpaceService.DiscoverAppConfigs())
        {
            list.Add(new BackupFolderOption { Name = $"Config: {name}", SourcePath = path, IsSelected = false });
        }
        return list;
    }

    public static string DetectDefaultBackupDestination()
    {
        string? oneDrive = Environment.GetEnvironmentVariable("OneDrive");
        if (!string.IsNullOrWhiteSpace(oneDrive) && Directory.Exists(oneDrive))
            return Path.Combine(oneDrive, "TidyVault_Backups");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "TidyVault_Backups");
    }

    public static Task CalculateSizesAsync(List<BackupFolderOption> options)
    {
        return Task.Run(() =>
        {
            foreach (var opt in options)
            {
                long bytes = 0;
                int count = 0;
                if (Directory.Exists(opt.SourcePath))
                {
                    var stack = new Stack<string>();
                    stack.Push(opt.SourcePath);
                    while (stack.Count > 0)
                    {
                        string dir = stack.Pop();
                        try
                        {
                            foreach (var f in Directory.GetFiles(dir))
                            {
                                try { bytes += new FileInfo(f).Length; count++; } catch { }
                            }
                            foreach (var s in Directory.GetDirectories(dir)) stack.Push(s);
                        }
                        catch { }
                    }
                }
                opt.FileCount = count;
                opt.TotalBytes = bytes;
            }
        });
    }

    public static Task<(int CopiedFiles, int SkippedUnchanged, long CopiedBytes, string BackupPath)> RunBackupAsync(
        List<BackupFolderOption> selected,
        string destinationRoot,
        bool includeBookmarks,
        bool incremental = false,
        IProgress<(int Pct, string Status)>? progress = null,
        IEnumerable<string>? exclusions = null)
    {
        return Task.Run(() =>
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
            string backupDir = incremental
                ? Path.Combine(destinationRoot, "TidyVault_Mirror")
                : Path.Combine(destinationRoot, $"TidyVault_Backup_{stamp}");
            Directory.CreateDirectory(backupDir);

            int copied = 0, skippedUnchanged = 0;
            long copiedBytes = 0;
            var manifest = new StringBuilder();
            manifest.AppendLine("Folder,RelativePath,SizeBytes,Modified");

            int totalFiles = Math.Max(1, selected.Sum(s => s.FileCount));
            int processed = 0;

            foreach (var opt in selected)
            {
                if (!Directory.Exists(opt.SourcePath) && !File.Exists(opt.SourcePath)) continue;
                string safeFolderName = opt.Name.Replace(":", "").Replace("/", "_").Replace("\\", "_").Trim();
                string targetFolder = Path.Combine(backupDir, safeFolderName);

                if (File.Exists(opt.SourcePath))
                {
                    try
                    {
                        Directory.CreateDirectory(targetFolder);
                        string dest = Path.Combine(targetFolder, Path.GetFileName(opt.SourcePath));
                        var fi = new FileInfo(opt.SourcePath);
                        if (!incremental || !IsSameFile(fi, dest))
                        {
                            File.Copy(opt.SourcePath, dest, overwrite: true);
                            copied++; copiedBytes += fi.Length;
                        }
                        else skippedUnchanged++;
                    }
                    catch { }
                    continue;
                }

                var stack = new Stack<string>();
                stack.Push(opt.SourcePath);

                while (stack.Count > 0)
                {
                    string dir = stack.Pop();
                    string[] files = Array.Empty<string>();
                    try { files = Directory.GetFiles(dir); } catch { }
                    foreach (var file in files)
                    {
                        processed++;
                        if (VaultProService.ShouldExclude(file, exclusions)) { skippedUnchanged++; continue; }
                        try
                        {
                            string rel = file.Substring(opt.SourcePath.Length).TrimStart('\\', '/');
                            string destFile = Path.Combine(targetFolder, rel);
                            var fi = new FileInfo(file);
                            if (incremental && IsSameFile(fi, destFile))
                            {
                                skippedUnchanged++;
                            }
                            else
                            {
                                Directory.CreateDirectory(Path.GetDirectoryName(destFile)!);
                                File.Copy(file, destFile, overwrite: true);
                                copied++;
                                copiedBytes += fi.Length;
                            }
                            manifest.AppendLine($"\"{safeFolderName}\",\"{rel.Replace("\"", "\"\"")}\",{fi.Length},{fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}");
                        }
                        catch { }

                        if (processed % 15 == 0 || processed == totalFiles)
                            progress?.Report((Math.Min(98, (processed * 100) / totalFiles), $"Backup ({copied} new, {skippedUnchanged} unchanged): {Path.GetFileName(file)}"));
                    }

                    string[] subs = Array.Empty<string>();
                    try { subs = Directory.GetDirectories(dir); } catch { }
                    foreach (var s in subs)
                        if (!VaultProService.ShouldExclude(s, exclusions)) stack.Push(s);
                }
            }

            if (includeBookmarks)
            {
                string bmDir = Path.Combine(backupDir, "Browser_Bookmarks");
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                var candidates = new[]
                {
                    ("Chrome_Bookmarks.json", Path.Combine(local, "Google", "Chrome", "User Data", "Default", "Bookmarks")),
                    ("Edge_Bookmarks.json", Path.Combine(local, "Microsoft", "Edge", "User Data", "Default", "Bookmarks")),
                    ("Brave_Bookmarks.json", Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data", "Default", "Bookmarks"))
                };
                foreach (var (name, src) in candidates)
                {
                    if (File.Exists(src))
                    {
                        try
                        {
                            Directory.CreateDirectory(bmDir);
                            File.Copy(src, Path.Combine(bmDir, name), overwrite: true);
                            copied++;
                        }
                        catch { }
                    }
                }
            }

            File.WriteAllText(Path.Combine(backupDir, "manifest.csv"), manifest.ToString(), Encoding.UTF8);
            progress?.Report((100, $"Done: {copied} copied ({copiedBytes / (1024.0 * 1024.0):0.0} MB), {skippedUnchanged} unchanged skipped."));
            return (copied, skippedUnchanged, copiedBytes, backupDir);
        });
    }

    public static Task<string> CreateZipFromFolderAsync(string sourceDir, string zipPath)
    {
        return Task.Run(() =>
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);
            System.IO.Compression.ZipFile.CreateFromDirectory(sourceDir, zipPath, System.IO.Compression.CompressionLevel.Optimal, includeBaseDirectory: false);
            return zipPath;
        });
    }

    private static bool IsSameFile(FileInfo src, string destPath)
    {
        if (!File.Exists(destPath)) return false;
        var dst = new FileInfo(destPath);
        return dst.Length == src.Length && Math.Abs((dst.LastWriteTimeUtc - src.LastWriteTimeUtc).TotalSeconds) < 2;
    }

    public static Task<(int RestoredFiles, int Skipped)> RestoreBackupAsync(
        string backupDir,
        IProgress<(int Pct, string Status)>? progress = null)
    {
        return Task.Run(() =>
        {
            int restored = 0, skipped = 0;
            string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Desktop"] = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                ["Documents"] = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                ["Pictures"] = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                ["Downloads"] = Path.Combine(user, "Downloads"),
                ["Music"] = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                ["Videos"] = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)
            };

            foreach (var sub in Directory.GetDirectories(backupDir))
            {
                string folderName = Path.GetFileName(sub);
                if (!map.TryGetValue(folderName, out string? targetRoot)) continue;
                var files = Directory.GetFiles(sub, "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    string file = files[i];
                    try
                    {
                        string rel = file.Substring(sub.Length).TrimStart('\\', '/');
                        string dest = Path.Combine(targetRoot, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                        if (!File.Exists(dest))
                        {
                            File.Copy(file, dest, overwrite: false);
                            restored++;
                        }
                        else skipped++;
                    }
                    catch { skipped++; }
                    if (i % 15 == 0)
                        progress?.Report(((i * 100) / Math.Max(1, files.Length), $"Restoring {folderName}: {Path.GetFileName(file)}"));
                }
            }
            progress?.Report((100, $"Restore complete: {restored} restored, {skipped} already existed/skipped."));
            return (restored, skipped);
        });
    }
}
