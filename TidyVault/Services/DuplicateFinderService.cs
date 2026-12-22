using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;
using TidyVault.Models;

namespace TidyVault.Services;

public static class DuplicateFinderService
{
    public static Task<List<DuplicateFileItem>> FindDuplicatesAsync(
        string rootFolder,
        long minSizeBytes = 1024,
        IProgress<(int Pct, string Status)>? progress = null,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var results = new List<DuplicateFileItem>();
            if (!Directory.Exists(rootFolder)) return results;

            progress?.Report((5, $"Collecting files in {Path.GetFileName(rootFolder)}..."));
            var bySize = new Dictionary<long, List<FileInfo>>();
            var stack = new Stack<string>();
            stack.Push(rootFolder);

            while (stack.Count > 0)
            {
                if (ct.IsCancellationRequested) { progress?.Report((0, "Cancelled.")); return results; }
                string dir = stack.Pop();
                try
                {
                    foreach (var file in Directory.GetFiles(dir))
                    {
                        try
                        {
                            var fi = new FileInfo(file);
                            if (fi.Length < minSizeBytes) continue;
                            if (!bySize.TryGetValue(fi.Length, out var list))
                            {
                                list = new List<FileInfo>();
                                bySize[fi.Length] = list;
                            }
                            list.Add(fi);
                        }
                        catch { }
                    }
                    foreach (var sub in Directory.GetDirectories(dir))
                        stack.Push(sub);
                }
                catch { }
            }

            var candidates = bySize.Values.Where(l => l.Count > 1).SelectMany(l => l).ToList();
            if (candidates.Count == 0)
            {
                progress?.Report((100, "No duplicates found."));
                return results;
            }

            // Stage 2: partial 4 KB hash
            progress?.Report((35, $"Comparing partial hashes for {candidates.Count} candidate(s)..."));
            var byPartial = new Dictionary<string, List<FileInfo>>();
            foreach (var fi in candidates)
            {
                if (ct.IsCancellationRequested) { progress?.Report((0, "Cancelled.")); return results; }
                string ph = ComputePartialHash(fi.FullName, fi.Length);
                if (string.IsNullOrEmpty(ph)) continue;
                string key = $"{fi.Length}:{ph}";
                if (!byPartial.TryGetValue(key, out var list)) { list = new List<FileInfo>(); byPartial[key] = list; }
                list.Add(fi);
            }

            var deepCandidates = byPartial.Values.Where(l => l.Count > 1).SelectMany(l => l).ToList();
            int processed = 0;
            var byFullHash = new Dictionary<string, List<FileInfo>>();

            // Stage 3: full SHA-256 hash
            foreach (var fi in deepCandidates)
            {
                if (ct.IsCancellationRequested) { progress?.Report((0, "Cancelled.")); return results; }
                processed++;
                if (processed % 10 == 0 || processed == deepCandidates.Count)
                    progress?.Report((45 + (processed * 50) / Math.Max(1, deepCandidates.Count), $"SHA-256 verifying {processed}/{deepCandidates.Count}..."));

                string sha = ComputeFullSha256(fi.FullName);
                if (string.IsNullOrEmpty(sha)) continue;
                if (!byFullHash.TryGetValue(sha, out var list)) { list = new List<FileInfo>(); byFullHash[sha] = list; }
                list.Add(fi);
            }

            int groupId = 0;
            foreach (var kv in byFullHash.Where(x => x.Value.Count > 1).OrderByDescending(x => x.Value[0].Length * (x.Value.Count - 1)))
            {
                groupId++;
                var ordered = kv.Value.OrderByDescending(f => f.LastWriteTime).ToList();
                for (int i = 0; i < ordered.Count; i++)
                {
                    var fi = ordered[i];
                    results.Add(new DuplicateFileItem
                    {
                        GroupId = groupId,
                        GroupHash = kv.Key.Substring(0, 10),
                        FileName = fi.Name,
                        FolderPath = fi.DirectoryName ?? "",
                        FullPath = fi.FullName,
                        SizeBytes = fi.Length,
                        Modified = fi.LastWriteTime,
                        IsOriginal = i == 0,
                        IsSelected = i > 0 // Keep newest automatically!
                    });
                }
            }

            int dupCount = results.Count(r => !r.IsOriginal);
            long wasted = results.Where(r => !r.IsOriginal).Sum(r => r.SizeBytes);
            progress?.Report((100, $"Found {dupCount} duplicate file(s) wasting {wasted / (1024.0 * 1024.0):0.0} MB."));
            return results;
        });
    }

    public static (int Deleted, int Failed, long FreedBytes) MoveToRecycleBin(List<DuplicateFileItem> items)
    {
        int deleted = 0, failed = 0;
        long freed = 0;
        foreach (var item in items.Where(i => i.IsSelected))
        {
            try
            {
                if (!File.Exists(item.FullPath)) continue;
                FileSystem.DeleteFile(item.FullPath, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                freed += item.SizeBytes;
                deleted++;
            }
            catch { failed++; }
        }
        return (deleted, failed, freed);
    }

    private static string ComputePartialHash(string path, long size)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            byte[] buf = new byte[Math.Min(4096, size)];
            int read = fs.Read(buf, 0, buf.Length);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(buf, 0, read)).Replace("-", "");
        }
        catch { return string.Empty; }
    }

    private static string ComputeFullSha256(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
        }
        catch { return string.Empty; }
    }
}
