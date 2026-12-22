using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using WifiBluetoothRadar.Models;
using WifiBluetoothRadar.Services;
using Clipboard = System.Windows.Clipboard;
using Color = System.Windows.Media.Color;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace WifiBluetoothRadar;

public partial class MainWindow : Window
{
    private readonly TrayService _tray = new();
    private WifiBluetoothRadar.Controls.MiniMeterWindow? _hud;
    private SecurityAuditResult? _lastAudit;
    private List<LanDeviceEntry> _lastLan = new();
    private readonly DispatcherTimer _walkTimer;
    private readonly DispatcherTimer _btTimer;
    private CurrentConnectionInfo _connection = new();
    private List<WifiNetworkEntry> _networks = new();
    private List<ChannelUsageInfo> _channels24 = new();
    private List<ChannelUsageInfo> _channels5 = new();
    private List<string> _rogueWarnings = new();
    private readonly List<SignalSample> _signalSamples = new();
    private readonly ObservableCollection<WalkCheckpoint> _checkpoints = new();
    private readonly ObservableCollection<PresenceEventEntry> _presenceEvents = new();
    private Dictionary<string, BluetoothDeviceEntry> _btDevices = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, WifiHistoryRecord> _wifiHistory = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _lastWifiKeys = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _lastBtKeys = new(StringComparer.OrdinalIgnoreCase);

    private bool _wifiBaselineCaptured;
    private bool _btBaselineCaptured;
    private WifiProfileDetails? _selectedProfile;
    private bool _showProfilePassword;
    private string _best24 = "—";
    private string _best5 = "—";
    private string _spectrumBand = "2.4 GHz";
    private bool _wifiLiveEnabled = true;
    private bool _btLiveEnabled = true;
    private bool _audioEnabled;
    private bool _btScanning;
    private bool _isLightTheme;
    private bool _isExiting;
    private int _walkTickCounter;
    private DateTime _lastWeakAlert = DateTime.MinValue;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WifiBluetoothRadar", "settings.ini");

