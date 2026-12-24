using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;
using NovaCommander.Models;

namespace NovaCommander.Services;

public static class FileSystemService
{
    public static Task<List<FileEntryItem>> ListDirectoryAsync(string path, bool showHidden = false)
        => Task.Run(() => ListDirectory(path, showHidden));

    public static string BuildHoverTooltip(FileEntryItem item, bool pl)
    {
        if (item.IsParentEntry) return pl ? "Wróć do katalogu nadrzędnego (Backspace)" : "Go to parent folder (Backspace)";
        if (item.IsRemote) return $"{item.Name}\n{item.FullPath}\n{item.SizeDisplay}";

        if (item.IsDirectory)
        {
            string counts = "";
            try
            {
                int dirs = Directory.GetDirectories(item.FullPath).Length;
                int files = Directory.GetFiles(item.FullPath).Length;
                counts = pl ? $"\nZawartość: {dirs} folderów, {files} plików" : $"\nContents: {dirs} folders, {files} files";
            }
            catch { }
            return $"[{item.IconGlyph}] {item.Name}{counts}\n{(pl ? "Zmodyfikowano" : "Modified")}: {item.ModifiedDisplay}\n{item.FullPath}\n\n{(pl ? "Enter — otwórz  •  Spacja — podgląd zawartości" : "Enter — open  •  Space — inspect contents")}";
        }
        return $"[{item.IconGlyph}] {item.Name}\n{(pl ? "Rozmiar" : "Size")}: {item.SizeDisplay} ({item.SizeBytes:N0} B)\n{(pl ? "Zmodyfikowano" : "Modified")}: {item.ModifiedDisplay}\n{(pl ? "Atrybuty" : "Attributes")}: {item.AttributesText}\n{item.FullPath}\n\n{(pl ? "Spacja — Quick Look  •  F4 — edytuj" : "Space — Quick Look  •  F4 — edit")}";
    }

    private static readonly ConcurrentDictionary<string, long> DirSizeCache = new(StringComparer.OrdinalIgnoreCase);

    public static void InvalidateFolderSize(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        DirSizeCache.TryRemove(path, out _);
        try
        {
            var parent = Directory.GetParent(path)?.FullName;
            if (parent != null) DirSizeCache.TryRemove(parent, out _);
        }
        catch { }
    }

    public static List<FileEntryItem> ListDirectory(string path, bool showHidden = false)
    {
        var list = new List<FileEntryItem>();
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return list;

        var parent = Directory.GetParent(path);
        if (parent != null)
        {
            list.Add(new FileEntryItem
            {
                Name = "..",
                FullPath = parent.FullName,
                IsDirectory = true,
                IsParentEntry = true
            });
        }

        try
        {
            var tags = ProToolsService.LoadTags();
            var di = new DirectoryInfo(path);
            foreach (var d in di.GetDirectories().OrderBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance))
            {
                if (!showHidden && (d.Attributes & FileAttributes.Hidden) != 0) continue;
                tags.TryGetValue(d.FullName, out string? tag);
                DirSizeCache.TryGetValue(d.FullName, out long cachedSize);
                list.Add(new FileEntryItem
                {
                    Name = d.Name,
                    FullPath = d.FullName,
                    IsDirectory = true,
                    SizeBytes = cachedSize,
                    Modified = d.LastWriteTime,
                    AttributesText = FormatAttrs(d.Attributes),
                    TagColor = tag ?? ""
                });
            }

            long maxFile = 1;
            var files = new List<FileEntryItem>();
            foreach (var f in di.GetFiles().OrderBy(x => x.Name, ProToolsService.NaturalSortComparer.Instance))
            {
                if (!showHidden && (f.Attributes & FileAttributes.Hidden) != 0) continue;
                if (f.Length > maxFile) maxFile = f.Length;
                tags.TryGetValue(f.FullName, out string? tag);
                files.Add(new FileEntryItem
                {
                    Name = f.Name,
                    FullPath = f.FullName,
                    Extension = f.Extension.TrimStart('.').ToUpperInvariant(),
                    IsDirectory = false,
                    SizeBytes = f.Length,
                    Modified = f.LastWriteTime,
                    AttributesText = FormatAttrs(f.Attributes),
                    TagColor = tag ?? ""
                });
            }

            list.AddRange(files);
        }
        catch { }

