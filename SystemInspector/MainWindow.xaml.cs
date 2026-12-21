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
    private readonly TrayService _tray = new();
    private readonly DispatcherTimer _liveTimer;
    private HardwareSnapshot _snapshot = new();
    private ProcessStatsSummary _processStats = new();
    private bool _isLightTheme;
    private bool _procLiveEnabled = true;
    private bool _isExiting;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SystemInspector", "settings.ini");

    public MainWindow()
    {
        InitializeComponent();

        // Populate 10-language selector (+ external lang/*.lang) and auto-select OS language
        CmbLanguage.ItemsSource = LocalizationService.SupportedLanguages;
        CmbLanguage.SelectedValuePath = "Code";
        CmbLanguage.SelectedValue = LocalizationService.CurrentCode;
        ApplyLanguage();
        LocalizationService.LanguageChanged += () => Dispatcher.Invoke(ApplyLanguage);

        var work = SystemParameters.WorkArea;
        if (Width > work.Width - 20) Width = Math.Max(MinWidth, work.Width - 20);
        if (Height > work.Height - 20) Height = Math.Max(MinHeight, work.Height - 20);

        LoadThemePreference();

        _tray.RestoreRequested += () => Dispatcher.Invoke(() =>
        {
            Show();
            ShowInTaskbar = true;
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        });
        _tray.ExitRequested += () => Dispatcher.Invoke(() =>
        {
            _isExiting = true;
            _liveTimer?.Stop();
            _tray.Dispose();
            System.Windows.Application.Current.Shutdown();
        });
        Closing += (_, e) =>
        {
            if (!_isExiting)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
            }
        };
        Closed += (_, _) => _tray.Dispose();

        _liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _liveTimer.Tick += (_, _) =>
        {
            UpdateLiveCpuRam();
            if (_procLiveEnabled && MainTabControl.SelectedIndex == 5)
                RefreshProcesses();
        };

        Loaded += async (_, _) =>
        {
            await RunScanAsync();
            _liveTimer.Start();

            var args = Environment.GetCommandLineArgs();
            int capIdx = Array.IndexOf(args, "--capture-screenshots");
            if (capIdx >= 0 && capIdx + 1 < args.Length)
            {
                await CaptureScreenshotsAsync(args[capIdx + 1]);
            }
        };
    }

    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbLanguage.SelectedValue is string code)
            LocalizationService.SetLanguage(code);
    }

    private void ApplyLanguage()
    {
        TxtSearchLabel.Text = LocalizationService.T("SearchLabel");
        BtnCopyValue.Content = LocalizationService.T("CopyValue");
        BtnSearchGoogle.Content = LocalizationService.T("SearchGoogle");
        BtnCopyAll.Content = LocalizationService.T("CopyAll");
        BtnRescan.Content = LocalizationService.T("Rescan");
        BtnBench.Content = LocalizationService.T("Bench");
        BtnTray.Content = LocalizationService.T("Tray");

        TabSummary.Header = LocalizationService.T("TabSummary");
        TabAllSpecs.Header = LocalizationService.T("TabAllSpecs");
        TabRamBoard.Header = LocalizationService.T("TabRamBoard");
        TabStorageGpu.Header = LocalizationService.T("TabStorageGpu");
        TabDrivers.Header = LocalizationService.T("TabDrivers");
        TabProcesses.Header = LocalizationService.T("TabProcesses");
        TabDiagnostics.Header = LocalizationService.T("TabDiagnostics");
        TabNetwork.Header = LocalizationService.T("TabNetwork");
        TabTools.Header = LocalizationService.T("TabTools");

        TxtCardComputer.Text = LocalizationService.T("CardComputer");
        TxtCardCpu.Text = LocalizationService.T("CardCpu");
        TxtCardRam.Text = LocalizationService.T("CardRam");
        TxtCardBoard.Text = LocalizationService.T("CardBoard");
        TxtCardStorageGpu.Text = LocalizationService.T("CardStorageGpu");
        TxtCardOs.Text = LocalizationService.T("CardOs");
        RunAuthorPrefix.Text = LocalizationService.T("AuthorPrefix");
        TxtFooterStatus.Text = LocalizationService.T("Ready");
    }

    private void UpdateLiveCpuRam()
    {
        double cpu = AdvancedCollectorsService.ReadCpuUsagePercent();
        TxtLiveCpuRam.Text = $"CPU {cpu:0}% • RAM {_snapshot.RamUsagePercent:0}%";
        _tray.Update(cpu, _snapshot.RamUsagePercent);
    }

    private void BtnToTray_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        ShowInTaskbar = false;
    }

    private void BtnToggleProcLive_Click(object sender, RoutedEventArgs e)
    {
        _procLiveEnabled = !_procLiveEnabled;
        BtnToggleProcLive.Content = _procLiveEnabled ? "● Live" : "⏸ Paused";
        if (_procLiveEnabled) RefreshProcesses();
    }

    private void BtnSetPriority_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcesses.SelectedItem is ProcessItemInfo p &&
            sender is System.Windows.Controls.MenuItem mi &&
            mi.Tag is string tag &&
            Enum.TryParse<ProcessPriorityClass>(tag, out var prio))
        {
            try
            {
                ProcessAndBenchService.SetProcessPriority(p.Pid, prio);
                TxtFooterStatus.Text = $"Set priority of {p.Name} ({p.Pid}) → {prio}";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Priority", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }

    private void BtnScanPorts_Click(object sender, RoutedEventArgs e)
    {
        var ports = NetworkPortsAndCleanService.GetActiveTcpConnections();
        GridPorts.ItemsSource = ports;
        TxtFooterStatus.Text = $"Found {ports.Count} active TCP connection(s)";
    }

    private async void BtnCheckDisks_Click(object sender, RoutedEventArgs e)
    {
        BtnCheckDisks.IsEnabled = false;
        TxtFooterStatus.Text = "Checking physical disks & volume health...";
        try
        {
            var items = await DiagnosticsService.CheckDiskHealthAsync(_snapshot);
            GridDiskHealth.ItemsSource = items;
            TxtFooterStatus.Text = $"Checked {items.Count} disk/volume entry(ies)";
        }
        finally
        {
            BtnCheckDisks.IsEnabled = true;
        }
    }

    private async void BtnRunRamTest_Click(object sender, RoutedEventArgs e)
    {
        BtnRunRamTest.IsEnabled = false;
        TxtRamTestResult.Text = "Testing 64 MB buffer with 3 bit patterns (0xAA, 0x55, XOR)...";
        try
        {
            var res = await DiagnosticsService.RunQuickRamCheckAsync(64);
            TxtRamTestResult.Text = res.Summary;
            TxtFooterStatus.Text = res.Summary;
        }
        finally
        {
            BtnRunRamTest.IsEnabled = true;
        }
    }

    private void BtnLaunchMdsched_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("mdsched.exe") { UseShellExecute = true });
            TxtFooterStatus.Text = "Launched Windows Memory Diagnostic (mdsched.exe)";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Windows Memory Diagnostic", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void BtnRunSpeedTest_Click(object sender, RoutedEventArgs e)
    {
        BtnRunSpeedTest.IsEnabled = false;
        TxtSpeedMbps.Text = "...";
        TxtSpeedMbSec.Text = "";
        TxtSpeedPing.Text = "Ping: ...";
        var progress = new Progress<string>(msg => TxtSpeedStatus.Text = msg);
        try
        {
            var res = await DiagnosticsService.RunSpeedTestAsync(progress);
            if (res.Success)
            {
                TxtSpeedPing.Text = res.PingMs >= 0 ? $"Ping: {res.PingMs:0} ms" : "Ping: n/a";
                TxtSpeedMbps.Text = $"{res.DownloadMbps:0.0} Mbps";
                TxtSpeedMbSec.Text = $"({res.DownloadMbPerSec:0.0} MB/s)";
                TxtSpeedStatus.Text = $"Downloaded {res.DownloadedMb:0.0} MB in {res.DurationMs / 1000.0:0.0} s • {res.Server}";
                TxtFooterStatus.Text = $"Speed test: {res.DownloadMbps:0.0} Mbps, Ping {(res.PingMs >= 0 ? $"{res.PingMs:0} ms" : "n/a")}";
            }
            else
            {
                TxtSpeedMbps.Text = "Offline";
                TxtSpeedStatus.Text = res.ErrorMessage;
                TxtFooterStatus.Text = $"Speed test failed: {res.ErrorMessage}";
            }
        }
        finally
        {
            BtnRunSpeedTest.IsEnabled = true;
        }
    }

    private void BtnCleanTemp_Click(object sender, RoutedEventArgs e)
    {
        var res = NetworkPortsAndCleanService.CleanTempFiles();
        string msg = $"Deleted {res.DeletedFiles} temp file(s), freed {res.FreedMb:0.0} MB ({res.SkippedFiles} in use skipped).";
        TxtFooterStatus.Text = msg;
        MessageBox.Show(msg, "Temp Cleaner", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnCompareCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select previous SystemInspector CSV snapshot",
            Filter = "CSV (*.csv)|*.csv"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var diffs = NetworkPortsAndCleanService.CompareWithCsv(dlg.FileName, _snapshot);
            string msg = diffs.Count == 0
                ? "No differences found compared to the selected snapshot."
                : string.Join(Environment.NewLine, diffs.Take(25)) + (diffs.Count > 25 ? $"\n... (+{diffs.Count - 25} more)" : "");
            MessageBox.Show(msg, $"Snapshot Compare ({diffs.Count} change(s))", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Compare", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void LoadThemePreference()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string text = File.ReadAllText(SettingsPath);
                if (text.Contains("theme=light"))
                    ApplyTheme(true, save: false);
            }
        }
        catch { }
    }

    private void SaveThemePreference()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, _isLightTheme ? "theme=light" : "theme=dark");
        }
        catch { }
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
        BarDiagRam.Value = BarRamUsage.Value;
        TxtDiagRamUsage.Text = $"{s.UsedRamGb:0.0} / {s.TotalRamGb:0.0} GB ({s.RamUsagePercent:0}%)";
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
        ApplyDriverFilter();
        GridRam.ItemsSource = s.RamSticks;

        bool allSoldered = populated.Count > 0 && populated.All(p => p.FormFactor.Contains("Soldered"));
        int emptySlots = s.RamSticks.Count(p => !p.IsPopulated);
        if (allSoldered)
            TxtRamUpgradeNote.Text = $"⚠ RAM soldered onto motherboard ({populated.Count} chips × {populated[0].CapacityGb:0.#} GB) — not upgradeable";
        else if (emptySlots > 0)
            TxtRamUpgradeNote.Text = $"✓ {emptySlots} empty slot(s) available (Max: {s.MaxMemoryCapacityMb / 1024.0:0.#} GB)";
        else
            TxtRamUpgradeNote.Text = $"Max supported: {(s.MaxMemoryCapacityMb > 0 ? $"{s.MaxMemoryCapacityMb / 1024.0:0.#} GB" : "—")} • {populated.Count} module(s)";

        if (s.Slots.Count > 0)
        {
            TxtSlotsHeader.Text = $"Expansion Slots (SMBIOS Type 9) — {s.Slots.Count} slot(s)";
            GridSlots.ItemsSource = s.Slots;
        }
        else
        {
            TxtSlotsHeader.Text = "Motherboard & Firmware Details (OEM firmware does not publish SMBIOS Type 9 expansion slots)";
            GridSlots.ItemsSource = new List<SystemSlotInfo>
            {
                new() { Designation = "Motherboard", SlotType = $"{s.BoardManufacturer} {s.BoardProduct}", Usage = $"S/N: {(string.IsNullOrWhiteSpace(s.BoardSerial) ? "—" : s.BoardSerial)}" },
                new() { Designation = "BIOS / UEFI", SlotType = $"{s.BiosVendor} {s.BiosVersion}", Usage = $"Date: {s.BiosReleaseDate} • SMBIOS {s.SmbiosVersion}" },
                new() { Designation = "Memory Controller", SlotType = $"{populated.FirstOrDefault()?.MemoryType ?? "RAM"} @ {populated.FirstOrDefault()?.SpeedMhz ?? 0} MT/s", Usage = $"Max array: {(s.MaxMemoryCapacityMb > 0 ? $"{s.MaxMemoryCapacityMb / 1024.0:0.#} GB" : "—")}" },
                new() { Designation = "Storage Interface", SlotType = s.PhysicalDisksDetailed.FirstOrDefault()?.BusType ?? "NVMe / SATA", Usage = s.PhysicalDisksDetailed.FirstOrDefault()?.Model ?? "—" }
            };
        }
        GridVolumes.ItemsSource = s.Volumes;
        GridGpus.ItemsSource = s.Gpus;
        GridNetwork.ItemsSource = s.NetworkAdapters;
        GridStartup.ItemsSource = s.StartupItems;
        RefreshProcesses();
        UpdateLiveCpuRam();
    }

    private void RefreshProcesses()
    {
        int selectedPid = (GridProcesses.SelectedItem as ProcessItemInfo)?.Pid ?? -1;
        _processStats = ProcessAndBenchService.SnapshotProcesses();
        TxtProcessStats.Text =
            $"{_processStats.ProcessCount} processes • {_processStats.TotalThreads:N0} threads • {_processStats.TotalHandles:N0} handles • {_processStats.TotalMemoryMb / 1024.0:0.0} GB WS";
        ApplyProcessFilter();
        if (selectedPid > 0)
        {
            var match = _processStats.Processes.FirstOrDefault(x => x.Pid == selectedPid);
            if (match != null) GridProcesses.SelectedItem = match;
        }
    }

    private void ApplyProcessFilter()
    {
        string q = (TxtProcessFilter.Text ?? "").Trim().ToLowerInvariant();
        GridProcesses.ItemsSource = string.IsNullOrEmpty(q)
            ? _processStats.Processes
            : _processStats.Processes.Where(p => p.SearchableText.Contains(q)).ToList();
    }

    private void TxtProcessFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyProcessFilter();

    private void BtnRefreshProcesses_Click(object sender, RoutedEventArgs e) => RefreshProcesses();

    private void BtnOpenProcessFolder_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcesses.SelectedItem is ProcessItemInfo p && !string.IsNullOrWhiteSpace(p.FilePath) && File.Exists(p.FilePath))
        {
            try { Process.Start("explorer.exe", $"/select,\"{p.FilePath}\""); } catch { }
        }
        else
        {
            TxtFooterStatus.Text = "Process path unavailable (protected system process)";
        }
    }

    private void BtnSearchProcessGoogle_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcesses.SelectedItem is ProcessItemInfo p)
        {
            try { Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(p.Name + ".exe process windows")}") { UseShellExecute = true }); } catch { }
        }
    }

    private void BtnKillProcess_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcesses.SelectedItem is not ProcessItemInfo p) return;
        var res = MessageBox.Show(
            $"Terminate process '{p.Name}' (PID: {p.Pid})?\nUnsaved data in that application may be lost.",
            "End Process",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (res != MessageBoxResult.Yes) return;

        try
        {
            using var proc = Process.GetProcessById(p.Pid);
            proc.Kill();
            TxtFooterStatus.Text = $"Terminated: {p.Name} (PID {p.Pid})";
            RefreshProcesses();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "End Process", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnKillProcessTree_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcesses.SelectedItem is not ProcessItemInfo p) return;
        var res = MessageBox.Show(
            $"Terminate process tree for '{p.Name}' (PID: {p.Pid}, {p.ChildCount} child process(es))?\nAll descendant processes will also be stopped.",
            "End Process Tree",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (res != MessageBoxResult.Yes) return;

        int killed = ProcessAndBenchService.KillProcessTree(p.Pid, _processStats.Processes);
        TxtFooterStatus.Text = $"Terminated {killed} process(es) in tree of {p.Name}";
        RefreshProcesses();
    }

    private void BtnSelectParentProcess_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcesses.SelectedItem is not ProcessItemInfo p || p.ParentPid <= 0)
        {
            TxtFooterStatus.Text = "No parent process recorded";
            return;
        }
        var parent = _processStats.Processes.FirstOrDefault(x => x.Pid == p.ParentPid);
        if (parent != null)
        {
            GridProcesses.SelectedItem = parent;
            GridProcesses.ScrollIntoView(parent);
            TxtFooterStatus.Text = $"Selected parent: {parent.Name} (PID {parent.Pid})";
        }
        else
        {
            TxtFooterStatus.Text = $"Parent process PID {p.ParentPid} has already exited";
        }
    }

    private void BtnCopyProcessPid_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcesses.SelectedItem is ProcessItemInfo p && TryCopy(p.Pid.ToString()))
            TxtFooterStatus.Text = $"Copied PID: {p.Pid} ({p.Name})";
    }

    private async void BtnRunBenchmark_Click(object sender, RoutedEventArgs e)
    {
        TxtFooterStatus.Text = "Running fast mini-benchmark (~2 s)...";
        var res = await ProcessAndBenchService.RunMiniBenchmarkAsync();
        TxtFooterStatus.Text = res.Summary;
        MessageBox.Show(res.Summary, "System Inspector — Mini Benchmark", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnExportPngCard_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PNG Image (*.png)|*.png",
            FileName = $"system_card_{_snapshot.ComputerName}_{DateTime.Now:yyyyMMdd}.png"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                ProcessAndBenchService.SaveSpecCardPng(dlg.FileName, _snapshot);
                TxtFooterStatus.Text = $"Saved PNG card: {Path.GetFileName(dlg.FileName)}";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Export PNG", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }

    private void BtnRunAdminCmd_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string cmd)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/k {cmd}",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
                TxtFooterStatus.Text = $"Launched (Admin): {cmd}";
            }
            catch (Exception ex)
            {
                TxtFooterStatus.Text = $"Admin command cancelled: {ex.Message}";
            }
        }
    }

    private void ApplyDriverFilter()
    {
        string q = (TxtDriverFilter.Text ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(q))
        {
            GridDrivers.ItemsSource = _snapshot.Drivers;
            return;
        }
        GridDrivers.ItemsSource = _snapshot.Drivers.Where(d => d.SearchableText.Contains(q)).ToList();
    }

    private void TxtDriverFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyDriverFilter();

    private void BtnOpenDriverFolder_Click(object sender, RoutedEventArgs e)
    {
        if (GridDrivers.SelectedItem is DriverInfo drv && drv.HasOpenablePath && File.Exists(drv.FullFilePath))
        {
            try { Process.Start("explorer.exe", $"/select,\"{drv.FullFilePath}\""); } catch { }
            TxtFooterStatus.Text = $"Opened: {drv.InfPath}";
        }
        else
        {
            try { Process.Start("explorer.exe", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF")); } catch { }
        }
    }

    private void BtnSearchDriverUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (GridDrivers.SelectedItem is DriverInfo drv)
        {
            string q = $"{drv.Provider} {drv.DeviceName} driver download Windows 11";
            try { Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(q)}") { UseShellExecute = true }); } catch { }
        }
    }

    private void BtnLaunchTool_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string cmd)
        {
            try
            {
                Process.Start(new ProcessStartInfo(cmd) { UseShellExecute = true });
                TxtFooterStatus.Text = $"Launched: {cmd}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, cmd, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void BtnCopyOemKey_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_snapshot.OemProductKey))
        {
            TryCopy(_snapshot.OemProductKey);
            TxtFooterStatus.Text = "OEM BIOS product key copied to clipboard";
        }
        else
        {
            TxtFooterStatus.Text = "No MSDM OEM product key found in BIOS";
        }
    }

    private async void BtnScanWifi_Click(object sender, RoutedEventArgs e)
    {
        TxtFooterStatus.Text = "Scanning Wi-Fi networks...";
        var nets = await AdvancedCollectorsService.ScanWifiNetworksAsync();
        GridWifi.ItemsSource = nets;
        TxtFooterStatus.Text = $"Found {nets.Count} Wi-Fi network(s)";
    }

    private void BtnOpenStartupFolder_Click(object sender, RoutedEventArgs e)
    {
        if (GridStartup.SelectedItem is StartupItemInfo item && File.Exists(item.ExecutablePath))
        {
            try { Process.Start("explorer.exe", $"/select,\"{item.ExecutablePath}\""); } catch { }
        }
    }

    private void BtnExportHtml_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "HTML Report (*.html)|*.html",
            FileName = $"system_inspector_{_snapshot.ComputerName}_{DateTime.Now:yyyyMMdd}.html"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                ExportService.ExportHtml(dlg.FileName, _snapshot);
                Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
                TxtFooterStatus.Text = $"Saved HTML: {Path.GetFileName(dlg.FileName)}";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Export HTML", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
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

    private void BtnToggleTheme_Click(object sender, RoutedEventArgs e) => ApplyTheme(!_isLightTheme, save: true);

    private void ApplyTheme(bool isLight, bool save)
    {
        _isLightTheme = isLight;
        var res = System.Windows.Application.Current.Resources;
        if (_isLightTheme)
        {
            res["WindowBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xF1, 0xF5, 0xF9), Color.FromRgb(0xE2, 0xE8, 0xF0), 45);
            res["CardBgGradient"] = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF8, 0xFA, 0xFC), 45);
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
            res["BgTabSelected"] = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgPopup"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["BorderHover"] = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6));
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
            res["BgPopup"] = new SolidColorBrush(Color.FromRgb(0x12, 0x1C, 0x2E));
            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0x25, 0x34, 0x4E));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["BorderHover"] = new SolidColorBrush(Color.FromRgb(0x3A, 0x52, 0x7A));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x2D, 0x45));
            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
            BtnToggleTheme.Content = "◐";
        }
        if (save) SaveThemePreference();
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

        MainTabControl.SelectedIndex = 3;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "09-storage-gpu.png"));

        MainTabControl.SelectedIndex = 4;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "04-drivers.png"));

        MainTabControl.SelectedIndex = 5;
        await Task.Delay(500);
        RefreshProcesses();
        if (GridProcesses.Items.Count > 1) GridProcesses.SelectedIndex = 1;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "06-processes.png"));

        MainTabControl.SelectedIndex = 6;
        GridDiskHealth.ItemsSource = await DiagnosticsService.CheckDiskHealthAsync(_snapshot);
        var ramRes = await DiagnosticsService.RunQuickRamCheckAsync(64);
        TxtRamTestResult.Text = ramRes.Summary;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "08-diagnostics.png"));

        MainTabControl.SelectedIndex = 7;
        GridPorts.ItemsSource = NetworkPortsAndCleanService.GetActiveTcpConnections();
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "07-network-ports.png"));

        MainTabControl.SelectedIndex = 8;
        try { GridWifi.ItemsSource = await AdvancedCollectorsService.ScanWifiNetworksAsync(); } catch { }
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "05-tools-wifi.png"));

        // Global search in action
        TxtSearch.Text = "micron";
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "10-global-search.png"));
        TxtSearch.Text = "";

        // Alternate theme preview (Dark mode if currently light, otherwise Light)
        bool origLight = _isLightTheme;
        ApplyTheme(!origLight, save: false);
        MainTabControl.SelectedIndex = 0;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "11-summary-light.png"));
        ApplyTheme(origLight, save: false);

        _isExiting = true;
        _tray.Dispose();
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
