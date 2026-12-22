using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TidyVault.Models;

namespace TidyVault.Services;

public static class SimilarPhotosService
{
    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".webp"
    };

    public static Task<List<DuplicateFileItem>> FindSimilarPhotosAsync(
        string rootFolder,
        int maxHammingDistance = 6,
        IProgress<(int Pct, string Status)>? progress = null)
    {
        return Task.Run(() =>
        {
            var results = new List<DuplicateFileItem>();
            if (!Directory.Exists(rootFolder)) return results;

            var files = new List<string>();
            var stack = new Stack<string>();
            stack.Push(rootFolder);
            while (stack.Count > 0)
            {
                string dir = stack.Pop();
                try
                {
                    foreach (var f in Directory.GetFiles(dir))
                        if (ImageExts.Contains(Path.GetExtension(f))) files.Add(f);
                    foreach (var s in Directory.GetDirectories(dir)) stack.Push(s);
                }
                catch { }
            }

            if (files.Count == 0) { progress?.Report((100, "No images found.")); return results; }

            var hashed = new List<(string Path, ulong Hash, FileInfo Info)>();
            for (int i = 0; i < files.Count; i++)
            {
                if (i % 10 == 0 || i == files.Count - 1)
                    progress?.Report(((i * 80) / Math.Max(1, files.Count), $"Analyzing photo {i + 1}/{files.Count} (dHash)..."));
                try
                {
                    var h = ComputeDHash(files[i]);
                    if (h.HasValue) hashed.Add((files[i], h.Value, new FileInfo(files[i])));
                }
                catch { }
            }

            var visited = new bool[hashed.Count];
            int groupId = 0;
            for (int i = 0; i < hashed.Count; i++)
            {
                if (visited[i]) continue;
                var cluster = new List<int> { i };
                for (int j = i + 1; j < hashed.Count; j++)
                {
                    if (visited[j]) continue;
                    if (HammingDistance(hashed[i].Hash, hashed[j].Hash) <= maxHammingDistance)
                        cluster.Add(j);
                }
                if (cluster.Count < 2) continue;
                groupId++;
                foreach (var idx in cluster) visited[idx] = true;

                var ordered = cluster.Select(idx => hashed[idx]).OrderByDescending(x => x.Info.Length).ToList();
                for (int k = 0; k < ordered.Count; k++)
                {
                    var fi = ordered[k].Info;
                    results.Add(new DuplicateFileItem
                    {
                        GroupId = groupId,
                        GroupHash = $"dHash-{groupId}",
                        FileName = fi.Name,
                        FolderPath = fi.DirectoryName ?? "",
                        FullPath = fi.FullName,
                        SizeBytes = fi.Length,
                        Modified = fi.LastWriteTime,
                        IsOriginal = k == 0,
                        IsSelected = k > 0 // Keep largest/highest-quality photo
                    });
                }
            }

            progress?.Report((100, $"Found {groupId} similar photo group(s) ({results.Count(r => !r.IsOriginal)} extra copy/ies)."));
            return results;
        });
    }

    private static ulong? ComputeDHash(string path)
    {
        try
        {
            using var src = Image.FromFile(path);
            using var small = new Bitmap(9, 8);
            using (var g = Graphics.FromImage(small))
                g.DrawImage(src, 0, 0, 9, 8);

            ulong hash = 0;
            int bit = 0;
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    var c1 = small.GetPixel(x, y);
                    var c2 = small.GetPixel(x + 1, y);
                    int l1 = c1.R * 30 + c1.G * 59 + c1.B * 11;
                    int l2 = c2.R * 30 + c2.G * 59 + c2.B * 11;
                    if (l1 > l2) hash |= (1UL << bit);
                    bit++;
                }
            }
            return hash;
        }
        catch { return null; }
    }

    private static int HammingDistance(ulong a, ulong b)
    {
        ulong x = a ^ b;
        int count = 0;
        while (x != 0) { x &= x - 1; count++; }
        return count;
    }
}
