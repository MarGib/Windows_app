using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NovaCommander.Models;

namespace NovaCommander.Services;

public static class ProToolsService
{
    private static string TagsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NovaCommander", "tags.ini");

    private static string MacrosPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NovaCommander", "macros.ini");

    // #18 Natural Sort (file2.txt before file10.txt)
    public sealed class NaturalSortComparer : IComparer<string>
    {
        public static readonly NaturalSortComparer Instance = new();
        public int Compare(string? a, string? b)
        {
            if (a == null && b == null) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            int ia = 0, ib = 0;
            while (ia < a.Length && ib < b.Length)
            {
                if (char.IsDigit(a[ia]) && char.IsDigit(b[ib]))
                {
                    long na = 0, nb = 0;
                    while (ia < a.Length && char.IsDigit(a[ia])) { na = na * 10 + (a[ia] - '0'); ia++; }
                    while (ib < b.Length && char.IsDigit(b[ib])) { nb = nb * 10 + (b[ib] - '0'); ib++; }
                    if (na != nb) return na.CompareTo(nb);
                }
                else
                {
                    int cmp = char.ToUpperInvariant(a[ia]).CompareTo(char.ToUpperInvariant(b[ib]));
                    if (cmp != 0) return cmp;
                    ia++; ib++;
                }
            }
            return a.Length.CompareTo(b.Length);
        }
    }

    // #16 User Color Tags (in-memory cached so folder navigation never re-reads disk)
    private static Dictionary<string, string>? _tagsCache;

