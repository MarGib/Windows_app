using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SystemInspector.Models;

namespace SystemInspector.Services;

public sealed class ProcessItemInfo
{
    public int Pid { get; set; }
    public string Name { get; set; } = string.Empty;
    public double MemoryMb { get; set; }
    public int Threads { get; set; }
    public int Handles { get; set; }
    public string WindowTitle { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string SearchableText => $"{Pid} {Name} {WindowTitle} {FilePath}".ToLowerInvariant();
}

public sealed class ProcessStatsSummary
{
    public int ProcessCount { get; set; }
    public int TotalThreads { get; set; }
    public int TotalHandles { get; set; }
    public double TotalMemoryMb { get; set; }
    public List<ProcessItemInfo> Processes { get; set; } = new();
}

public sealed class MiniBenchmarkResult
{
    public double CpuScore { get; set; }
    public double DiskWriteMbPerSec { get; set; }
    public double DiskReadMbPerSec { get; set; }
    public string Summary =>
        $"CPU Score: {CpuScore:N0} pts  •  Disk Write: {DiskWriteMbPerSec:0.0} MB/s  •  Disk Read: {DiskReadMbPerSec:0.0} MB/s";
}

public static class ProcessAndBenchService
{
    public static ProcessStatsSummary SnapshotProcesses()
    {
        var summary = new ProcessStatsSummary();
        var list = new List<ProcessItemInfo>();

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                double memMb = proc.WorkingSet64 / (1024.0 * 1024.0);
                int threads = proc.Threads.Count;
                int handles = proc.HandleCount;
                string title = string.Empty;
                string path = string.Empty;

                try { title = proc.MainWindowTitle ?? string.Empty; } catch { }
                try { path = proc.MainModule?.FileName ?? string.Empty; } catch { }

                summary.TotalThreads += threads;
                summary.TotalHandles += handles;
                summary.TotalMemoryMb += memMb;

                list.Add(new ProcessItemInfo
                {
                    Pid = proc.Id,
                    Name = proc.ProcessName,
                    MemoryMb = memMb,
                    Threads = threads,
                    Handles = handles,
                    WindowTitle = title,
                    FilePath = path
                });
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }

        summary.Processes = list.OrderByDescending(p => p.MemoryMb).ToList();
        summary.ProcessCount = list.Count;
        return summary;
    }

