using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using SystemInspector.Models;
using SystemInspector.Services;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;
using Color = System.Windows.Media.Color;

namespace SystemInspector;

public partial class MainWindow : Window
{
    private readonly HardwareScannerService _scanner = new();
    private HardwareSnapshot _snapshot = new();
    private bool _isLightTheme;

    public MainWindow()
    {
        InitializeComponent();

        var work = SystemParameters.WorkArea;
        if (Width > work.Width - 20) Width = Math.Max(MinWidth, work.Width - 20);
        if (Height > work.Height - 20) Height = Math.Max(MinHeight, work.Height - 20);

        Loaded += async (_, _) =>
        {
            await RunScanAsync();

            var args = Environment.GetCommandLineArgs();
            int capIdx = Array.IndexOf(args, "--capture-screenshots");
            if (capIdx >= 0 && capIdx + 1 < args.Length)
            {
                await CaptureScreenshotsAsync(args[capIdx + 1]);
            }
        };
    }

    private async Task RunScanAsync()
    {
        TxtScanBadge.Text = "Scanning...";
        _snapshot = await Task.Run(() => _scanner.Scan());
        ApplySnapshot();
    }

    private void ApplySnapshot()
    {
        var s = _snapshot;
        TxtScanBadge.Text = $"⚡ {s.ScanDuration.TotalMilliseconds:0} ms • {s.AllRows.Count} fields";
        TxtSubtitle.Text = $"{s.Manufacturer} {s.ProductName}" +
            (!string.IsNullOrWhiteSpace(s.SystemFamily) ? $" ({s.SystemFamily})" : "") +
            $" • {s.ChassisType} • S/N: {s.SystemSerial}";
        TxtTimestamp.Text = $"Scanned: {s.CapturedAt:HH:mm:ss}";

        // Summary cards
        TxtSumDevice.Text = $"{s.Manufacturer} {s.ProductName}";
        TxtSumDeviceMeta.Text =
            $"Family: {(string.IsNullOrWhiteSpace(s.SystemFamily) ? "—" : s.SystemFamily)}\n" +
            $"SKU: {(string.IsNullOrWhiteSpace(s.SystemSku) ? "—" : s.SystemSku)}\n" +
            $"S/N: {s.SystemSerial}\n" +
            $"Chassis: {s.ChassisType}";

        TxtSumCpu.Text = s.CpuName;
        TxtSumCpuMeta.Text =
            $"Cores / Threads: {(s.CpuPhysicalCores > 0 ? s.CpuPhysicalCores.ToString() : "—")} / {s.CpuLogicalThreads}\n" +
            $"Socket: {(string.IsNullOrWhiteSpace(s.CpuSocket) ? "—" : s.CpuSocket)}\n" +
            $"Clock: {s.CpuBaseMhz} MHz (max: {(s.CpuMaxMhz > 0 ? s.CpuMaxMhz + " MHz" : "—")})\n" +
            (s.CpuCaches.Count > 0 ? string.Join(" • ", s.CpuCaches.Take(3)) : "");

        TxtSumRam.Text = $"{s.TotalRamGb:0.0} GB RAM";
        BarRamUsage.Value = Math.Min(100, Math.Max(0, s.RamUsagePercent));
        var populated = s.RamSticks.Where(r => r.IsPopulated).ToList();
        string stickLine = populated.Count > 0
            ? string.Join(", ", populated.Select(p => $"{p.CapacityGb:0.#}GB {p.MemoryType}@{p.SpeedMhz}"))
            : "SMBIOS details unavailable";
        TxtSumRamMeta.Text =
            $"Used: {s.UsedRamGb:0.0} GB ({s.RamUsagePercent:0}%)\n" +
            $"Slots: {populated.Count} / {Math.Max(s.TotalMemorySlots, s.RamSticks.Count)}\n" +
            stickLine;

        TxtSumBoard.Text = $"{s.BoardManufacturer} {s.BoardProduct}";
        string probeLine = s.VoltageProbes.Count > 0
            ? $"Probes: {s.VoltageProbes.Count} ({s.VoltageProbes[0].Description})"
            : "CMOS Battery: Not exposed by OEM ACPI";
        TxtSumBiosMeta.Text =
            $"BIOS: {s.BiosVendor} {s.BiosVersion}\n" +
            $"Date: {(string.IsNullOrWhiteSpace(s.BiosReleaseDate) ? "—" : s.BiosReleaseDate)} • SMBIOS {s.SmbiosVersion}\n" +
            $"Board S/N: {(string.IsNullOrWhiteSpace(s.BoardSerial) ? "—" : s.BoardSerial)}\n" +
            probeLine;

        TxtSumGpu.Text = s.Gpus.Count > 0 ? string.Join("\n", s.Gpus.Take(2).Select(g => g.Name)) : "—";
        TxtSumStorageMeta.Text =
            (s.PhysicalDisksSummary.Count > 0 ? string.Join("\n", s.PhysicalDisksSummary.Take(2)) : "No physical disks enumerated") +
            "\n" +
            string.Join(" • ", s.Volumes.Take(3).Select(v => $"{v.DriveLetter} {v.TotalGb:0}GB ({v.FreeGb:0} free)"));

        TxtSumOs.Text = $"{s.OsName} ({s.OsBuild})";
        string batText = s.Battery.Present
            ? $"Battery: {s.Battery.HealthPercent:0.0}% health • {s.Battery.WearPercent:0.0}% wear\n{s.Battery.Name} ({s.Battery.FullMwh / 1000.0:0.0}/{s.Battery.DesignMwh / 1000.0:0.0} Wh)"
            : "Battery: Not present (AC desktop / VM)";
        TxtSumPowerMeta.Text =
            $"Secure Boot: {s.SecureBootStatus}\n" +
            $"TPM: {s.TpmInfo}\n" +
            batText;

        // Grids
        ApplyFilter();
        GridRam.ItemsSource = s.RamSticks;
        GridSlots.ItemsSource = s.Slots;
        GridVolumes.ItemsSource = s.Volumes;
        GridGpus.ItemsSource = s.Gpus;
        GridNetwork.ItemsSource = s.NetworkAdapters;
    }

