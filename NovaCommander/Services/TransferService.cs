using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NovaCommander.Models;

namespace NovaCommander.Services;

public static class TransferService
{
    public static ObservableCollection<TransferJob> Jobs { get; } = new();
    public static int BufferSizeKb { get; set; } = 256;
    public static double SpeedLimitMbps { get; set; } = 0; // 0 = unlimited

    public static Task RunLocalCopyOrMoveAsync(
        List<FileEntryItem> items,
        string destFolder,
        bool isMove,
        Action<TransferJob> onJobAdded,
        Action onCompleted)
    {
        var valid = items.Where(i => !i.IsParentEntry && !i.IsRemote).ToList();
        if (valid.Count == 0 || !Directory.Exists(destFolder)) return Task.CompletedTask;

        var job = new TransferJob
        {
            Operation = isMove ? "Move" : "Copy",
            Title = $"{(isMove ? "Move" : "Copy")} {valid.Count} item(s) → {Path.GetFileName(destFolder.TrimEnd('\\'))}"
        };
        onJobAdded(job);

        return Task.Run(() =>
        {
            var filePairs = new List<(string Src, string Dst, long Size)>();
            long totalBytes = 0;

            foreach (var it in valid)
            {
                if (it.IsDirectory)
                {
                    string targetRoot = Path.Combine(destFolder, it.Name);
                    try
                    {
                        foreach (var src in Directory.GetFiles(it.FullPath, "*", SearchOption.AllDirectories))
                        {
                            string rel = src.Substring(it.FullPath.Length).TrimStart('\\');
                            long len = 0;
                            try { len = new FileInfo(src).Length; } catch { }
                            filePairs.Add((src, Path.Combine(targetRoot, rel), len));
                            totalBytes += len;
                        }
                    }
                    catch { }
                }
                else
                {
                    filePairs.Add((it.FullPath, Path.Combine(destFolder, it.Name), it.SizeBytes));
                    totalBytes += it.SizeBytes;
                }
            }

            if (totalBytes <= 0) totalBytes = 1;
            long doneBytes = 0;
            long lastUiMs = 0;
            var sw = Stopwatch.StartNew();
            byte[] buf = new byte[Math.Max(64, BufferSizeKb) * 1024]; // configurable streaming buffer
            string destRootFull = Path.GetFullPath(destFolder).TrimEnd('\\') + "\\";

            try
            {
                foreach (var (src, dst, size) in filePairs)
                {
                    if (job.Cts.IsCancellationRequested)
                    {
                        job.DetailText = "Cancelled";
                        job.IsFailed = true;
                        break;
                    }

                    // Guard against copying/moving a file onto an ancestor/self loop
                    string srcFull = Path.GetFullPath(src);
                    if (destRootFull.StartsWith(srcFull.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                        continue;

                    Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                    string targetPath = dst;
                    if (src.Equals(dst, StringComparison.OrdinalIgnoreCase))
                        targetPath = Path.Combine(Path.GetDirectoryName(dst)!, Path.GetFileNameWithoutExtension(dst) + "_copy" + Path.GetExtension(dst));

                    if (isMove && string.Equals(Path.GetPathRoot(src), Path.GetPathRoot(targetPath), StringComparison.OrdinalIgnoreCase) && !File.Exists(targetPath))
                    {
                        File.Move(src, targetPath);
                        doneBytes += size;
                        UpdateJob(job, doneBytes, totalBytes, sw, Path.GetFileName(src));
                        continue;
                    }

                    using (var inStream = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var outStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        int read;
                        while ((read = inStream.Read(buf, 0, buf.Length)) > 0)
                        {
                            job.PauseEvent.Wait(job.Cts.Token);
                            if (job.Cts.IsCancellationRequested) break;
                            outStream.Write(buf, 0, read);
                            doneBytes += read;
                            if (SpeedLimitMbps > 0)
                            {
                                double expectedMs = (doneBytes / (1024.0 * 1024.0)) / SpeedLimitMbps * 1000.0;
                                double lag = expectedMs - sw.ElapsedMilliseconds;
                                if (lag > 10) System.Threading.Thread.Sleep((int)Math.Min(250, lag));
                            }
                            if (sw.ElapsedMilliseconds - lastUiMs >= 80)
                            {
                                lastUiMs = sw.ElapsedMilliseconds;
                                UpdateJob(job, doneBytes, totalBytes, sw, Path.GetFileName(src));
                            }
                        }
                    }

                    if (job.Cts.IsCancellationRequested)
                    {
                        try { if (File.Exists(targetPath)) File.Delete(targetPath); } catch { }
                        break;
                    }

                    if (isMove)
                    {
                        try { File.Delete(src); } catch { }
                    }
                }

                if (!job.Cts.IsCancellationRequested && isMove)
                {
                    foreach (var d in valid.Where(v => v.IsDirectory))
                    {
                        try { if (Directory.Exists(d.FullPath) && !Directory.EnumerateFileSystemEntries(d.FullPath).Any()) Directory.Delete(d.FullPath, true); } catch { }
                    }
                }

                if (!job.Cts.IsCancellationRequested)
                {
                    job.Percent = 100;
                    job.DetailText = $"Done ({FileEntryItem.FormatBytes(doneBytes)})";
                    job.IsDone = true;
                }
            }
            catch (Exception ex)
            {
                job.DetailText = ex.Message;
                job.IsFailed = true;
            }
            finally
            {
                onCompleted();
            }
        });
    }

    private static void UpdateJob(TransferJob job, long done, long total, Stopwatch sw, string curName)
    {
        double sec = Math.Max(0.1, sw.Elapsed.TotalSeconds);
        double bytesPerSec = done / sec;
        double mbps = bytesPerSec / (1024.0 * 1024.0);
        string eta = "";
        if (bytesPerSec > 1024 && total > done)
        {
            var rem = TimeSpan.FromSeconds((total - done) / bytesPerSec);
            eta = rem.TotalHours >= 1 ? $" • ETA {(int)rem.TotalHours}h {rem.Minutes:00}m" : $" • ETA {rem.Minutes:00}:{rem.Seconds:00}";
        }
        job.Percent = Math.Min(100, (done * 100.0) / total);
        job.SpeedText = $"{mbps:0.0} MB/s";
        job.DetailText = $"{FileEntryItem.FormatBytes(done)} / {FileEntryItem.FormatBytes(total)}{eta} • {curName}";
    }
}
