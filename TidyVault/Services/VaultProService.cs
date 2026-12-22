using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using TidyVault.Models;

namespace TidyVault.Services;

public static class VaultProService
{
    public static readonly string[] DefaultExcludePatterns =
    {
        "node_modules", ".git", "bin", "obj", ".vs", "__pycache__", "*.tmp", "*.bak"
    };

    public static bool ShouldExclude(string path, IEnumerable<string>? exclusions)
    {
        if (exclusions == null) return false;
        string name = Path.GetFileName(path);
        foreach (var raw in exclusions)
        {
            string pat = raw.Trim();
            if (string.IsNullOrEmpty(pat)) continue;
            if (pat.StartsWith("*."))
            {
                if (name.EndsWith(pat.Substring(1), StringComparison.OrdinalIgnoreCase)) return true;
            }
            else if (path.IndexOf(Path.DirectorySeparatorChar + pat + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.Equals(pat, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    // #1 Streaming AES-256 encryption (constant ~64 KB RAM, safe for huge backups)
    public static Task EncryptFileAes256Async(string inputPath, string outputPath, string password)
    {
        return Task.Run(() =>
        {
            byte[] salt = new byte[16];
            byte[] iv = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) { rng.GetBytes(salt); rng.GetBytes(iv); }

            using var kdf = new Rfc2898DeriveBytes(password, salt, 100000, HashAlgorithmName.SHA256);
            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = kdf.GetBytes(32);
            aes.IV = iv;

            using var fsOut = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
            fsOut.Write(Encoding.ASCII.GetBytes("TVENC1"), 0, 6);
            fsOut.Write(salt, 0, salt.Length);
            fsOut.Write(iv, 0, iv.Length);

            using var cs = new CryptoStream(fsOut, aes.CreateEncryptor(), CryptoStreamMode.Write);
            using var fsIn = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
            fsIn.CopyTo(cs, 65536);
            cs.FlushFinalBlock();
        });
    }

    public static Task DecryptFileAes256Async(string inputPath, string outputPath, string password)
    {
        return Task.Run(() =>
        {
            using var fsIn = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
            byte[] magic = new byte[6];
            if (fsIn.Read(magic, 0, 6) != 6 || Encoding.ASCII.GetString(magic) != "TVENC1")
                throw new InvalidDataException("Not a valid TidyVault encrypted backup (.tvenc).");

            byte[] salt = new byte[16];
            byte[] iv = new byte[16];
            if (fsIn.Read(salt, 0, 16) != 16 || fsIn.Read(iv, 0, 16) != 16)
                throw new InvalidDataException("Corrupted encrypted backup header.");

            using var kdf = new Rfc2898DeriveBytes(password, salt, 100000, HashAlgorithmName.SHA256);
            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = kdf.GetBytes(32);
            aes.IV = iv;

            using var cs = new CryptoStream(fsIn, aes.CreateDecryptor(), CryptoStreamMode.Read);
            using var fsOut = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
            cs.CopyTo(fsOut, 65536);
        });
    }

    // #8 Verify backup manifest integrity
    public static Task<(int Verified, int Missing, int SizeMismatch)> VerifyBackupIntegrityAsync(string backupDir)
    {
        return Task.Run(() =>
        {
            int verified = 0, missing = 0, mismatch = 0;
            string manifestPath = Path.Combine(backupDir, "manifest.csv");
            if (!File.Exists(manifestPath)) return (0, 0, 0);

            var lines = File.ReadAllLines(manifestPath, Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                var cols = ParseCsv(lines[i]);
                if (cols.Count < 3) continue;
                string full = Path.Combine(backupDir, cols[0], cols[1]);
                long expectedSize = long.TryParse(cols[2], out var sz) ? sz : -1;
                if (!File.Exists(full)) { missing++; continue; }
                if (expectedSize >= 0 && new FileInfo(full).Length != expectedSize) mismatch++;
                else verified++;
            }
            return (verified, missing, mismatch);
        });
    }

    // #10 Export Migration Checklist HTML report
    public static void ExportMigrationChecklistHtml(string path, List<BackupFolderOption> folders, List<InstalledAppItem> apps, string backupDest)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'><title>TidyVault Migration Checklist</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,sans-serif;background:#0f172a;color:#f8fafc;margin:28px;line-height:1.5}h1,h2{color:#38bdf8}.card{background:#1e293b;padding:14px;border-radius:10px;margin:10px 0}code{background:#0b1120;padding:3px 6px;border-radius:4px;color:#22c55e}table{width:100%;border-collapse:collapse;background:#1e293b;margin:12px 0}th,td{padding:7px 10px;border-bottom:1px solid #334155;text-align:left;font-size:13px}th{background:#0b1120;color:#94a3b8}</style></head><body>");
        sb.AppendLine($"<h1>TidyVault — New PC Migration Checklist</h1><p>Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss} • Backup Location: <code>{WebUtility.HtmlEncode(backupDest)}</code></p>");
        sb.AppendLine("<div class='card'><b>Step 1:</b> Restore user folders using <code>TidyVault.exe → Backup &amp; Restore → Restore Backup</code>.<br/><b>Step 2:</b> Reinstall apps in one command: <code>winget import -i winget_apps.json --accept-package-agreements</code>.</div>");
        sb.AppendLine("<h2>Selected Folders &amp; App Configs</h2><table><tr><th>Folder</th><th>Source Path</th><th>Files</th><th>Size</th></tr>");
        foreach (var f in folders.Where(x => x.IsSelected))
            sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(f.Name)}</td><td>{WebUtility.HtmlEncode(f.SourcePath)}</td><td>{f.FileCount}</td><td>{f.SizeDisplay}</td></tr>");
        sb.AppendLine($"</table><h2>Installed Applications ({apps.Count})</h2><table><tr><th>Application</th><th>Version</th><th>Publisher</th></tr>");
        foreach (var a in apps)
            sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(a.Name)}</td><td>{WebUtility.HtmlEncode(a.Version)}</td><td>{WebUtility.HtmlEncode(a.Publisher)}</td></tr>");
        sb.AppendLine("</table></body></html>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private static List<string> ParseCsv(string line)
    {
        var res = new List<string>();
        var sb = new StringBuilder();
        bool inQ = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"') { if (inQ && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else inQ = !inQ; }
            else if (c == ',' && !inQ) { res.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        res.Add(sb.ToString());
        return res;
    }
}
