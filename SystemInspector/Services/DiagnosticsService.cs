using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using SystemInspector.Models;

namespace SystemInspector.Services;

public sealed class DiskHealthItem
{
    public string DeviceId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string MediaBus { get; set; } = string.Empty;
    public string Health { get; set; } = "Unknown";
    public string Status { get; set; } = "Unknown";
    public string SizeGb { get; set; } = "—";
    public string TempC { get; set; } = "—";
    public string WearPercent { get; set; } = "—";
    public string Note { get; set; } = string.Empty;
}

public sealed class RamHealthResult
{
    public bool Passed { get; set; }
    public int SizeMb { get; set; }
    public int Errors { get; set; }
    public long DurationMs { get; set; }
    public double ThroughputMbPerSec { get; set; }
    public string Summary { get; set; } = string.Empty;
}

public sealed class SpeedTestResult
{
    public bool Success { get; set; }
    public string Server { get; set; } = "Cloudflare Edge";
    public double PingMs { get; set; }
    public double DownloadMbps { get; set; }
    public double DownloadMbPerSec { get; set; }
    public double DownloadedMb { get; set; }
    public long DurationMs { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
}

public static class DiagnosticsService
{
    public static Task<List<DiskHealthItem>> CheckDiskHealthAsync(HardwareSnapshot snapshot)
    {
        return Task.Run(() =>
        {
            var items = new List<DiskHealthItem>();
            try
            {
                string script =
                    "Get-PhysicalDisk | ForEach-Object { " +
                    "$d = $_; " +
                    "$r = Get-StorageReliabilityCounter -PhysicalDisk $d -ErrorAction SilentlyContinue; " +
                    "[PSCustomObject]@{ " +
                    "Id = $d.DeviceId; " +
                    "Name = $d.FriendlyName; " +
                    "Media = $d.MediaType; " +
                    "Bus = $d.BusType; " +
                    "Health = $d.HealthStatus; " +
                    "Status = $d.OperationalStatus; " +
                    "SizeGb = [math]::Round($d.Size / 1GB, 1); " +
                    "Fw = $d.FirmwareVersion; " +
                    "TempC = if ($r -and $r.Temperature) { $r.Temperature } else { '' }; " +
                    "Wear = if ($r -and $null -ne $r.Wear) { $r.Wear } else { '' } " +
                    "} } | ConvertTo-Csv -NoTypeInformation";

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{script}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };

                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    string output = proc.StandardOutput.ReadToEnd();
                    if (!proc.WaitForExit(7000))
                    {
                        try { proc.Kill(); } catch { }
                    }

                    var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length > 1)
                    {
                        var headers = ParseCsvLine(lines[0]);
                        for (int i = 1; i < lines.Length; i++)
                        {
                            var cols = ParseCsvLine(lines[i]);
                            if (cols.Count < 6) continue;

                            string Get(string name)
                            {
                                int idx = headers.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
                                return idx >= 0 && idx < cols.Count ? cols[idx].Trim() : string.Empty;
                            }

                            string media = Get("Media");
                            string bus = Get("Bus");
                            string temp = Get("TempC");
                            string wear = Get("Wear");
                            string fw = Get("Fw");
                            string health = Get("Health");

                            var noteParts = new List<string>();
                            if (!string.IsNullOrWhiteSpace(fw)) noteParts.Add($"FW: {fw}");
                            if (string.IsNullOrWhiteSpace(temp) && string.IsNullOrWhiteSpace(wear))
                                noteParts.Add("Admin for SMART temp/wear");
                            if (!string.IsNullOrWhiteSpace(health) && !health.Equals("Healthy", StringComparison.OrdinalIgnoreCase))
                                noteParts.Add("Check disk backup!");

                            items.Add(new DiskHealthItem
                            {
                                DeviceId = Get("Id"),
                                Name = Get("Name"),
                                MediaBus = $"{media} / {bus}".Trim(' ', '/'),
                                Health = string.IsNullOrWhiteSpace(health) ? "Unknown" : health,
                                Status = Get("Status"),
                                SizeGb = Get("SizeGb"),
                                TempC = string.IsNullOrWhiteSpace(temp) ? "—" : $"{temp} °C",
                                WearPercent = string.IsNullOrWhiteSpace(wear) ? "—" : $"{wear}%",
                                Note = string.Join(" • ", noteParts)
                            });
                        }
                    }
                }
            }
            catch { }

            if (items.Count == 0 && snapshot.PhysicalDisksDetailed.Count > 0)
            {
                foreach (var d in snapshot.PhysicalDisksDetailed)
                {
                    items.Add(new DiskHealthItem
                    {
                        DeviceId = d.Index.ToString(),
                        Name = d.Model,
                        MediaBus = d.BusType,
                        Health = "Detected",
                        Status = "OK",
                        SizeGb = "—",
                        TempC = "—",
                        WearPercent = "—",
                        Note = string.IsNullOrWhiteSpace(d.Firmware) ? "SMART query unavailable" : $"FW: {d.Firmware}"
                    });
                }
            }

            // Append volume free space warnings
            foreach (var v in snapshot.Volumes.Where(vol => vol.TotalBytes > 0))
            {
                double freePct = 100.0 - v.UsedPercent;
                string status = freePct < 10 ? "Low Space" : (freePct < 20 ? "Notice" : "OK");
                items.Add(new DiskHealthItem
                {
                    DeviceId = v.DriveLetter,
                    Name = string.IsNullOrWhiteSpace(v.Label) ? $"Volume {v.DriveLetter}" : $"{v.Label} ({v.DriveLetter})",
                    MediaBus = v.FileSystem,
                    Health = status,
                    Status = $"{v.UsedPercent:0.0}% used",
                    SizeGb = $"{v.TotalGb:0.0}",
                    TempC = "—",
                    WearPercent = "—",
                    Note = $"{v.FreeGb:0.0} GB free ({freePct:0.0}%)"
                });
            }