    public MainWindow()
    {
        InitializeComponent();

        CmbLanguage.ItemsSource = LocalizationService.SupportedLanguages;
        CmbLanguage.SelectedValuePath = "Code";
        CmbLanguage.SelectedValue = LocalizationService.CurrentCode;
        ApplyLanguage();
        LocalizationService.LanguageChanged += () => Dispatcher.Invoke(ApplyLanguage);

        GridCheckpoints.ItemsSource = _checkpoints;
        GridEvents.ItemsSource = _presenceEvents;
        _btDevices = BluetoothScannerService.LoadHistoryCsv();
        _wifiHistory = HistoryPersistenceService.LoadWifiHistory();
        foreach (var ev in HistoryPersistenceService.LoadRecentEvents(200))
            _presenceEvents.Add(ev);
        TxtHistoryPath.Text = $"Logs: bt_history.csv • wifi_history.csv • presence_events.csv\nFolder: {AppDomain.CurrentDomain.BaseDirectory}";
        ApplyBtFilter();

        var work = SystemParameters.WorkArea;
        if (Width > work.Width - 20) Width = Math.Max(MinWidth, work.Width - 20);
        if (Height > work.Height - 20) Height = Math.Max(MinHeight, work.Height - 20);

        LoadThemePreference();

        _tray.RestoreRequested += () => Dispatcher.Invoke(() =>
        {
            Show(); ShowInTaskbar = true;
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        });
        _tray.ExitRequested += () => Dispatcher.Invoke(() =>
        {
            _isExiting = true;
            _walkTimer?.Stop();
            _btTimer?.Stop();
            _hud?.Close();
            _tray.Dispose();
            System.Windows.Application.Current.Shutdown();
        });
        Closing += (_, e) =>
        {
            if (!_isExiting) { e.Cancel = true; Hide(); ShowInTaskbar = false; }
        };
        Closed += (_, _) => _tray.Dispose();

        _walkTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _walkTimer.Tick += async (_, _) =>
        {
            _walkTickCounter++;
            if ((_wifiLiveEnabled && _walkTickCounter % 2 == 0) || MainTabControl.SelectedIndex == 2)
                await RefreshWifiAsync(triggerHardwareScan: false);
        };

        _btTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _btTimer.Tick += async (_, _) =>
        {
            if (_btLiveEnabled && MainTabControl.SelectedIndex == 4)
                await RefreshBluetoothAsync(issueInquiry: false);
        };

        Loaded += async (_, _) =>
        {
            await RefreshWifiAsync(triggerHardwareScan: true);
            GridProfiles.ItemsSource = await Task.Run(() => WifiScannerService.GetSavedProfiles());
            await RefreshBluetoothAsync(issueInquiry: false);

            _walkTimer.Start();
            _btTimer.Start();

            var args = Environment.GetCommandLineArgs();
            int capIdx = Array.IndexOf(args, "--capture-screenshots");
            if (capIdx >= 0 && capIdx + 1 < args.Length)
                await CaptureScreenshotsAsync(args[capIdx + 1]);
        };
    }

    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbLanguage.SelectedValue is string code) LocalizationService.SetLanguage(code);
    }

    private void ApplyLanguage()
    {
        TabWifi.Header = LocalizationService.T("TabWifi");
        TabChannels.Header = LocalizationService.T("TabChannels");
        TabWalk.Header = LocalizationService.T("TabWalk");
        TabBluetooth.Header = "Bluetooth / BLE";
        TabTools.Header = LocalizationService.T("TabTools");
        BtnGlobalScan.Content = LocalizationService.T("ScanNow");
        BtnTray.Content = LocalizationService.T("Tray");
        BtnMarkSpot.Content = LocalizationService.T("MarkSpot");
        TxtWifiFilterLabel.Text = LocalizationService.T("SearchLabel");
        RunAuthorPrefix.Text = LocalizationService.T("AuthorPrefix");
        TxtFooterStatus.Text = LocalizationService.T("Ready");
    }

    private async Task RefreshWifiAsync(bool triggerHardwareScan)
    {
        var (conn, nets) = await Task.Run(() => WifiScannerService.ScanAll(triggerHardwareScan));
        _connection = conn;
        _networks = nets;

        var (c24, c5, best24, best5) = WifiScannerService.AnalyzeChannels(_networks);
        _channels24 = c24;
        _channels5 = c5;
        _best24 = best24;
        _best5 = best5;

        // Rogue AP / Evil Twin detection
        _rogueWarnings = ReportAndBackupService.DetectRogueAps(_networks);
        if (_rogueWarnings.Count > 0)
        {
            TxtRogueAp.Text = "⚠ " + string.Join("   |   ", _rogueWarnings.Take(2));
            BannerRogueAp.Visibility = Visibility.Visible;
        }
        else BannerRogueAp.Visibility = Visibility.Collapsed;

        // Presence tracking (+ NEW / - LOST)
        var currentWifiKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ap in _networks)
        {
            string k = string.IsNullOrWhiteSpace(ap.Bssid) ? $"{ap.Ssid}_ch{ap.Channel}" : ap.Bssid;
            if (!currentWifiKeys.ContainsKey(k)) currentWifiKeys[k] = ap.Ssid;
        }
        if (_wifiBaselineCaptured)
        {
            foreach (var kv in currentWifiKeys)
                if (!_lastWifiKeys.ContainsKey(kv.Key))
                {
                    var ap = _networks.FirstOrDefault(x => x.Bssid.Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                    LogPresenceEvent("Wi-Fi", "+ NEW", kv.Value, kv.Key, ap != null ? $"{ap.Band} Ch {ap.Channel} ({ap.RssiDbm} dBm)" : "Appeared");
                }
            foreach (var kv in _lastWifiKeys)
                if (!currentWifiKeys.ContainsKey(kv.Key))
                    LogPresenceEvent("Wi-Fi", "- LOST", kv.Value, kv.Key, "Out of range");
        }
        else if (currentWifiKeys.Count > 0)
        {
            _wifiBaselineCaptured = true;
            LogPresenceEvent("Wi-Fi", "INIT", $"{currentWifiKeys.Count} AP(s) detected", "—", "Initial scan baseline");
        }
        _lastWifiKeys = currentWifiKeys;
        HistoryPersistenceService.MergeAndSaveWifiHistory(_wifiHistory, _networks);

        TxtBest24.Text = best24;
        TxtBest5.Text = best5;
        UpdateDeviceCounters();
        TxtLiveSignalBadge.Text = conn.IsConnected
            ? $"Wi-Fi {conn.SignalPercent}% ({conn.RssiDbm} dBm)"
            : "Wi-Fi Offline";
        TxtTimestamp.Text = $"Updated: {DateTime.Now:HH:mm:ss}";

        // Walk Test readout + Geiger beep
        TxtWalkSignalPct.Text = conn.IsConnected ? $"{conn.SignalPercent}%" : "—%";
        TxtWalkRssi.Text = conn.IsConnected ? $"{conn.RssiDbm} dBm" : "— dBm";
        TxtWalkQuality.Text = conn.QualityLabel;
        BarWalkSignal.Value = conn.IsConnected ? conn.SignalPercent : 0;
        TxtWalkSsid.Text = conn.Ssid;
        TxtWalkMeta.Text = $"Band: {conn.Band} • Ch: {(conn.Channel > 0 ? conn.Channel.ToString() : "—")} • BSSID: {conn.Bssid}";
        TxtWalkSpeed.Text = $"Rx: {conn.RxRateMbps} Mbps  •  Tx: {conn.TxRateMbps} Mbps";

        if (conn.IsConnected)
        {
            _signalSamples.Add(new SignalSample { Timestamp = DateTime.Now, SignalPercent = conn.SignalPercent, RssiDbm = conn.RssiDbm, RxMbps = conn.RxRateMbps });
            if (_signalSamples.Count > 60) _signalSamples.RemoveAt(0);

            if (_audioEnabled && MainTabControl.SelectedIndex == 2)
            {
                int freq = Math.Max(300, Math.Min(1800, 300 + conn.SignalPercent * 14));
                _ = Task.Run(() => { try { Console.Beep(freq, 55); } catch { } });
            }

            if (ChkAlertWeakWifi.IsChecked == true && conn.RssiDbm < -75 && (DateTime.Now - _lastWeakAlert).TotalSeconds > 30)
            {
                _lastWeakAlert = DateTime.Now;
                _tray.ShowAlert("Weak Wi-Fi Signal", $"{conn.Ssid} dropped to {conn.RssiDbm} dBm ({conn.SignalPercent}%)", System.Windows.Forms.ToolTipIcon.Warning);
            }
        }
        SignalChart.UpdateSamples(_signalSamples, _isLightTheme);

        TxtConnDetails.Text =
            $"SSID: {conn.Ssid}\n" +
            $"BSSID (AP MAC): {conn.Bssid}\n" +
            $"Band / Channel: {conn.Band} / Ch {(conn.Channel > 0 ? conn.Channel.ToString() : "—")}\n" +
            $"Signal / RSSI: {conn.SignalPercent}% ({conn.RssiDbm} dBm) — {conn.QualityLabel}\n" +
            $"Link Speed: Rx {conn.RxRateMbps} Mbps • Tx {conn.TxRateMbps} Mbps ({conn.RadioType})\n" +
            $"Adapter: {conn.AdapterDescription}\n" +
            $"Local IP: {conn.IpAddress} • Gateway: {conn.Gateway}\n" +
            $"DNS: {conn.DnsServers}";

        ApplyWifiFilter();
        UpdateChannelViews();
        _tray.Update(conn.Ssid, conn.SignalPercent, conn.RssiDbm, _btDevices.Count);
        _hud?.UpdateStats(conn.Ssid, conn.SignalPercent, conn.RssiDbm, conn.Channel, conn.RxRateMbps, conn.TxRateMbps, _btDevices.Count);
        if (ChkSilentMonitorLog?.IsChecked == true && _walkTickCounter % 10 == 0)
            ProExpansionService.AppendMonitorSample(conn, _networks.Count, _btDevices.Count);
    }

    private void UpdateChannelViews()
    {
        TxtSpectrumTitle.Text = $"Channel Overlap & Spectrum ({_spectrumBand})";
        SpectrumChart.UpdateData(_networks, _spectrumBand, _isLightTheme);
        GridChannels.ItemsSource = _spectrumBand == "2.4 GHz" ? _channels24 : _channels5;
    }

    private void ApplyWifiFilter()
    {
        string q = (TxtWifiFilter.Text ?? "").Trim().ToLowerInvariant();
        string band = (CmbBandFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All Bands";
        GridWifi.ItemsSource = _networks.Where(n =>
            (band == "All Bands" || n.Band == band) &&
            (string.IsNullOrEmpty(q) || n.SearchableText.Contains(q))).ToList();
        if (TxtWifiCount != null)
            TxtWifiCount.Text = $"{GridWifi.Items.Count} / {_networks.Count} AP";
    }

    private void TxtWifiFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyWifiFilter();
    private void CmbBandFilter_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (GridWifi != null) ApplyWifiFilter(); }

    private async void BtnScanWifiNow_Click(object sender, RoutedEventArgs e)
    {
        BtnGlobalScan.IsEnabled = false;
        TxtFooterStatus.Text = "Scanning Wi-Fi spectrum...";
        try { await RefreshWifiAsync(triggerHardwareScan: true); TxtFooterStatus.Text = $"Found {_networks.Count} Wi-Fi access point(s)"; }
        finally { BtnGlobalScan.IsEnabled = true; }
    }

    private void BtnToggleWifiLive_Click(object sender, RoutedEventArgs e)
    {
        _wifiLiveEnabled = !_wifiLiveEnabled;
        BtnWifiLive.Content = _wifiLiveEnabled ? "● Live" : "⏸ Paused";
    }

    private void BtnToggleAudio_Click(object sender, RoutedEventArgs e)
    {
        _audioEnabled = !_audioEnabled;
        BtnAudioBeep.Content = _audioEnabled ? "🔊 Audio" : "🔇 Audio";
    }

    private void BtnShow24Spectrum_Click(object sender, RoutedEventArgs e)
    {
        _spectrumBand = "2.4 GHz";
        BtnBand24.Style = (Style)FindResource("PrimaryButton");
        BtnBand5.Style = (Style)FindResource("ActionButton");
        BtnBand6.Style = (Style)FindResource("ActionButton");
        UpdateChannelViews();
    }

    private void BtnShow5Spectrum_Click(object sender, RoutedEventArgs e)
    {
        _spectrumBand = "5 GHz";
        BtnBand5.Style = (Style)FindResource("PrimaryButton");
        BtnBand24.Style = (Style)FindResource("ActionButton");
        BtnBand6.Style = (Style)FindResource("ActionButton");
        UpdateChannelViews();
    }

    private void BtnShow6Spectrum_Click(object sender, RoutedEventArgs e)
    {
        _spectrumBand = "6 GHz";
        BtnBand6.Style = (Style)FindResource("PrimaryButton");
        BtnBand24.Style = (Style)FindResource("ActionButton");
        BtnBand5.Style = (Style)FindResource("ActionButton");
        UpdateChannelViews();
    }

    private void BtnToggleHud_Click(object sender, RoutedEventArgs e)
    {
        if (_hud == null) _hud = new WifiBluetoothRadar.Controls.MiniMeterWindow();
        if (_hud.IsVisible) _hud.Hide();
        else
        {
            _hud.UpdateStats(_connection.Ssid, _connection.SignalPercent, _connection.RssiDbm, _connection.Channel, _connection.RxRateMbps, _connection.TxRateMbps, _btDevices.Count);
            _hud.Show();
        }
    }

    private async void BtnWalkSpeedTest_Click(object sender, RoutedEventArgs e)
    {
        TxtFooterStatus.Text = "Running quick 8 MB speed test...";
        var res = await ProExpansionService.RunQuickSpeedTestAsync();
        TxtFooterStatus.Text = $"Speed test: {res.Message}";
        MessageBox.Show(res.Message, "Quick Wi-Fi Speed Test", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnRepeaterAdvice_Click(object sender, RoutedEventArgs e)
    {
        string advice = ProExpansionService.AnalyzeRepeaterPlacement(_checkpoints.ToList());
        MessageBox.Show(advice, "Router / Repeater Placement Advisor", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnMarkSpot_Click(object sender, RoutedEventArgs e)
    {
        string room = string.IsNullOrWhiteSpace(TxtRoomName.Text) ? $"Spot #{_checkpoints.Count + 1}" : TxtRoomName.Text.Trim();
        _checkpoints.Insert(0, new WalkCheckpoint
        {
            Room = room, Timestamp = DateTime.Now.ToString("HH:mm:ss"),
            Ssid = _connection.Ssid, Channel = _connection.Channel,
            SignalPercent = _connection.SignalPercent, RssiDbm = _connection.RssiDbm,
            RxMbps = _connection.RxRateMbps, TxMbps = _connection.TxRateMbps,
            Quality = _connection.QualityLabel
        });
        if (_signalSamples.Count > 0) { _signalSamples[_signalSamples.Count - 1].Label = room; SignalChart.UpdateSamples(_signalSamples, _isLightTheme); }
        TxtFooterStatus.Text = $"Recorded '{room}': {_connection.SignalPercent}% ({_connection.RssiDbm} dBm)";
    }

    private void CmbWalkInterval_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_walkTimer != null && CmbWalkInterval.SelectedItem is ComboBoxItem item && item.Tag is string tag && int.TryParse(tag, out int ms))
            _walkTimer.Interval = TimeSpan.FromMilliseconds(ms);
    }

    private void BtnWalkClear_Click(object sender, RoutedEventArgs e) { _signalSamples.Clear(); SignalChart.UpdateSamples(_signalSamples, _isLightTheme); }
    private void BtnClearSpots_Click(object sender, RoutedEventArgs e) => _checkpoints.Clear();

    // HEATMAP
    private void HeatmapCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (HeatmapCanvas.ActualWidth <= 0 || HeatmapCanvas.ActualHeight <= 0) return;
        var pos = e.GetPosition(HeatmapCanvas);
        string lbl = string.IsNullOrWhiteSpace(TxtHeatLabel.Text) ? "" : TxtHeatLabel.Text.Trim();
        HeatmapCanvas.AddPoint(pos.X / HeatmapCanvas.ActualWidth, pos.Y / HeatmapCanvas.ActualHeight, _connection.SignalPercent, _connection.RssiDbm, lbl);
        TxtFooterStatus.Text = $"Pinned '{lbl}': {_connection.SignalPercent}% ({_connection.RssiDbm} dBm) on heatmap";
    }

    private void BtnLoadFloorplan_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
        if (dlg.ShowDialog() == true) HeatmapCanvas.SetFloorplan(dlg.FileName);
    }

    private void BtnClearHeatmapImage_Click(object sender, RoutedEventArgs e) => HeatmapCanvas.ClearImage();
    private void BtnClearHeatmapPins_Click(object sender, RoutedEventArgs e) => HeatmapCanvas.ClearPoints();

    private void BtnSaveHeatmapPng_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "PNG Image (*.png)|*.png", FileName = $"wifi_heatmap_{DateTime.Now:yyyyMMdd_HHmm}.png" };
        if (dlg.ShowDialog() != true) return;
        var rtb = new RenderTargetBitmap(Math.Max(1, (int)HeatmapCanvas.ActualWidth), Math.Max(1, (int)HeatmapCanvas.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        rtb.Render(HeatmapCanvas);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(dlg.FileName);
        enc.Save(fs);
        TxtFooterStatus.Text = $"Saved heatmap PNG: {Path.GetFileName(dlg.FileName)}";
    }

    // BLUETOOTH & BLE AIRTAG SCANNER
    private async Task RefreshBluetoothAsync(bool issueInquiry)
    {
        if (_btScanning) return;
        _btScanning = true;
        try
        {
            var found = await BluetoothScannerService.ScanAsync(issueInquiry: issueInquiry, includePnp: true);
            MergeBtResults(found, "BT");
        }
        finally { _btScanning = false; }
    }

    private async void BtnScanBleBeacons_Click(object sender, RoutedEventArgs e)
    {
        BtnBleScan.IsEnabled = false;
        TxtFooterStatus.Text = "Scanning live BLE beacons (Apple AirTag / Find My, SmartTag, Tile) for 4 s...";
        try
        {
            var beacons = await BleAdvertisementService.ScanBeaconsAsync(4);
            MergeBtResults(beacons, "BLE");
            int trackers = beacons.Count(b => b.DeviceType == "TRACKER");
            TxtFooterStatus.Text = $"BLE scan complete: {beacons.Count} beacon(s) heard" + (trackers > 0 ? $" ({trackers} tracker/AirTag candidate(s)!)" : "");
        }
        finally { BtnBleScan.IsEnabled = true; }
    }

    private void MergeBtResults(List<BluetoothDeviceEntry> found, string sourceTag)
    {
        var currentKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in found)
        {
            string k = (!string.IsNullOrWhiteSpace(d.Address) && d.Address != "PnP") ? d.Address : d.Name;
            if (!currentKeys.ContainsKey(k)) currentKeys[k] = d.Name;
        }
        if (sourceTag == "BT")
        {
            if (_btBaselineCaptured)
            {
                foreach (var kv in currentKeys)
                    if (!_lastBtKeys.ContainsKey(kv.Key))
                    {
                        LogPresenceEvent("BT", "+ NEW", kv.Value, kv.Key, "Device appeared");
                        if (ChkAlertNew.IsChecked == true)
                            _tray.ShowAlert("New Bluetooth Device", $"{kv.Value} ({kv.Key}) entered range");
                    }
                foreach (var kv in _lastBtKeys)
                    if (!currentKeys.ContainsKey(kv.Key))
                        LogPresenceEvent("BT", "- LOST", kv.Value, kv.Key, "Device left range");
            }
            else if (currentKeys.Count > 0)
            {
                _btBaselineCaptured = true;
                LogPresenceEvent("BT", "INIT", $"{currentKeys.Count} device(s) detected", "—", "Initial scan baseline");
            }
            _lastBtKeys = currentKeys;
        }
        else
        {
            foreach (var d in found)
                LogPresenceEvent("BLE", d.DeviceType == "TRACKER" ? "TRACKER" : "+ BLE", d.Name, d.Address, $"{d.DeviceClass} • {d.RssiDisplay}");
        }

        BluetoothScannerService.MergeAndPersist(_btDevices, found, ChkBtAutoSave.IsChecked == true);
        ApplyBtFilter();
        UpdateDeviceCounters();
    }

    private void UpdateDeviceCounters()
    {
        int wifiCount = _networks.Count;
        int btCount = _btDevices.Count;
        if (TxtWifiBadge != null) TxtWifiBadge.Text = $"Wi-Fi: {wifiCount} AP";
        if (TxtBtBadge != null) TxtBtBadge.Text = $"BT / BLE: {btCount}";
        if (TabWifi != null) TabWifi.Header = $"{LocalizationService.T("TabWifi")} ({wifiCount})";
        if (TabBluetooth != null) TabBluetooth.Header = $"Bluetooth / BLE ({btCount})";
    }

    private void ApplyBtFilter()
    {
        string q = (TxtBtFilter.Text ?? "").Trim().ToLowerInvariant();
        var list = _btDevices.Values
            .Where(d => string.IsNullOrEmpty(q) || d.SearchableText.Contains(q))
            .OrderByDescending(d => d.DeviceType == "TRACKER")
            .ThenByDescending(d => d.IsConnected)
            .ThenByDescending(d => d.LastSeen)
            .ToList();
        var aliases = ProExpansionService.LoadAliases();
        foreach (var d in list)
        {
            string key = (!string.IsNullOrWhiteSpace(d.Address) && d.Address != "PnP") ? d.Address : d.Name;
            d.Alias = aliases.TryGetValue(key, out var a) ? a : string.Empty;
        }
        GridBluetooth.ItemsSource = list;
        if (TxtBtCount != null) TxtBtCount.Text = $"{list.Count} / {_btDevices.Count} BT";
    }

    private void TxtBtFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyBtFilter();
    private void BtnToggleBtLive_Click(object sender, RoutedEventArgs e) { _btLiveEnabled = !_btLiveEnabled; BtnBtLive.Content = _btLiveEnabled ? "● Live" : "⏸ Paused"; }

    private async void BtnBtScanNow_Click(object sender, RoutedEventArgs e)
    {
        BtnBtScanNow.IsEnabled = false;
        try { await RefreshBluetoothAsync(issueInquiry: true); TxtFooterStatus.Text = $"Bluetooth scan complete: {_btDevices.Count} device(s)"; }
        finally { BtnBtScanNow.IsEnabled = true; }
    }

    private void BtnClearBtLog_Click(object sender, RoutedEventArgs e)
    {
        _btDevices.Clear();
        ApplyBtFilter();
        try { if (File.Exists(BluetoothScannerService.HistoryFilePath)) File.Delete(BluetoothScannerService.HistoryFilePath); } catch { }
    }

    private void LogPresenceEvent(string source, string eventType, string name, string identifier, string details)
    {
        var ev = new PresenceEventEntry
        {
            Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Source = source,
            EventType = eventType,
            Name = name,
            Identifier = identifier,
            Details = details
        };
        _presenceEvents.Insert(0, ev);
        while (_presenceEvents.Count > 250) _presenceEvents.RemoveAt(_presenceEvents.Count - 1);
        HistoryPersistenceService.AppendEvent(ev);
    }

    private void BtnClearEvents_Click(object sender, RoutedEventArgs e)
    {
        _presenceEvents.Clear();
        HistoryPersistenceService.ClearEventsFile();
    }

    // PROFILES, PASSWORD & QR
    private async void GridProfiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridProfiles.SelectedItem is not SavedWifiProfile prof) return;
        TxtProfileDetails.Text = $"Loading details for '{prof.Name}'...";
        TxtProfilePassword.Text = "…";
        _selectedProfile = await Task.Run(() => WifiScannerService.GetProfileDetails(prof.Name));
        _showProfilePassword = false;
        UpdateProfilePasswordDisplay();
        TxtProfileDetails.Text = $"SSID: {_selectedProfile.Name}\nAuth: {_selectedProfile.Authentication} • Cipher: {_selectedProfile.Cipher} • Mode: {_selectedProfile.ConnectionMode}";
    }

    private void UpdateProfilePasswordDisplay()
    {
        if (_selectedProfile == null || !_selectedProfile.HasPassword)
        {
            TxtProfilePassword.Text = "(No key / Open)";
            BtnTogglePassword.Content = "👁 Show";
            return;
        }
        TxtProfilePassword.Text = _showProfilePassword ? _selectedProfile.Password : new string('•', Math.Max(8, Math.Min(16, _selectedProfile.Password.Length)));
        BtnTogglePassword.Content = _showProfilePassword ? "🙈 Hide" : "👁 Show";
    }

    private void BtnTogglePassword_Click(object sender, RoutedEventArgs e) { _showProfilePassword = !_showProfilePassword; UpdateProfilePasswordDisplay(); }

    private void BtnCopyPassword_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProfile != null && _selectedProfile.HasPassword && TryCopy(_selectedProfile.Password))
            TxtFooterStatus.Text = $"Copied password for '{_selectedProfile.Name}'";
    }

    private void BtnShowQr_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProfile == null) { MessageBox.Show("Select a saved Wi-Fi profile first.", "QR Code", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        string payload = QrCodeService.BuildWifiPayload(_selectedProfile.Name, _selectedProfile.Password, _selectedProfile.Authentication);
        var win = new Window
        {
            Title = $"Wi-Fi QR Code — {_selectedProfile.Name}",
            Width = 340, Height = 390, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
            Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A))
        };
        var panel = new StackPanel { Margin = new Thickness(18), HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        panel.Children.Add(new TextBlock { Text = _selectedProfile.Name, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = System.Windows.Media.Brushes.White, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) });
        panel.Children.Add(QrCodeService.BuildQrVisual(payload, 6));
        panel.Children.Add(new TextBlock { Text = "Scan with your phone camera to join this Wi-Fi.", FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) });
        win.Content = panel;
        win.ShowDialog();
    }

    // STABILITY PING (JITTER & PACKET LOSS)
    private async void BtnPingTest_Click(object sender, RoutedEventArgs e)
    {
        TxtPingResult.Text = "Running 5-packet stability test (Gateway vs 1.1.1.1)...";
        var gw = await RunStabilityPingAsync(_connection.Gateway);
        var cf = await RunStabilityPingAsync("1.1.1.1");
        TxtPingResult.Text = $"Gateway ({_connection.Gateway}): avg {gw.Avg} • jitter {gw.Jitter} • loss {gw.Loss}%\nCloudflare (1.1.1.1): avg {cf.Avg} • jitter {cf.Jitter} • loss {cf.Loss}%";
    }

    private static async Task<(string Avg, string Jitter, int Loss)> RunStabilityPingAsync(string host)
    {
        var rtts = new List<double>();
        int sent = 5;
        for (int i = 0; i < sent; i++)
        {
            double ms = await WifiScannerService.PingHostAsync(host);
            if (ms >= 0) rtts.Add(ms);
            await Task.Delay(80);
        }
        int loss = (int)Math.Round((sent - rtts.Count) * 100.0 / sent);
        if (rtts.Count == 0) return ("n/a", "n/a", 100);
        double avg = rtts.Average();
        double jitter = rtts.Count > 1 ? Enumerable.Range(1, rtts.Count - 1).Average(i => Math.Abs(rtts[i] - rtts[i - 1])) : 0;
        return ($"{avg:0.0} ms", $"{jitter:0.0} ms", loss);
    }

    // EXPORTS & BACKUP
    private void BtnExportHtmlReport_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "HTML Report (*.html)|*.html", FileName = $"wifi_bt_report_{DateTime.Now:yyyyMMdd_HHmm}.html" };
        if (dlg.ShowDialog() != true) return;
        ReportAndBackupService.ExportHtmlReport(dlg.FileName, _connection, _networks, _checkpoints.ToList(), _btDevices.Values.ToList(), _best24, _best5, _rogueWarnings);
        try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
        TxtFooterStatus.Text = $"Saved HTML report: {Path.GetFileName(dlg.FileName)}";
    }

    private void BtnBackupProfiles_Click(object sender, RoutedEventArgs e)
    {
        string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"wifi_profiles_backup_{DateTime.Now:yyyyMMdd_HHmm}");
        int count = ReportAndBackupService.BackupAllWifiProfiles(folder);
        TxtFooterStatus.Text = $"Backed up {count} Wi-Fi profile(s) to {Path.GetFileName(folder)}";
        try { Process.Start("explorer.exe", folder); } catch { }
    }

    private void BtnRestoreProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Wi-Fi Profile XML (*.xml)|*.xml" };
        if (dlg.ShowDialog() != true) return;
        bool ok = ReportAndBackupService.RestoreWifiProfile(dlg.FileName);
        MessageBox.Show(ok ? "Profile restored successfully!" : "Could not restore profile.", "Restore Wi-Fi Profile", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        if (ok) BtnRefreshProfiles_Click(sender, e);
    }

    private void BtnCopyBssid_Click(object sender, RoutedEventArgs e) { if (GridWifi.SelectedItem is WifiNetworkEntry ap && TryCopy(ap.Bssid)) TxtFooterStatus.Text = $"Copied BSSID: {ap.Bssid}"; }

    private void BtnSearchVendor_Click(object sender, RoutedEventArgs e)
    {
        if (GridWifi.SelectedItem is WifiNetworkEntry ap)
        {
            string q = !string.IsNullOrWhiteSpace(ap.Vendor) && ap.Vendor != "—" && ap.Vendor != "Randomized / LAA" ? $"{ap.Vendor} router specs" : $"MAC vendor lookup {ap.Bssid}";
            try { Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(q)}") { UseShellExecute = true }); } catch { }
        }
    }

    private void BtnExportWifiCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"wifi_scan_{DateTime.Now:yyyyMMdd_HHmm}.csv" };
        if (dlg.ShowDialog() != true) return;
        var sb = new StringBuilder();
        sb.AppendLine("SSID,BSSID,Vendor,Band,Channel,SignalPct,RSSI_dBm,RadioType,Security,Overlaps");
        foreach (var n in _networks) sb.AppendLine($"\"{n.Ssid}\",\"{n.Bssid}\",\"{n.Vendor}\",\"{n.Band}\",{n.Channel},{n.SignalPercent},{n.RssiDbm},\"{n.RadioType}\",\"{n.Security}\",{n.OverlappingCount}");
        File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
        TxtFooterStatus.Text = $"Saved Wi-Fi CSV: {Path.GetFileName(dlg.FileName)}";
    }

    private void BtnExportBtCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"bt_devices_{DateTime.Now:yyyyMMdd_HHmm}.csv" };
        if (dlg.ShowDialog() != true) return;
        BluetoothScannerService.SaveHistoryCsv(dlg.FileName, _btDevices.Values.ToList());
        TxtFooterStatus.Text = $"Saved Bluetooth CSV: {Path.GetFileName(dlg.FileName)}";
    }

    private void BtnCopyConnInfo_Click(object sender, RoutedEventArgs e) { if (TryCopy(TxtConnDetails.Text)) TxtFooterStatus.Text = "Copied Wi-Fi connection details"; }
    private void BtnOpenNetAdapters_Click(object sender, RoutedEventArgs e) { try { Process.Start(new ProcessStartInfo("ncpa.cpl") { UseShellExecute = true }); } catch { } }
    private void BtnOpenBtSettings_Click(object sender, RoutedEventArgs e) { try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { } }
    private void BtnOpenLogFolder_Click(object sender, RoutedEventArgs e) { try { Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory); } catch { } }
    private void BtnFlushDns_Click(object sender, RoutedEventArgs e) { try { Process.Start(new ProcessStartInfo("cmd.exe", "/k ipconfig /flushdns") { UseShellExecute = true }); } catch { } }
    private async void BtnRefreshProfiles_Click(object sender, RoutedEventArgs e) => GridProfiles.ItemsSource = await Task.Run(() => WifiScannerService.GetSavedProfiles());

    // SECURITY AUDIT PRO & LAN ARP
    private async Task RunSecurityAuditAsync()
    {
        TxtFooterStatus.Text = "Running full pro security audit (encryption, ports, ARP guard, DNS, TLS, profiles)...";
        WifiProfileDetails? activeProfile = null;
        if (_connection.IsConnected && !string.IsNullOrWhiteSpace(_connection.ProfileName) && _connection.ProfileName != "—")
            activeProfile = await Task.Run(() => WifiScannerService.GetProfileDetails(_connection.ProfileName));

        var res = SecurityAuditService.RunAudit(_connection, _networks, activeProfile, _rogueWarnings);

        var lan = await SecurityAuditService.GetLanArpDevicesAsync();
        var trusted = SecurityProService.LoadTrustedMacs();
        var auditAliases = ProExpansionService.LoadAliases();
        foreach (var d in lan)
        {
            d.Type = trusted.Contains(d.MacAddress) ? "Trusted ✓" : d.Type;
            d.Alias = auditAliases.TryGetValue(d.MacAddress, out var a) ? a : string.Empty;
        }
        _lastLan = lan;

        res.Findings.Add(SecurityProService.CheckGatewayMacPin(_connection.Gateway, lan));
        res.Findings.AddRange(await SecurityProService.AuditGatewayPortsAsync(_connection.Gateway));
        res.Findings.Add(await SecurityProService.BenchmarkDnsAsync(_connection.DnsServers));
        res.Findings.Add(await SecurityProService.CheckWindowsFirewallAsync());
        res.Findings.Add(await SecurityProService.CheckRouterTlsAsync(_connection.Gateway));

        var profiles = await Task.Run(() => WifiScannerService.GetSavedProfiles());
        res.Findings.Add(await SecurityProService.AuditAllSavedProfilesAsync(profiles));

        SecurityProService.RecordScoreHistory(res.Score, res.Grade, _connection.Ssid);
        _lastAudit = res;

        TxtSecScore.Text = $"{res.Score} / 100";
        TxtSecGrade.Text = $"Security Grade: {res.Grade}";
        TxtSecSummary.Text = $"{res.Findings.Count(f => f.Status == "PASS")} passed • {res.Findings.Count(f => f.Status == "WARN")} warn • {res.Findings.Count(f => f.Status == "FAIL")} critical • {lan.Count} LAN dev";
        GridSecurityFindings.ItemsSource = res.Findings;
        GridLanDevices.ItemsSource = lan;
        TxtLanHeader.Text = $"Local Network Devices — ARP Table ({lan.Count} device(s), {trusted.Count} trusted)";
        TxtFooterStatus.Text = $"Pro Security Audit complete: {res.Score}/100 ({res.Grade})";
    }

    private async Task RefreshLanArpAsync()
    {
        var lan = await SecurityAuditService.GetLanArpDevicesAsync();
        var trusted = SecurityProService.LoadTrustedMacs();
        var aliases = ProExpansionService.LoadAliases();
        foreach (var d in lan)
        {
            d.Type = trusted.Contains(d.MacAddress) ? "Trusted ✓" : d.Type;
            d.Alias = aliases.TryGetValue(d.MacAddress, out var a) ? a : string.Empty;
        }
        _lastLan = lan;
        GridLanDevices.ItemsSource = lan;
        TxtLanHeader.Text = $"Local Network Devices — ARP Table ({lan.Count} device(s), {trusted.Count} trusted)";
    }

    private void BtnTagBtDevice_Click(object sender, RoutedEventArgs e)
    {
        if (GridBluetooth.SelectedItem is not BluetoothDeviceEntry dev) return;
        string key = (!string.IsNullOrWhiteSpace(dev.Address) && dev.Address != "PnP") ? dev.Address : dev.Name;
        string? newAlias = PromptForAlias(dev.Name, key, dev.Alias);
        if (newAlias == null) return;
        ProExpansionService.SaveAlias(key, newAlias);
        dev.Alias = newAlias;
        GridBluetooth.Items.Refresh();
        TxtFooterStatus.Text = string.IsNullOrWhiteSpace(newAlias) ? $"Removed tag for {dev.Name}" : $"Tagged {dev.Name} → '{newAlias}'";
    }

    private void BtnTagLanDevice_Click(object sender, RoutedEventArgs e)
    {
        if (GridLanDevices.SelectedItem is not LanDeviceEntry dev) return;
        string? newAlias = PromptForAlias(dev.IpAddress, dev.MacAddress, dev.Alias);
        if (newAlias == null) return;
        ProExpansionService.SaveAlias(dev.MacAddress, newAlias);
        dev.Alias = newAlias;
        GridLanDevices.Items.Refresh();
        TxtFooterStatus.Text = string.IsNullOrWhiteSpace(newAlias) ? $"Removed tag for {dev.MacAddress}" : $"Tagged {dev.IpAddress} → '{newAlias}'";
    }

    private string? PromptForAlias(string displayName, string key, string currentAlias)
    {
        string? result = null;
        var win = new Window
        {
            Title = "Custom Device Label / Tag",
            Width = 360, Height = 175, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
            Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A))
        };
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock
        {
            Text = $"{displayName}  ({key})",
            FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = System.Windows.Media.Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 0, 8)
        });
        var tb = new System.Windows.Controls.TextBox
        {
            Text = currentAlias,
            FontSize = 13, Padding = new Thickness(8, 5, 8, 5),
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)),
            Foreground = System.Windows.Media.Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
            BorderThickness = new Thickness(1)
        };
        sp.Children.Add(tb);
        var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var ok = new System.Windows.Controls.Button { Content = "Save Tag", IsDefault = true, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 0), Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)), Foreground = System.Windows.Media.Brushes.White, BorderThickness = new Thickness(0) };
        var cancel = new System.Windows.Controls.Button { Content = "Cancel", IsCancel = true, Padding = new Thickness(10, 5, 10, 5), Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)), Foreground = System.Windows.Media.Brushes.White, BorderThickness = new Thickness(0) };
        ok.Click += (_, _) => { result = tb.Text.Trim(); win.DialogResult = true; };
        btns.Children.Add(ok);
        btns.Children.Add(cancel);
        sp.Children.Add(btns);
        win.Content = sp;
        win.Loaded += (_, _) => { tb.Focus(); tb.SelectAll(); };
        return win.ShowDialog() == true ? result : null;
    }

    private void BtnTrustLanDevice_Click(object sender, RoutedEventArgs e)
    {
        if (GridLanDevices.SelectedItem is not LanDeviceEntry dev) return;
        SecurityProService.TrustMac(dev.MacAddress);
        dev.Type = "Trusted ✓";
        GridLanDevices.Items.Refresh();
        TxtFooterStatus.Text = $"Marked {dev.IpAddress} ({dev.MacAddress}) as Trusted ✓";
    }

    private void BtnGenPassword_Click(object sender, RoutedEventArgs e)
    {
        string pw = SecurityProService.GenerateStrongPassword(20);
        TryCopy(pw);
        TxtFooterStatus.Text = "Generated strong 20-char password & copied to clipboard!";
        MessageBox.Show($"Strong Password (copied to clipboard):\n\n{pw}\n\nGenerated locally with CSPRNG.", "Password Generator", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnExportSecurityReport_Click(object sender, RoutedEventArgs e)
    {
        if (_lastAudit == null) { MessageBox.Show("Run the Security Audit first.", "Export Report", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var dlg = new SaveFileDialog { Filter = "HTML Report (*.html)|*.html", FileName = $"security_audit_{DateTime.Now:yyyyMMdd_HHmm}.html" };
        if (dlg.ShowDialog() != true) return;
        SecurityProService.ExportSecurityReportHtml(dlg.FileName, _lastAudit, _connection, _lastLan);
        try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
        TxtFooterStatus.Text = $"Saved Security Report: {Path.GetFileName(dlg.FileName)}";
    }

    private async void BtnRunSecurityAudit_Click(object sender, RoutedEventArgs e) => await RunSecurityAuditAsync();
    private async void BtnRefreshLanArp_Click(object sender, RoutedEventArgs e) => await RefreshLanArpAsync();
    private void BtnToTray_Click(object sender, RoutedEventArgs e) { Hide(); ShowInTaskbar = false; }
    private void BtnToggleTheme_Click(object sender, RoutedEventArgs e) => ApplyTheme(!_isLightTheme, save: true);

    private void LoadThemePreference()
    {
        try { if (File.Exists(SettingsPath) && File.ReadAllText(SettingsPath).Contains("theme=light")) ApplyTheme(true, save: false); } catch { }
    }

    private void SaveThemePreference()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!); File.WriteAllText(SettingsPath, _isLightTheme ? "theme=light" : "theme=dark"); } catch { }
    }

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
        SpectrumChart.UpdateData(_networks, _spectrumBand, _isLightTheme);
        SignalChart.UpdateSamples(_signalSamples, _isLightTheme);
        HeatmapCanvas.SetTheme(_isLightTheme);
        if (save) SaveThemePreference();
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
        e.Handled = true;
    }

    private static bool TryCopy(string text) { try { Clipboard.SetText(text); return true; } catch { return false; } }

    private async Task CaptureScreenshotsAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        await Task.Delay(400);
        SavePng(Path.Combine(outDir, "01-wifi-scanner.png"));

        MainTabControl.SelectedIndex = 1;
        await Task.Delay(300);
        SavePng(Path.Combine(outDir, "02-channel-radar.png"));

        MainTabControl.SelectedIndex = 2;
        for (int i = 0; i < 4; i++) { await RefreshWifiAsync(triggerHardwareScan: false); await Task.Delay(150); }
        BtnMarkSpot_Click(this, new RoutedEventArgs());
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "03-walk-test.png"));

        MainTabControl.SelectedIndex = 3;
        HeatmapCanvas.AddPoint(0.25, 0.35, 92, -52, "Router / Salon");
        HeatmapCanvas.AddPoint(0.58, 0.42, 68, -69, "Korytarz");
        HeatmapCanvas.AddPoint(0.82, 0.72, 41, -82, "Sypialnia");
        await Task.Delay(300);
        SavePng(Path.Combine(outDir, "07-heatmap.png"));

        MainTabControl.SelectedIndex = 4;
        await Task.Delay(600);
        SavePng(Path.Combine(outDir, "04-bluetooth-live.png"));

        MainTabControl.SelectedIndex = 5;
        await RunSecurityAuditAsync();
        await Task.Delay(350);
        SavePng(Path.Combine(outDir, "09-security-audit.png"));

        MainTabControl.SelectedIndex = 6;
        if (GridProfiles.Items.Count > 0) GridProfiles.SelectedIndex = 0;
        await Task.Delay(1000);
        SavePng(Path.Combine(outDir, "05-wifi-tools.png"));

        // Narrow window responsiveness audit (960x620)
        Width = 960; Height = 620;
        MainTabControl.SelectedIndex = 4;
        await Task.Delay(400);
        SavePng(Path.Combine(outDir, "08-narrow-960px.png"));

        _isExiting = true;
        _tray.Dispose();
        System.Windows.Application.Current.Shutdown();
    }

    private void SavePng(string path)
    {
        UpdateLayout();
        Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
        var rtb = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
        rtb.Render(this);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