    private void ApplyFilter()
    {
        string q = (TxtSearch.Text ?? "").Trim().ToLowerInvariant();
        List<HardwarePropertyRow> filtered;
        if (string.IsNullOrEmpty(q))
        {
            filtered = _snapshot.AllRows;
        }
        else
        {
            string[] terms = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            filtered = _snapshot.AllRows
                .Where(r => terms.All(t => r.SearchableText.Contains(t)))
                .ToList();
        }
        GridAllSpecs.ItemsSource = filtered;
        TxtMatchCount.Text = $"{filtered.Count} items";
    }

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter();
        if (!string.IsNullOrWhiteSpace(TxtSearch.Text) && MainTabControl.SelectedIndex != 1)
            MainTabControl.SelectedIndex = 1;
    }

    private async void BtnRescan_Click(object sender, RoutedEventArgs e) => await RunScanAsync();

    private void BtnCopySelected_Click(object sender, RoutedEventArgs e)
    {
        if (GridAllSpecs.SelectedItem is HardwarePropertyRow row)
        {
            TryCopy(row.Value);
            TxtFooterStatus.Text = $"Copied: {row.Name}";
        }
        else if (!string.IsNullOrWhiteSpace(TxtSearch.Text))
        {
            TryCopy(TxtSearch.Text.Trim());
            TxtFooterStatus.Text = "Copied search query";
        }
    }

    private void BtnCopyAll_Click(object sender, RoutedEventArgs e)
    {
        string text = string.Join(Environment.NewLine, _snapshot.AllRows.Select(r => $"[{r.Category}] {r.Component} — {r.Name}: {r.Value}"));
        if (TryCopy(text))
            TxtFooterStatus.Text = $"Copied {_snapshot.AllRows.Count} properties to clipboard";
    }

    private void BtnSearchGoogle_Click(object sender, RoutedEventArgs e)
    {
        string query = GridAllSpecs.SelectedItem is HardwarePropertyRow row
            ? row.Value
            : TxtSearch.Text.Trim();
        if (string.IsNullOrWhiteSpace(query))
            query = $"{_snapshot.Manufacturer} {_snapshot.ProductName} specs";

        try
        {
            Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(query)}") { UseShellExecute = true });
        }
        catch { }
    }

    private void BtnExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"system_inspector_{_snapshot.ComputerName}_{DateTime.Now:yyyyMMdd}.csv"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                ExportService.ExportCsv(dlg.FileName, _snapshot);
                TxtFooterStatus.Text = $"Saved CSV: {Path.GetFileName(dlg.FileName)}";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Export CSV", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }

    private void BtnExportTxt_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Text Report (*.txt)|*.txt",
            FileName = $"system_inspector_{_snapshot.ComputerName}_{DateTime.Now:yyyyMMdd}.txt"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                ExportService.ExportText(dlg.FileName, _snapshot);
                TxtFooterStatus.Text = $"Saved TXT: {Path.GetFileName(dlg.FileName)}";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Export TXT", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }

    private void BtnToggleTheme_Click(object sender, RoutedEventArgs e)
    {
        _isLightTheme = !_isLightTheme;
        var res = System.Windows.Application.Current.Resources;
        if (_isLightTheme)
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xF1, 0xF5, 0xF9), Color.FromRgb(0xE2, 0xE8, 0xF0), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF8, 0xFA, 0xFC), 45);
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
            res["BgTabSelected"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7));
            BtnToggleTheme.Content = "☾";
        }
        else
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x08, 0x0E, 0x1C), Color.FromRgb(0x07, 0x0C, 0x17), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0x16, 0x21, 0x36), Color.FromRgb(0x10, 0x18, 0x29), 45);
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x52));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0x17, 0x22, 0x35));
            res["BgTabSelected"] = new SolidColorBrush(Color.FromRgb(0x1B, 0x28, 0x40));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0x15, 0x20, 0x36));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0x16, 0x22, 0x35));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0x25, 0x34, 0x4E));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x2D, 0x45));
            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
            BtnToggleTheme.Content = "◐";
        }
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
        e.Handled = true;
    }

    private static bool TryCopy(string text)
    {
        try { Clipboard.SetText(text); return true; } catch { return false; }
    }

    private async Task CaptureScreenshotsAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        await Task.Delay(350);
        SavePng(Path.Combine(outDir, "01-summary.png"));

        MainTabControl.SelectedIndex = 1;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "02-all-specs.png"));

        MainTabControl.SelectedIndex = 2;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "03-ram-board.png"));

        System.Windows.Application.Current.Shutdown();
    }

    private void SavePng(string path)
    {
        UpdateLayout();
        Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
        var rtb = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
        rtb.Render(this);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