        long maxAll = Math.Max(1, list.Where(x => !x.IsParentEntry).Select(x => x.SizeBytes).DefaultIfEmpty(1).Max());
        foreach (var it in list)
            if (!it.IsParentEntry && it.SizeBytes > 0)
                it.SizeRatio = Math.Max(2, (it.SizeBytes * 100.0) / maxAll);

        return list;
    }

    private static string FormatAttrs(FileAttributes a)
    {
        string s = "";
        if ((a & FileAttributes.ReadOnly) != 0) s += "R";
        if ((a & FileAttributes.Hidden) != 0) s += "H";
        if ((a & FileAttributes.System) != 0) s += "S";
        if ((a & FileAttributes.Archive) != 0) s += "A";
        return string.IsNullOrEmpty(s) ? "—" : s;
    }

    public static string GetDriveFreeText(string path)
    {
        try
        {
            string root = Path.GetPathRoot(path) ?? "";
            if (string.IsNullOrEmpty(root)) return "";
            var d = new DriveInfo(root);
            if (!d.IsReady) return "";
            return $"{FileEntryItem.FormatBytes(d.AvailableFreeSpace)} / {FileEntryItem.FormatBytes(d.TotalSize)}";
        }
        catch { return ""; }
    }

    public static Task CalculateFolderSizesAsync(
        IEnumerable<FileEntryItem> entries,
        CancellationToken ct = default,
        Action? onBatchUpdated = null,
        bool force = false)
    {
        var dirs = entries.Where(e => e.IsDirectory && !e.IsParentEntry && !e.IsRemote).ToList();
        if (dirs.Count == 0) return Task.CompletedTask;

        return Task.Run(() =>
        {
            long maxBytes = Math.Max(1, entries.Where(x => !x.IsParentEntry).Select(x => x.SizeBytes).DefaultIfEmpty(1).Max());
            bool anyUpdated = false;

            foreach (var d in dirs)
            {
                if (ct.IsCancellationRequested) break;
                if (!force && DirSizeCache.TryGetValue(d.FullPath, out long cached))
                {
                    if (d.SizeBytes != cached) { d.SizeBytes = cached; anyUpdated = true; }
                    if (cached > maxBytes) maxBytes = cached;
                    continue;
                }

                long sum = 0;
                var stack = new Stack<string>();
                stack.Push(d.FullPath);
                while (stack.Count > 0 && !ct.IsCancellationRequested)
                {
                    string cur = stack.Pop();
                    try
                    {
                        var di = new DirectoryInfo(cur);
                        foreach (var fi in di.EnumerateFiles())
                            sum += fi.Length;
                        foreach (var sub in di.EnumerateDirectories())
                            stack.Push(sub.FullName);
                    }
                    catch { }
                }

                if (ct.IsCancellationRequested) break;
                DirSizeCache[d.FullPath] = sum;
                d.SizeBytes = sum;
                if (sum > maxBytes) maxBytes = sum;
                anyUpdated = true;
                onBatchUpdated?.Invoke();
            }

            if (anyUpdated && !ct.IsCancellationRequested)
            {
                foreach (var it in entries)
                    if (!it.IsParentEntry && it.SizeBytes > 0)
                        it.SizeRatio = Math.Max(2, (it.SizeBytes * 100.0) / maxBytes);
                onBatchUpdated?.Invoke();
            }
        }, ct);
    }

    public static (int UniqueLeft, int UniqueRight, int Different) ComparePanels(List<FileEntryItem> left, List<FileEntryItem> right)
    {
        foreach (var it in left) it.CompareTag = "";
        foreach (var it in right) it.CompareTag = "";

        var lMap = left.Where(x => !x.IsParentEntry).ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
        var rMap = right.Where(x => !x.IsParentEntry).ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

        int uL = 0, uR = 0, diff = 0;
        foreach (var kv in lMap)
        {
            if (!rMap.TryGetValue(kv.Key, out var r)) { kv.Value.CompareTag = "unique"; uL++; }
            else if (!kv.Value.IsDirectory && !r.IsDirectory && (kv.Value.SizeBytes != r.SizeBytes || Math.Abs((kv.Value.Modified - r.Modified).TotalSeconds) > 2))
            {
                if (kv.Value.Modified > r.Modified) { kv.Value.CompareTag = "newer"; r.CompareTag = "diff"; }
                else { r.CompareTag = "newer"; kv.Value.CompareTag = "diff"; }
                diff++;
            }
        }
        foreach (var kv in rMap)
        {
            if (!lMap.ContainsKey(kv.Key)) { kv.Value.CompareTag = "unique"; uR++; }
        }
        return (uL, uR, diff);
    }

    public static (int Deleted, int Failed) DeleteItems(IEnumerable<FileEntryItem> items, bool permanent)
    {
        int del = 0, fail = 0;
        foreach (var it in items.Where(i => !i.IsParentEntry && !i.IsRemote))
        {
            try
            {
                if (it.IsDirectory)
                {
                    if (permanent) Directory.Delete(it.FullPath, true);
                    else FileSystem.DeleteDirectory(it.FullPath, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                }
                else
                {
                    if (permanent) File.Delete(it.FullPath);
                    else FileSystem.DeleteFile(it.FullPath, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                }
                del++;
            }
            catch { fail++; }
        }
        return (del, fail);
    }

    public static Task<(string Sha256, string Md5)> ComputeHashesAsync(string path)
    {
        return Task.Run(() =>
        {
            using var fs = File.OpenRead(path);
            using var sha = SHA256.Create();
            string s256 = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
            fs.Position = 0;
            using var md5 = MD5.Create();
            string m5 = BitConverter.ToString(md5.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
            return (s256, m5);
        });
    }

    public static Task PackToZipAsync(IEnumerable<FileEntryItem> items, string destZip)
    {
        var list = items.Where(i => !i.IsParentEntry && !i.IsRemote).ToList();
        return Task.Run(() =>
        {
            if (File.Exists(destZip)) File.Delete(destZip);
            using var zip = ZipFile.Open(destZip, ZipArchiveMode.Create);
            foreach (var it in list)
            {
                if (it.IsDirectory)
                {
                    string baseDir = Path.GetDirectoryName(it.FullPath) ?? it.FullPath;
                    foreach (var f in Directory.GetFiles(it.FullPath, "*", System.IO.SearchOption.AllDirectories))
                    {
                        string entry = f.Substring(baseDir.Length).TrimStart('\\').Replace('\\', '/');
                        zip.CreateEntryFromFile(f, entry, CompressionLevel.Optimal);
                    }
                }
                else
                {
                    zip.CreateEntryFromFile(it.FullPath, it.Name, CompressionLevel.Optimal);
                }
            }
        });
    }

    public static Task UnpackZipAsync(string zipPath, string destDir)
    {
        return Task.Run(() =>
        {
            Directory.CreateDirectory(destDir);
            string fullRoot = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using var zip = ZipFile.OpenRead(zipPath);
            foreach (var entry in zip.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                string outPath = Path.GetFullPath(Path.Combine(destDir, entry.FullName.Replace('/', '\\')));
                // Prevent Zip-Slip path traversal outside destination folder
                if (!outPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    continue;
                Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                entry.ExtractToFile(outPath, overwrite: true);
            }
        });
    }
}
