using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using SystemInspector.Models;

namespace SystemInspector.Services;

public sealed class ProcessItemInfo
{
    public int Pid { get; set; }
    public int ParentPid { get; set; }
    public string ParentName { get; set; } = "—";
    public int ChildCount { get; set; }
    public string Name { get; set; } = string.Empty;
    public double CpuPercent { get; set; }
    public double MemoryMb { get; set; }
    public double IoKbPerSec { get; set; }
    public int Threads { get; set; }
    public int Handles { get; set; }
    public string WindowTitle { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string ParentDisplay => ParentPid > 0 ? $"{ParentName} ({ParentPid})" : "—";
    public string SearchableText => $"{Pid} {ParentPid} {ParentName} {Name} {WindowTitle} {FilePath}".ToLowerInvariant();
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
    private const uint TH32CS_SNAPPROCESS = 0x00000002;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS lpIoCounters);

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    private static Dictionary<int, TimeSpan> _lastCpuTimes = new();
    private static Dictionary<int, ulong> _lastIoBytes = new();
    private static DateTime _lastSnapshotTime = DateTime.MinValue;

    public static void SetProcessPriority(int pid, ProcessPriorityClass priority)
    {
        using var proc = Process.GetProcessById(pid);
        proc.PriorityClass = priority;
    }

    public static Dictionary<int, int> ReadParentPidMap()
    {
        var map = new Dictionary<int, int>();
        IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snap == new IntPtr(-1)) return map;
        try
        {
            var entry = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (Process32First(snap, ref entry))
            {
                do
                {
                    map[(int)entry.th32ProcessID] = (int)entry.th32ParentProcessID;
                }
                while (Process32Next(snap, ref entry));
            }
        }
        finally { CloseHandle(snap); }
        return map;
    }

    public static int KillProcessTree(int rootPid, List<ProcessItemInfo> allProcesses)
    {
        var toKill = new List<int>();
        CollectDescendants(rootPid, allProcesses, toKill);
        toKill.Add(rootPid);

        int killed = 0;
        foreach (int pid in toKill.Distinct())
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                p.Kill();
                killed++;
            }
            catch { }
        }
        return killed;
    }

    private static void CollectDescendants(int parentPid, List<ProcessItemInfo> all, List<int> result)
    {
        foreach (var child in all.Where(p => p.ParentPid == parentPid && p.Pid != parentPid))
        {
            if (result.Contains(child.Pid)) continue;
            CollectDescendants(child.Pid, all, result);
            result.Add(child.Pid);
        }
    }

    public static ProcessStatsSummary SnapshotProcesses()
    {
        var summary = new ProcessStatsSummary();
        var list = new List<ProcessItemInfo>();
        var parentMap = ReadParentPidMap();
        var namesByPid = new Dictionary<int, string>();
        var currentCpuTimes = new Dictionary<int, TimeSpan>();
        var currentIoBytes = new Dictionary<int, ulong>();

        DateTime now = DateTime.UtcNow;
        double elapsedMs = _lastSnapshotTime == DateTime.MinValue
            ? 0
            : Math.Max(100, (now - _lastSnapshotTime).TotalMilliseconds);
        int cpuCount = Math.Max(1, Environment.ProcessorCount);

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                double memMb = proc.WorkingSet64 / (1024.0 * 1024.0);
                int threads = proc.Threads.Count;
                int handles = proc.HandleCount;
                string title = string.Empty;
                string path = string.Empty;
                double cpuPct = 0;
                double ioKbSec = 0;

                try { title = proc.MainWindowTitle ?? string.Empty; } catch { }
                try { path = proc.MainModule?.FileName ?? string.Empty; } catch { }
                try
                {
                    if (GetProcessIoCounters(proc.Handle, out var ioc))
                    {
                        ulong totalIo = ioc.ReadTransferCount + ioc.WriteTransferCount;
                        currentIoBytes[proc.Id] = totalIo;
                        if (elapsedMs > 0 && _lastIoBytes.TryGetValue(proc.Id, out ulong prevIo) && totalIo >= prevIo)
                        {
                            ioKbSec = (totalIo - prevIo) / 1024.0 / (elapsedMs / 1000.0);
                        }
                    }
                }
                catch { }
                try
                {
                    TimeSpan total = proc.TotalProcessorTime;
                    currentCpuTimes[proc.Id] = total;
                    if (elapsedMs > 0 && _lastCpuTimes.TryGetValue(proc.Id, out var prev))
                    {
                        double deltaMs = (total - prev).TotalMilliseconds;
                        if (deltaMs > 0)
                            cpuPct = Math.Min(100.0, deltaMs / (elapsedMs * cpuCount) * 100.0);
                    }
                }
                catch { }

                int parentPid = parentMap.TryGetValue(proc.Id, out int pp) ? pp : 0;
                namesByPid[proc.Id] = proc.ProcessName;

                summary.TotalThreads += threads;
                summary.TotalHandles += handles;
                summary.TotalMemoryMb += memMb;

                list.Add(new ProcessItemInfo
                {
                    Pid = proc.Id,
                    ParentPid = parentPid,
                    Name = proc.ProcessName,
                    CpuPercent = cpuPct,
                    MemoryMb = memMb,
                    IoKbPerSec = ioKbSec,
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

        _lastCpuTimes = currentCpuTimes;
        _lastIoBytes = currentIoBytes;
        _lastSnapshotTime = now;

        // Resolve parent names & child counts
        var childCounts = new Dictionary<int, int>();
        foreach (var item in list)
        {
            if (item.ParentPid > 0)
            {
                item.ParentName = namesByPid.TryGetValue(item.ParentPid, out string? pn) ? pn : "exited";
                childCounts[item.ParentPid] = childCounts.TryGetValue(item.ParentPid, out int cc) ? cc + 1 : 1;
            }
        }
        foreach (var item in list)
        {
            if (childCounts.TryGetValue(item.Pid, out int c))
                item.ChildCount = c;
        }

        summary.Processes = list.OrderByDescending(p => p.CpuPercent > 0.2 ? 100000 + p.CpuPercent * 100 : p.MemoryMb).ToList();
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
