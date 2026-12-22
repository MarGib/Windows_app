using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TidyVault.Models;

namespace TidyVault.Services;

public static class SmartOrganizerService
{
    public static string UndoLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TidyVault", "tidy_undo.csv");

    private static readonly Dictionary<string, string> CategoryByExt = new(StringComparer.OrdinalIgnoreCase)
    {
        // Documents
        [".pdf"] = "Documents/PDF", [".doc"] = "Documents/Word", [".docx"] = "Documents/Word",
        [".odt"] = "Documents/Word", [".rtf"] = "Documents/Word", [".txt"] = "Documents/Text",
        [".md"] = "Documents/Text", [".xls"] = "Documents/Spreadsheets", [".xlsx"] = "Documents/Spreadsheets",
        [".csv"] = "Documents/Spreadsheets", [".ppt"] = "Documents/Presentations", [".pptx"] = "Documents/Presentations",
        // Images
        [".jpg"] = "Images", [".jpeg"] = "Images", [".png"] = "Images", [".webp"] = "Images",
        [".gif"] = "Images", [".bmp"] = "Images", [".svg"] = "Images", [".heic"] = "Images", [".ico"] = "Images",
        // Audio
        [".mp3"] = "Audio", [".wav"] = "Audio", [".flac"] = "Audio", [".m4a"] = "Audio", [".ogg"] = "Audio",
        // Video
        [".mp4"] = "Video", [".mkv"] = "Video", [".avi"] = "Video", [".mov"] = "Video", [".webm"] = "Video",
        // Archives
        [".zip"] = "Archives", [".rar"] = "Archives", [".7z"] = "Archives", [".tar"] = "Archives", [".gz"] = "Archives",
        // Installers
        [".exe"] = "Installers", [".msi"] = "Installers", [".msix"] = "Installers", [".iso"] = "Installers",
        // Code & Data
        [".json"] = "Code_Data", [".xml"] = "Code_Data", [".html"] = "Code_Data", [".css"] = "Code_Data",
        [".js"] = "Code_Data", [".py"] = "Code_Data", [".cs"] = "Code_Data", [".sql"] = "Code_Data"
    };

