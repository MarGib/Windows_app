using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using NovaCommander.Models;

namespace NovaCommander.Services;

public static class RemoteClientService
{
    private static string SitesPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NovaCommander", "sites.ini");

    public static List<RemoteSite> LoadSites()
    {
        var list = new List<RemoteSite>();
        try
        {
            if (!File.Exists(SitesPath)) return list;
            foreach (var raw in File.ReadAllLines(SitesPath, Encoding.UTF8))
            {
                var p = raw.Split('|');
                if (p.Length < 6) continue;
                int.TryParse(p[3], out int port);
                list.Add(new RemoteSite
                {
                    Name = p[0],
                    Protocol = p[1],
                    Host = p[2],
                    Port = port > 0 ? port : (p[1] == "SFTP" ? 22 : 21),
                    Username = p[4],
                    RemotePath = string.IsNullOrWhiteSpace(p[5]) ? "/" : p[5],
                    PassiveMode = p.Length < 7 || p[6] != "0"
                });
            }
        }
        catch { }
        return list;
    }

    public static void SaveSites(List<RemoteSite> sites)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SitesPath)!);
            var lines = sites.Select(s =>
                $"{s.Name.Replace("|", "_")}|{s.Protocol}|{s.Host.Replace("|", "")}|{s.Port}|{s.Username.Replace("|", "")}|{s.RemotePath.Replace("|", "")}|{(s.PassiveMode ? "1" : "0")}");
            File.WriteAllLines(SitesPath, lines, Encoding.UTF8);
        }
        catch { }
    }

    public static Task<List<FileEntryItem>> ListFtpAsync(RemoteSite site, string remotePath, string? password)
    {
        return Task.Run(() =>
        {
            var results = new List<FileEntryItem>();
            string cleanPath = string.IsNullOrWhiteSpace(remotePath) ? "/" : remotePath.Trim();
            if (!cleanPath.StartsWith("/")) cleanPath = "/" + cleanPath;

            if (cleanPath != "/")
            {
                string trimmed = cleanPath.TrimEnd('/');
                int idx = trimmed.LastIndexOf('/');
                string parent = idx <= 0 ? "/" : trimmed.Substring(0, idx);
                results.Add(new FileEntryItem { Name = "..", FullPath = parent, IsDirectory = true, IsParentEntry = true, IsRemote = true });
            }

            string uri = $"ftp://{site.Host}:{site.Port}{cleanPath}";
            var req = (FtpWebRequest)WebRequest.Create(uri);
            req.Method = WebRequestMethods.Ftp.ListDirectoryDetails;
            req.Credentials = new NetworkCredential(site.Username, password ?? "");
            req.UsePassive = site.PassiveMode;
            req.EnableSsl = site.Protocol.Equals("FTPS", StringComparison.OrdinalIgnoreCase);
            req.Timeout = 10000;

            using var resp = (FtpWebResponse)req.GetResponse();
            using var reader = new StreamReader(resp.GetResponseStream()!);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var entry = ParseFtpListLine(line, cleanPath);
                if (entry != null) results.Add(entry);
            }
            return results.OrderByDescending(x => x.IsParentEntry).ThenByDescending(x => x.IsDirectory).ThenBy(x => x.Name).ToList();
        });
    }

    private static FileEntryItem? ParseFtpListLine(string line, string parentPath)
    {
        // UNIX style: drwxr-xr-x 2 user group 4096 Dec 12 10:00 folder
        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 4) return null;

        bool isDir;
        string name;
        long size = 0;

        if (parts[0].Length >= 10 && (parts[0][0] == 'd' || parts[0][0] == '-' || parts[0][0] == 'l'))
        {
            isDir = parts[0][0] == 'd';
            long.TryParse(parts[4], out size);
            name = parts.Length >= 9 ? string.Join(" ", parts.Skip(8)) : parts[parts.Length - 1];
        }
        else if (parts.Length >= 4 && (parts[2] == "<DIR>" || long.TryParse(parts[2], out size)))
        {
            isDir = parts[2] == "<DIR>";
            name = string.Join(" ", parts.Skip(3));
        }
        else return null;

        if (name == "." || name == "..") return null;
        string full = parentPath.TrimEnd('/') + "/" + name;
        return new FileEntryItem
        {
            Name = name,
            FullPath = full,
            Extension = isDir ? "" : Path.GetExtension(name).TrimStart('.').ToUpperInvariant(),
            IsDirectory = isDir,
            IsRemote = true,
            SizeBytes = size,
            AttributesText = isDir ? "DIR" : "FTP"
        };
    }

    public static Task DownloadFtpFileAsync(RemoteSite site, string remoteFile, string localDest, string? password)
    {
        return Task.Run(() =>
        {
            var req = (FtpWebRequest)WebRequest.Create($"ftp://{site.Host}:{site.Port}{remoteFile}");
            req.Method = WebRequestMethods.Ftp.DownloadFile;
            req.Credentials = new NetworkCredential(site.Username, password ?? "");
            req.UsePassive = site.PassiveMode;
            req.EnableSsl = site.Protocol.Equals("FTPS", StringComparison.OrdinalIgnoreCase);
            using var resp = (FtpWebResponse)req.GetResponse();
            using var inStream = resp.GetResponseStream()!;
            using var outStream = File.Create(localDest);
            inStream.CopyTo(outStream);
        });
    }

    public static Task UploadFtpFileAsync(RemoteSite site, string localFile, string remoteFolder, string? password)
    {
        return Task.Run(() =>
        {
            string remotePath = remoteFolder.TrimEnd('/') + "/" + Path.GetFileName(localFile);
            var req = (FtpWebRequest)WebRequest.Create($"ftp://{site.Host}:{site.Port}{remotePath}");
            req.Method = WebRequestMethods.Ftp.UploadFile;
            req.Credentials = new NetworkCredential(site.Username, password ?? "");
            req.UsePassive = site.PassiveMode;
            req.EnableSsl = site.Protocol.Equals("FTPS", StringComparison.OrdinalIgnoreCase);
            using var inStream = File.OpenRead(localFile);
            using var outStream = req.GetRequestStream();
            inStream.CopyTo(outStream);
        });
    }

    public static bool LaunchBuiltInSftp(RemoteSite site)
    {
        try
        {
            string sftpExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "OpenSSH", "sftp.exe");
            if (!File.Exists(sftpExe)) sftpExe = "sftp.exe";
            string args = $"-P {site.Port} {site.Username}@{site.Host}:{site.RemotePath}";
            Process.Start(new ProcessStartInfo("cmd.exe", $"/k \"{sftpExe}\" {args}") { UseShellExecute = true });
            return true;
        }
        catch { return false; }
    }
}