    public static Dictionary<string, string> LoadTags()
    {
        if (_tagsCache != null) return _tagsCache;
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(TagsPath))
            {
                foreach (var raw in File.ReadAllLines(TagsPath, Encoding.UTF8))
                {
                    int sep = raw.LastIndexOf('|');
                    if (sep > 0) map[raw.Substring(0, sep)] = raw.Substring(sep + 1).Trim();
                }
            }
        }
        catch { }
        _tagsCache = map;
        return map;
    }

    public static void SetTag(string fullPath, string colorName)
    {
        var map = LoadTags();
        if (string.IsNullOrWhiteSpace(colorName)) map.Remove(fullPath);
        else map[fullPath] = colorName;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(TagsPath)!);
            File.WriteAllLines(TagsPath, map.Select(kv => $"{kv.Key}|{kv.Value}"), Encoding.UTF8);
        }
        catch { }
    }

    // #10 Strip Polish diacritics to ASCII
    public static string StripDiacritics(string input)
    {
        var norm = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(norm.Length);
        foreach (char c in norm)
        {
            if (c == 'ł') { sb.Append('l'); continue; }
            if (c == 'Ł') { sb.Append('L'); continue; }
            var cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    // #11 Create & Verify directory .sha256 manifest
    public static async Task<int> CreateSha256ManifestAsync(string folder, string outFile)
    {
        int count = 0;
        var sb = new StringBuilder();
        var files = Directory.GetFiles(folder).OrderBy(x => x, NaturalSortComparer.Instance).ToList();
        foreach (var f in files)
        {
            if (f.Equals(outFile, StringComparison.OrdinalIgnoreCase)) continue;
            var (sha, _) = await FileSystemService.ComputeHashesAsync(f);
            sb.AppendLine($"{sha}  {Path.GetFileName(f)}");
            count++;
        }
        File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8);
        return count;
    }

    public static async Task<(int Ok, int Failed, int Missing)> VerifySha256ManifestAsync(string manifestPath)
    {
        int ok = 0, fail = 0, missing = 0;
        string dir = Path.GetDirectoryName(manifestPath) ?? ".";
        foreach (var raw in File.ReadAllLines(manifestPath, Encoding.UTF8))
        {
            var line = raw.Trim();
            if (line.Length < 66) continue;
            string expected = line.Substring(0, 64).ToLowerInvariant();
            string name = line.Substring(64).Trim().TrimStart('*');
            string full = Path.Combine(dir, name);
            if (!File.Exists(full)) { missing++; continue; }
            var (actual, _) = await FileSystemService.ComputeHashesAsync(full);
            if (actual.Equals(expected, StringComparison.OrdinalIgnoreCase)) ok++;
            else fail++;
        }
        return (ok, fail, missing);
    }

    // #13 Streaming AES-256 Encrypt / Decrypt (.ncenc)
    public static Task EncryptFileAsync(string src, string dst, string password)
    {
        return Task.Run(() =>
        {
            byte[] salt = new byte[16];
            byte[] iv = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) { rng.GetBytes(salt); rng.GetBytes(iv); }
            using var kdf = new Rfc2898DeriveBytes(password, salt, 100_000, HashAlgorithmName.SHA256);
            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Key = kdf.GetBytes(32);
            aes.IV = iv;
            using var outFs = File.Create(dst);
            outFs.Write(salt, 0, salt.Length);
            outFs.Write(iv, 0, iv.Length);
            using var cs = new CryptoStream(outFs, aes.CreateEncryptor(), CryptoStreamMode.Write);
            using var inFs = File.OpenRead(src);
            inFs.CopyTo(cs, 1024 * 256);
        });
    }

    public static Task DecryptFileAsync(string src, string dst, string password)
    {
        return Task.Run(() =>
        {
            using var inFs = File.OpenRead(src);
            byte[] salt = new byte[16];
            byte[] iv = new byte[16];
            if (inFs.Read(salt, 0, 16) != 16 || inFs.Read(iv, 0, 16) != 16)
                throw new InvalidDataException("Invalid .ncenc file.");
            using var kdf = new Rfc2898DeriveBytes(password, salt, 100_000, HashAlgorithmName.SHA256);
            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Key = kdf.GetBytes(32);
            aes.IV = iv;
            using var cs = new CryptoStream(inFs, aes.CreateDecryptor(), CryptoStreamMode.Read);
            using var outFs = File.Create(dst);
            cs.CopyTo(outFs, 1024 * 256);
        });
    }

    // #23 Split & Join Large Files (.001, .002, ...)
    public static Task<int> SplitFileAsync(string src, string outDir, int partSizeMb)
    {
        return Task.Run(() =>
        {
            long chunk = Math.Max(1, partSizeMb) * 1024L * 1024L;
            byte[] buf = new byte[1024 * 256];
            int part = 0;
            string name = Path.GetFileName(src);
            using var inFs = File.OpenRead(src);
            while (inFs.Position < inFs.Length)
            {
                part++;
                string partPath = Path.Combine(outDir, $"{name}.{part:000}");
                long left = chunk;
                using var outFs = File.Create(partPath);
                while (left > 0)
                {
                    int toRead = (int)Math.Min(buf.Length, left);
                    int r = inFs.Read(buf, 0, toRead);
                    if (r <= 0) break;
                    outFs.Write(buf, 0, r);
                    left -= r;
                }
            }
            return part;
        });
    }

    public static Task<int> JoinFilesAsync(string firstPartPath, string outFile)
    {
        return Task.Run(() =>
        {
            string basePath = Regex.Replace(firstPartPath, @"\.\d{3}$", "");
            int parts = 0;
            using var outFs = File.Create(outFile);
            for (int i = 1; ; i++)
            {
                string p = $"{basePath}.{i:000}";
                if (!File.Exists(p)) break;
                using var inFs = File.OpenRead(p);
                inFs.CopyTo(outFs, 1024 * 256);
                parts++;
            }
            return parts;
        });
    }

    // #21 Pattern Selection Matcher (supports *.ext, substring, >10MB, <100KB)
    public static bool MatchesPattern(FileEntryItem item, string pattern)
    {
        if (item.IsParentEntry || string.IsNullOrWhiteSpace(pattern)) return false;
        pattern = pattern.Trim();
        if (pattern.StartsWith(">") || pattern.StartsWith("<"))
        {
            bool gt = pattern.StartsWith(">");
            var m = Regex.Match(pattern.Substring(1).Trim(), @"^(\d+(?:\.\d+)?)\s*(B|KB|MB|GB)?$", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            double val = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            long mult = m.Groups[2].Value.ToUpperInvariant() switch { "KB" => 1024, "MB" => 1024 * 1024, "GB" => 1024L * 1024 * 1024, _ => 1 };
            long threshold = (long)(val * mult);
            return gt ? item.SizeBytes > threshold : item.SizeBytes < threshold;
        }
        string regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return Regex.IsMatch(item.Name, regex, RegexOptions.IgnoreCase);
    }

    // #22 Export File List (CSV / TXT / Markdown)
    public static void ExportFileList(string outPath, IEnumerable<FileEntryItem> items, string format)
    {
        var list = items.Where(i => !i.IsParentEntry).ToList();
        var sb = new StringBuilder();
        if (format == "csv")
        {
            sb.AppendLine("Name,Ext,SizeBytes,Modified,Path");
            foreach (var i in list) sb.AppendLine($"\"{i.Name.Replace("\"", "\"\"")}\",{i.Extension},{i.SizeBytes},{i.ModifiedDisplay},\"{i.FullPath.Replace("\"", "\"\"")}\"");
        }
        else if (format == "md")
        {
            sb.AppendLine("| Name | Ext | Size | Modified |");
            sb.AppendLine("|---|---|---:|---|");
            foreach (var i in list) sb.AppendLine($"| {i.Name} | {i.Extension} | {i.SizeDisplay} | {i.ModifiedDisplay} |");
        }
        else
        {
            foreach (var i in list) sb.AppendLine($"{i.SizeDisplay,10}  {i.ModifiedDisplay,16}  {i.Name}");
        }
        File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
    }

    // #9 Fast Duplicate Finder across two panels (Size -> SHA-256)
    public static Task<List<FileEntryItem>> FindDuplicatesInPanelsAsync(IEnumerable<FileEntryItem> a, IEnumerable<FileEntryItem> b)
    {
        return Task.Run(() =>
        {
            var all = a.Concat(b).Where(x => !x.IsDirectory && !x.IsParentEntry && !x.IsRemote && File.Exists(x.FullPath))
                .GroupBy(x => x.FullPath, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            var dupes = new List<FileEntryItem>();
            foreach (var sizeGrp in all.GroupBy(x => x.SizeBytes).Where(g => g.Count() > 1 && g.Key > 0))
            {
                var byHash = new Dictionary<string, List<FileEntryItem>>();
                foreach (var it in sizeGrp)
                {
                    try
                    {
                        using var fs = File.OpenRead(it.FullPath);
                        using var sha = SHA256.Create();
                        string h = BitConverter.ToString(sha.ComputeHash(fs));
                        if (!byHash.TryGetValue(h, out var l)) { l = new List<FileEntryItem>(); byHash[h] = l; }
                        l.Add(it);
                    }
                    catch { }
                }
                foreach (var kv in byHash.Where(k => k.Value.Count > 1))
                    dupes.AddRange(kv.Value);
            }
            return dupes;
        });
    }

    // #19 Basic EXIF + File Metadata extractor
    public static string ReadMetadata(string path)
    {
        var sb = new StringBuilder();
        var fi = new FileInfo(path);
        sb.AppendLine($"File: {fi.Name}");
        sb.AppendLine($"Size: {FileEntryItem.FormatBytes(fi.Length)} ({fi.Length:N0} bytes)");
        sb.AppendLine($"Created: {fi.CreationTime:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Modified: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Attributes: {fi.Attributes}");
        string ext = fi.Extension.ToLowerInvariant();
        if (ext is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tif" or ".tiff")
        {
            try
            {
                using var img = Image.FromFile(path);
                sb.AppendLine($"\n[IMAGE]");
                sb.AppendLine($"Dimensions: {img.Width} × {img.Height} px");
                sb.AppendLine($"DPI: {img.HorizontalResolution:0} × {img.VerticalResolution:0}");
                foreach (var prop in img.PropertyItems)
                {
                    if (prop.Id == 0x9003 || prop.Id == 0x010F || prop.Id == 0x0110)
                    {
                        string val = Encoding.ASCII.GetString(prop.Value ?? Array.Empty<byte>()).Trim('\0', ' ');
                        string label = prop.Id == 0x9003 ? "EXIF DateTaken" : prop.Id == 0x010F ? "Camera Make" : "Camera Model";
                        sb.AppendLine($"{label}: {val}");
                    }
                }
            }
            catch { }
        }
        return sb.ToString();
    }

    // #15 Custom Macros (Label|Command)
    public static List<(string Label, string Command)> LoadMacros()
    {
        var list = new List<(string, string)>();
        try
        {
            if (!File.Exists(MacrosPath)) return list;
            foreach (var raw in File.ReadAllLines(MacrosPath, Encoding.UTF8))
            {
                int sep = raw.IndexOf('|');
                if (sep > 0) list.Add((raw.Substring(0, sep).Trim(), raw.Substring(sep + 1).Trim()));
            }
        }
        catch { }
        return list;
    }

    public static void SaveMacros(List<(string Label, string Command)> macros)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MacrosPath)!);
            File.WriteAllLines(MacrosPath, macros.Select(m => $"{m.Label}|{m.Command}"), Encoding.UTF8);
        }
        catch { }
    }
}