            return items;
        });
    }

    public static Task<RamHealthResult> RunQuickRamCheckAsync(int requestedMb = 64)
    {
        return Task.Run(() =>
        {
            int sizeMb = Math.Max(16, Math.Min(256, requestedMb));
            long byteCount = (long)sizeMb * 1024 * 1024;
            int errors = 0;
            var sw = Stopwatch.StartNew();

            try
            {
                byte[] buffer = new byte[byteCount];

                // Pass 1: checkerboard 0xAA
                for (int i = 0; i < buffer.Length; i++) buffer[i] = 0xAA;
                for (int i = 0; i < buffer.Length; i++)
                {
                    if (buffer[i] != 0xAA) errors++;
                }

                // Pass 2: inverted 0x55
                for (int i = 0; i < buffer.Length; i++) buffer[i] = 0x55;
                for (int i = 0; i < buffer.Length; i++)
                {
                    if (buffer[i] != 0x55) errors++;
                }

                // Pass 3: address-dependent XOR pattern
                for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)((i * 31) ^ 0xA5);
                for (int i = 0; i < buffer.Length; i++)
                {
                    if (buffer[i] != (byte)((i * 31) ^ 0xA5)) errors++;
                }

                sw.Stop();
                double totalMbProcessed = sizeMb * 6.0; // 3 write + 3 read passes
                double seconds = Math.Max(0.001, sw.Elapsed.TotalSeconds);
                double throughput = totalMbProcessed / seconds;
                bool passed = errors == 0;

                return new RamHealthResult
                {
                    Passed = passed,
                    SizeMb = sizeMb,
                    Errors = errors,
                    DurationMs = sw.ElapsedMilliseconds,
                    ThroughputMbPerSec = throughput,
                    Summary = passed
                        ? $"✓ PASS — {sizeMb} MB tested (3 patterns), 0 errors • {sw.ElapsedMilliseconds} ms • {throughput:0} MB/s"
                        : $"⚠ FAIL — {errors} bit error(s) detected in {sizeMb} MB! Run mdsched.exe."
                };
            }
            catch (OutOfMemoryException)
            {
                sw.Stop();
                return new RamHealthResult
                {
                    Passed = false,
                    SizeMb = sizeMb,
                    Errors = -1,
                    DurationMs = sw.ElapsedMilliseconds,
                    Summary = $"Insufficient free memory to allocate {sizeMb} MB test buffer."
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                return new RamHealthResult
                {
                    Passed = false,
                    SizeMb = sizeMb,
                    Errors = -1,
                    DurationMs = sw.ElapsedMilliseconds,
                    Summary = $"RAM test error: {ex.Message}"
                };
            }
        });
    }

    public static async Task<SpeedTestResult> RunSpeedTestAsync(IProgress<string>? progress = null)
    {
        var result = new SpeedTestResult();
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            progress?.Report("Measuring ping latency...");
            result.PingMs = await MeasurePingAsync("1.1.1.1");
            if (result.PingMs < 0)
                result.PingMs = await MeasurePingAsync("8.8.8.8");

            progress?.Report("Downloading 10 MB test payload...");
            const string url = "https://speed.cloudflare.com/__down?bytes=10000000";
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            req.UserAgent = "SystemInspector/1.0";

            var sw = Stopwatch.StartNew();
            long totalBytes = 0;
            byte[] buf = new byte[65536];

            using (var resp = (HttpWebResponse)await req.GetResponseAsync())
            using (var stream = resp.GetResponseStream())
            {
                if (stream == null) throw new IOException("Empty response stream.");
                int read;
                while ((read = await stream.ReadAsync(buf, 0, buf.Length)) > 0)
                {
                    totalBytes += read;
                    double elapsedSec = Math.Max(0.05, sw.Elapsed.TotalSeconds);
                    double liveMbps = (totalBytes * 8.0) / elapsedSec / 1_000_000.0;
                    if (totalBytes % (512 * 1024) < buf.Length)
                        progress?.Report($"Downloading... {totalBytes / 1_000_000.0:0.0} MB ({liveMbps:0.0} Mbps)");
                }
            }
            sw.Stop();

            double sec = Math.Max(0.001, sw.Elapsed.TotalSeconds);
            result.DownloadedMb = totalBytes / (1024.0 * 1024.0);
            result.DownloadMbPerSec = (totalBytes / (1024.0 * 1024.0)) / sec;
            result.DownloadMbps = (totalBytes * 8.0) / sec / 1_000_000.0;
            result.DurationMs = sw.ElapsedMilliseconds;
            result.Success = totalBytes > 0;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = ex.Message;
        }
        return result;
    }

    private static async Task<double> MeasurePingAsync(string host)
    {
        try
        {
            using var ping = new Ping();
            var samples = new List<long>();
            for (int i = 0; i < 3; i++)
            {
                var reply = await ping.SendPingAsync(host, 2000);
                if (reply.Status == IPStatus.Success)
                    samples.Add(reply.RoundtripTime);
            }
            return samples.Count > 0 ? samples.Average() : -1;
        }
        catch
        {
            return -1;
        }
    }

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }
        result.Add(sb.ToString());
        return result;
    }
}