    private static readonly Regex GenericNameRegex = new(
        @"^(image|img|photo|pic|scan|document|doc|file|new\s*file|untitled|bez\s*nazwy|pobrane|download|screenshot|zrzut\s*ekranu)[\s_\-\(\)]*\d*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<OrganizePlanItem> BuildOrganizePlan(string folder)
    {
        var plan = new List<OrganizePlanItem>();
        if (!Directory.Exists(folder)) return plan;

        foreach (var file in Directory.GetFiles(folder))
        {
            try
            {
                string name = Path.GetFileName(file);
                string ext = Path.GetExtension(file);
                if (string.IsNullOrWhiteSpace(ext) || ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".ini", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!CategoryByExt.TryGetValue(ext, out string? catFolder))
                    catFolder = "Other";

                string targetDir = Path.Combine(folder, catFolder.Replace('/', Path.DirectorySeparatorChar));
                string targetPath = EnsureUniquePath(Path.Combine(targetDir, name));

                plan.Add(new OrganizePlanItem
                {
                    IsSelected = true,
                    FileName = name,
                    Category = catFolder,
                    SourcePath = file,
                    TargetPath = targetPath,
                    TargetFolderDisplay = catFolder,
                    SizeBytes = new FileInfo(file).Length
                });
            }
            catch { }
        }
        return plan.OrderBy(p => p.Category).ThenBy(p => p.FileName).ToList();
    }

    public static int ApplyOrganizePlan(List<OrganizePlanItem> plan)
    {
        int moved = 0;
        var undoLines = new List<string>();
        foreach (var item in plan.Where(p => p.IsSelected))
        {
            try
            {
                if (!File.Exists(item.SourcePath)) continue;
                string targetDir = Path.GetDirectoryName(item.TargetPath)!;
                Directory.CreateDirectory(targetDir);
                string finalTarget = EnsureUniquePath(item.TargetPath);
                File.Move(item.SourcePath, finalTarget);
                undoLines.Add($"\"{item.SourcePath.Replace("\"", "\"\"")}\",\"{finalTarget.Replace("\"", "\"\"")}\"");
                moved++;
            }
            catch { }
        }
        if (undoLines.Count > 0)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(UndoLogPath)!);
                File.WriteAllLines(UndoLogPath, undoLines, Encoding.UTF8);
            }
            catch { }
        }
        return moved;
    }

    public static int UndoLastAction()
    {
        if (!File.Exists(UndoLogPath)) return 0;
        int restored = 0;
        try
        {
            var lines = File.ReadAllLines(UndoLogPath, Encoding.UTF8);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                var cols = ParseSimpleCsv(lines[i]);
                if (cols.Count < 2) continue;
                string orig = cols[0];
                string movedTo = cols[1];
                if (File.Exists(movedTo) && !File.Exists(orig))
                {
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(orig)!);
                        File.Move(movedTo, orig);
                        restored++;
                    }
                    catch { }
                }
            }
            File.Delete(UndoLogPath);
        }
        catch { }
        return restored;
    }

    public static List<SmartRenameItem> BuildSmartRenamePlan(string folder)
    {
        var list = new List<SmartRenameItem>();
        if (!Directory.Exists(folder)) return list;

        foreach (var file in Directory.GetFiles(folder))
        {
            try
            {
                string ext = Path.GetExtension(file);
                string baseName = Path.GetFileNameWithoutExtension(file);
                if (!GenericNameRegex.IsMatch(baseName.Trim()) && baseName.Length > 3 && !Regex.IsMatch(baseName, @"^\d+$"))
                    continue;

                var (suggestedBase, reason) = SuggestNameFromContent(file, ext);
                if (string.IsNullOrWhiteSpace(suggestedBase)) continue;
                suggestedBase = SanitizeFileName(suggestedBase);
                string newName = suggestedBase + ext.ToLowerInvariant();
                if (newName.Equals(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)) continue;

                list.Add(new SmartRenameItem
                {
                    IsSelected = true,
                    OldName = Path.GetFileName(file),
                    SuggestedName = newName,
                    Reason = reason,
                    FullPath = file,
                    DirectoryPath = Path.GetDirectoryName(file)!
                });
            }
            catch { }
        }
        return list;
    }

    public static int ApplySmartRenames(List<SmartRenameItem> items)
    {
        int renamed = 0;
        var undoLines = new List<string>();
        foreach (var item in items.Where(x => x.IsSelected))
        {
            try
            {
                if (!File.Exists(item.FullPath)) continue;
                string target = EnsureUniquePath(Path.Combine(item.DirectoryPath, item.SuggestedName));
                File.Move(item.FullPath, target);
                undoLines.Add($"\"{item.FullPath.Replace("\"", "\"\"")}\",\"{target.Replace("\"", "\"\"")}\"");
                renamed++;
            }
            catch { }
        }
        if (undoLines.Count > 0)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(UndoLogPath)!);
                File.WriteAllLines(UndoLogPath, undoLines, Encoding.UTF8);
            }
            catch { }
        }
        return renamed;
    }

    private static (string Name, string Reason) SuggestNameFromContent(string path, string ext)
    {
        ext = ext.ToLowerInvariant();
        var fi = new FileInfo(path);

        // 1. Plain text / Markdown / HTML
        if (ext == ".txt" || ext == ".md" || ext == ".html" || ext == ".htm" || ext == ".csv")
        {
            try
            {
                string content = File.ReadAllText(path, Encoding.UTF8);
                if (ext == ".html" || ext == ".htm")
                {
                    var m = Regex.Match(content, @"<title[^>]*>([^<]{3,60})</title>", RegexOptions.IgnoreCase);
                    if (m.Success) return (m.Groups[1].Value.Trim(), "HTML <title> tag");
                }
                var firstLine = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim().TrimStart('#', '*', '-', ' '))
                    .FirstOrDefault(l => l.Length >= 4);
                var invoiceMatch = Regex.Match(content, @"\b(faktura|invoice|umowa|contract|paragon|receipt)\b", RegexOptions.IgnoreCase);
                var dateMatch = Regex.Match(content, @"\b(20\d{2}[-/.]\d{2}[-/.]\d{2})\b");
                if (invoiceMatch.Success)
                {
                    string docDate = dateMatch.Success ? dateMatch.Groups[1].Value.Replace('/', '-').Replace('.', '-') : fi.LastWriteTime.ToString("yyyy-MM-dd");
                    return ($"{invoiceMatch.Groups[1].Value}_{docDate}", "Document keyword + date");
                }
                if (!string.IsNullOrWhiteSpace(firstLine))
                {
                    string cut = firstLine.Length > 48 ? firstLine.Substring(0, 48).Trim() : firstLine;
                    return (cut, "First line in file");
                }
            }
            catch { }
        }

        // 2. Office Open XML (.docx / .xlsx / .pptx)
        if (ext == ".docx" || ext == ".xlsx" || ext == ".pptx")
        {
            try
            {
                using var zip = ZipFile.OpenRead(path);
                var coreEntry = zip.GetEntry("docProps/core.xml");
                if (coreEntry != null)
                {
                    using var s = coreEntry.Open();
                    var doc = XDocument.Load(s);
                    var title = doc.Descendants().FirstOrDefault(e => e.Name?.LocalName == "title")?.Value?.Trim();
                    if (!string.IsNullOrWhiteSpace(title) && title.Length >= 3)
                        return (title.Length > 48 ? title.Substring(0, 48) : title, "Office document title");
                }
                if (ext == ".docx")
                {
                    var docEntry = zip.GetEntry("word/document.xml");
                    if (docEntry != null)
                    {
                        using var s = docEntry.Open();
                        var doc = XDocument.Load(s);
                        string text = string.Join(" ", doc.Descendants().Where(e => e.Name?.LocalName == "t").Take(12).Select(e => e.Value)).Trim();
                        if (text.Length >= 4)
                            return (text.Length > 48 ? text.Substring(0, 48).Trim() : text, "First words inside DOCX");
                    }
                }
            }
            catch { }
        }

        // 3. PDF /Title metadata
        if (ext == ".pdf")
        {
            try
            {
                byte[] buf = new byte[Math.Min(65536, fi.Length)];
                using (var fs = File.OpenRead(path)) fs.Read(buf, 0, buf.Length);
                string ascii = Encoding.GetEncoding("ISO-8859-1").GetString(buf);
                var m = Regex.Match(ascii, @"/Title\s*\(([^\\\)]{3,60})\)");
                if (m.Success) return (m.Groups[1].Value.Trim(), "PDF /Title metadata");
            }
            catch { }
        }

        // 4. JPG / PNG EXIF DateTaken + Dimensions
        if (ext == ".jpg" || ext == ".jpeg" || ext == ".png")
        {
            try
            {
                using var img = Image.FromFile(path);
                string dims = $"{img.Width}x{img.Height}";
                if (img.PropertyIdList.Contains(0x9003)) // DateTimeOriginal
                {
                    var prop = img.GetPropertyItem(0x9003);
                    string raw = Encoding.ASCII.GetString(prop.Value).TrimEnd('\0');
                    if (raw.Length >= 10)
                    {
                        string date = raw.Substring(0, 10).Replace(':', '-');
                        return ($"Photo_{date}_{dims}", "EXIF DateTaken + size");
                    }
                }
                return ($"Image_{fi.LastWriteTime:yyyy-MM-dd}_{dims}", "File date + dimensions");
            }
            catch { }
        }

        return ($"{ext.TrimStart('.').ToUpperInvariant()}_{fi.LastWriteTime:yyyy-MM-dd_HHmm}", "Date fallback");
    }

    private static string EnsureUniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path)!;
        string baseName = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        for (int i = 2; i < 999; i++)
        {
            string candidate = Path.Combine(dir, $"{baseName}_{i}{ext}");
            if (!File.Exists(candidate)) return candidate;
        }
        return path;
    }

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = Regex.Replace(name, @"\s+", " ").Trim(' ', '.');
        return string.IsNullOrWhiteSpace(name) ? "Renamed_File" : name;
    }

    private static List<string> ParseSimpleCsv(string line)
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