    public static Task<MiniBenchmarkResult> RunMiniBenchmarkAsync()
    {
        return Task.Run(() =>
        {
            var result = new MiniBenchmarkResult();

            // 1. Fast multi-core CPU prime-sieve workload (~0.5 s)
            var swCpu = Stopwatch.StartNew();
            long ops = 0;
            Parallel.For(0, Environment.ProcessorCount, _ =>
            {
                long local = 0;
                for (int n = 2; n < 90000; n++)
                {
                    bool prime = true;
                    for (int d = 2; d * d <= n; d++)
                    {
                        if (n % d == 0) { prime = false; break; }
                    }
                    if (prime) local++;
                }
                System.Threading.Interlocked.Add(ref ops, local);
            });
            swCpu.Stop();
            double cpuSec = Math.Max(0.05, swCpu.Elapsed.TotalSeconds);
            result.CpuScore = Math.Round(ops / cpuSec / 10.0);

            // 2. Fast temp-file sequential disk write/read (32 MB)
            string tempFile = Path.Combine(Path.GetTempPath(), $"sysinsp_bench_{Guid.NewGuid():N}.tmp");
            try
            {
                const int totalMb = 32;
                byte[] chunk = new byte[1024 * 1024];
                new Random(123).NextBytes(chunk);

                var swW = Stopwatch.StartNew();
                using (var fs = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 65536, FileOptions.WriteThrough))
                {
                    for (int i = 0; i < totalMb; i++)
                        fs.Write(chunk, 0, chunk.Length);
                    fs.Flush();
                }
                swW.Stop();
                result.DiskWriteMbPerSec = totalMb / Math.Max(0.01, swW.Elapsed.TotalSeconds);

                var swR = Stopwatch.StartNew();
                using (var fs = new FileStream(tempFile, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
                {
                    while (fs.Read(chunk, 0, chunk.Length) > 0) { }
                }
                swR.Stop();
                result.DiskReadMbPerSec = totalMb / Math.Max(0.01, swR.Elapsed.TotalSeconds);
            }
            catch { }
            finally
            {
                try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
            }

            return result;
        });
    }

    public static void SaveSpecCardPng(string filePath, HardwareSnapshot s)
    {
        const int W = 1200;
        const int H = 630;
        using var bmp = new Bitmap(W, H);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H),
                   Color.FromArgb(8, 14, 28), Color.FromArgb(14, 24, 44), 35f))
            g.FillRectangle(bg, 0, 0, W, H);

        using (var cardPath = RoundedRect(new Rectangle(34, 34, W - 68, H - 68), 22))
        using (var cardBrush = new SolidBrush(Color.FromArgb(20, 31, 52)))
        using (var cardPen = new Pen(Color.FromArgb(46, 68, 102), 2f))
        {
            g.FillPath(cardBrush, cardPath);
            g.DrawPath(cardPen, cardPath);
        }

        using var fTitle = new Font("Segoe UI", 28, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fSub = new Font("Segoe UI", 17, FontStyle.Regular, GraphicsUnit.Pixel);
        using var fLabel = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fVal = new Font("Segoe UI", 20, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fFoot = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);

        using var white = new SolidBrush(Color.FromArgb(248, 250, 252));
        using var muted = new SolidBrush(Color.FromArgb(148, 163, 184));
        using var cyan = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var green = new SolidBrush(Color.FromArgb(34, 197, 94));
        using var amber = new SolidBrush(Color.FromArgb(245, 158, 11));

        g.DrawString("System Inspector — Hardware Card", fTitle, white, 74, 68);
        g.DrawString($"{s.Manufacturer} {s.ProductName}  •  S/N: {s.SystemSerial}  •  {DateTime.Now:yyyy-MM-dd}", fSub, muted, 74, 110);

        using (var pen = new Pen(Color.FromArgb(40, 56, 82), 1.5f))
            g.DrawLine(pen, 74, 154, W - 74, 154);

        DrawRow(g, 74, 185, "PROCESSOR (CPU)", s.CpuName, cyan, fLabel, fVal, muted);
        DrawRow(g, 74, 265, "MEMORY (RAM)", $"{s.TotalRamGb:0.0} GB  ({s.RamSticks.Count(r => r.IsPopulated)} modules)", green, fLabel, fVal, muted);
        DrawRow(g, 74, 345, "GRAPHICS (GPU)", s.Gpus.FirstOrDefault()?.Name ?? "—", white, fLabel, fVal, muted);
        DrawRow(g, 74, 425, "STORAGE", s.PhysicalDisksDetailed.FirstOrDefault()?.Summary ?? s.PhysicalDisksSummary.FirstOrDefault() ?? "—", amber, fLabel, fVal, muted);

        DrawRow(g, 660, 185, "MOTHERBOARD & BIOS", $"{s.BoardProduct}  •  {s.BiosVersion}", white, fLabel, fVal, muted);
        DrawRow(g, 660, 265, "OPERATING SYSTEM", $"{s.OsName} ({s.OsBuild})", white, fLabel, fVal, muted);
        DrawRow(g, 660, 345, "BATTERY HEALTH", s.Battery.Present ? $"{s.Battery.HealthPercent:0.0}% ({s.Battery.FullMwh / 1000.0:0.0} / {s.Battery.DesignMwh / 1000.0:0.0} Wh)" : "AC Desktop / VM", green, fLabel, fVal, muted);
        DrawRow(g, 660, 425, "SECURITY", $"Secure Boot: {s.SecureBootStatus}  •  {s.TpmInfo}", cyan, fLabel, fVal, muted);

        g.DrawString("SystemInspector  •  Author: Mariusz Gibki (MarGib)  •  github.com/MarGib/Windows_app  •  margib.blogspot.com",
            fFoot, muted, 74, H - 70);

        bmp.Save(filePath, System.Drawing.Imaging.ImageFormat.Png);
    }

    private static void DrawRow(Graphics g, int x, int y, string label, string value, Brush valBrush, Font fLabel, Font fVal, Brush muted)
    {
        if (value.Length > 44) value = value.Substring(0, 41) + "...";
        g.DrawString(label, fLabel, muted, x, y);
        g.DrawString(value, fVal, valBrush, x, y + 22);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
