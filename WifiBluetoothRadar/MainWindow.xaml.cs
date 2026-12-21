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
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using WifiBluetoothRadar.Models;
using WifiBluetoothRadar.Services;
using Clipboard = System.Windows.Clipboard;
using Color = System.Windows.Media.Color;
using MessageBox = System.Windows.MessageBox;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace WifiBluetoothRadar;

public partial class MainWindow : Window
{
    private readonly TrayService _tray = new();
    private readonly DispatcherTimer _walkTimer;
    private readonly DispatcherTimer _btTimer;
    private CurrentConnectionInfo _connection = new();
    private List<WifiNetworkEntry> _networks = new();
    private List<ChannelUsageInfo> _channels24 = new();
    private List<ChannelUsageInfo> _channels5 = new();
    private readonly List<SignalSample> _signalSamples = new();
    private readonly ObservableCollection<WalkCheckpoint> _checkpoints = new();
    private readonly ObservableCollection<PresenceEventEntry> _presenceEvents = new();
    private Dictionary<string, BluetoothDeviceEntry> _btDevices = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _lastWifiKeys = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _lastBtKeys = new(StringComparer.OrdinalIgnoreCase);
    private bool _wifiBaselineCaptured;
    private bool _btBaselineCaptured;
    private WifiProfileDetails? _selectedProfile;
    private bool _showProfilePassword;

    private string _spectrumBand = "2.4 GHz";
    private bool _wifiLiveEnabled = true;
    private bool _btLiveEnabled = true;
    private bool _btScanning;
    private bool _isLightTheme;
    private bool _isExiting;
    private int _walkTickCounter;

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
        TxtHistoryPath.Text = $"Bluetooth log: {BluetoothScannerService.HistoryFilePath}";
        ApplyBtFilter();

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
            _walkTimer?.Stop();
            _btTimer?.Stop();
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

        _walkTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _walkTimer.Tick += async (_, _) =>
        {
            _walkTickCounter++;
            bool doFullWifiRefresh = _wifiLiveEnabled && (_walkTickCounter % 2 == 0 || MainTabControl.SelectedIndex == 2);
            if (doFullWifiRefresh || MainTabControl.SelectedIndex == 2)
            {
                await RefreshWifiAsync(triggerHardwareScan: false);
            }
        };

        _btTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _btTimer.Tick += async (_, _) =>
        {
            if (_btLiveEnabled && MainTabControl.SelectedIndex == 3)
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
        if (CmbLanguage.SelectedValue is string code)
            LocalizationService.SetLanguage(code);
    }

    private void ApplyLanguage()
    {
        TabWifi.Header = LocalizationService.T("TabWifi");
        TabChannels.Header = LocalizationService.T("TabChannels");
        TabWalk.Header = LocalizationService.T("TabWalk");
        TabBluetooth.Header = LocalizationService.T("TabBluetooth");
        TabTools.Header = LocalizationService.T("TabTools");
        BtnGlobalScan.Content = LocalizationService.T("ScanNow");
        BtnTray.Content = LocalizationService.T("Tray");
        BtnMarkSpot.Content = LocalizationService.T("MarkSpot");
        ChkBtAutoSave.Content = LocalizationService.T("AutoSave");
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

        // Track Wi-Fi AP appeared / disappeared events
        var currentWifiKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ap in _networks)
        {
            string k = string.IsNullOrWhiteSpace(ap.Bssid) ? $"{ap.Ssid}_ch{ap.Channel}" : ap.Bssid;
            if (!currentWifiKeys.ContainsKey(k))
                currentWifiKeys[k] = ap.Ssid;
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

        TxtBest24.Text = best24;
        TxtBest5.Text = best5;
        TxtHeaderBadge.Text = $"Wi-Fi: {_networks.Count} AP • BT: {_btDevices.Count} dev";
        TxtLiveSignalBadge.Text = conn.IsConnected
            ? $"Wi-Fi {conn.SignalPercent}% ({conn.RssiDbm} dBm) • BT {_btDevices.Count}"
            : $"Wi-Fi Offline • BT {_btDevices.Count}";
        TxtTimestamp.Text = $"Updated: {DateTime.Now:HH:mm:ss}";

        // Walk test readout + live history sample
        TxtWalkSignalPct.Text = conn.IsConnected ? $"{conn.SignalPercent}%" : "—%";
        TxtWalkRssi.Text = conn.IsConnected ? $"{conn.RssiDbm} dBm" : "— dBm";
        TxtWalkQuality.Text = conn.QualityLabel;
        BarWalkSignal.Value = conn.IsConnected ? conn.SignalPercent : 0;
        TxtWalkSsid.Text = conn.Ssid;
        TxtWalkMeta.Text = $"Band: {conn.Band} • Ch: {(conn.Channel > 0 ? conn.Channel.ToString() : "—")} • BSSID: {conn.Bssid}";
        TxtWalkSpeed.Text = $"Rx: {conn.RxRateMbps} Mbps  •  Tx: {conn.TxRateMbps} Mbps";

        if (conn.IsConnected)
        {
            _signalSamples.Add(new SignalSample
            {
                Timestamp = DateTime.Now,
                SignalPercent = conn.SignalPercent,
                RssiDbm = conn.RssiDbm,
                RxMbps = conn.RxRateMbps
            });
            if (_signalSamples.Count > 60) _signalSamples.RemoveAt(0);
        }
        SignalChart.UpdateSamples(_signalSamples, _isLightTheme);

        // Tools tab connection info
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

        var filtered = _networks.Where(n =>
            (band == "All Bands" || n.Band == band) &&
            (string.IsNullOrEmpty(q) || n.SearchableText.Contains(q))).ToList();
        GridWifi.ItemsSource = filtered;
    }

    private void TxtWifiFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyWifiFilter();
    private void CmbBandFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridWifi != null) ApplyWifiFilter();
    }

    private async void BtnScanWifiNow_Click(object sender, RoutedEventArgs e)
    {
        BtnGlobalScan.IsEnabled = false;
        TxtFooterStatus.Text = "Scanning Wi-Fi spectrum...";
        try
        {
            await RefreshWifiAsync(triggerHardwareScan: true);
            TxtFooterStatus.Text = $"Found {_networks.Count} Wi-Fi access point(s)";
        }
        finally { BtnGlobalScan.IsEnabled = true; }
    }

    private void BtnToggleWifiLive_Click(object sender, RoutedEventArgs e)
    {
        _wifiLiveEnabled = !_wifiLiveEnabled;
        BtnWifiLive.Content = _wifiLiveEnabled ? "● Live" : "⏸ Paused";
    }

    private void BtnShow24Spectrum_Click(object sender, RoutedEventArgs e)
    {
        _spectrumBand = "2.4 GHz";
        BtnBand24.Style = (Style)FindResource("PrimaryButton");
        BtnBand5.Style = (Style)FindResource("ActionButton");
        UpdateChannelViews();
    }

    private void BtnShow5Spectrum_Click(object sender, RoutedEventArgs e)
    {
        _spectrumBand = "5 GHz";
        BtnBand5.Style = (Style)FindResource("PrimaryButton");
        BtnBand24.Style = (Style)FindResource("ActionButton");
        UpdateChannelViews();
    }

    private void BtnMarkSpot_Click(object sender, RoutedEventArgs e)
    {
        string room = string.IsNullOrWhiteSpace(TxtRoomName.Text) ? $"Spot #{_checkpoints.Count + 1}" : TxtRoomName.Text.Trim();
        _checkpoints.Insert(0, new WalkCheckpoint
        {
            Room = room,
            Timestamp = DateTime.Now.ToString("HH:mm:ss"),
            Ssid = _connection.Ssid,
            Channel = _connection.Channel,
            SignalPercent = _connection.SignalPercent,
            RssiDbm = _connection.RssiDbm,
            RxMbps = _connection.RxRateMbps,
            TxMbps = _connection.TxRateMbps,
            Quality = _connection.QualityLabel
        });
        if (_signalSamples.Count > 0)
        {
            _signalSamples[_signalSamples.Count - 1].Label = room;
            SignalChart.UpdateSamples(_signalSamples, _isLightTheme);
        }
        TxtFooterStatus.Text = $"Recorded '{room}': {_connection.SignalPercent}% ({_connection.RssiDbm} dBm)";
    }

    private void CmbWalkInterval_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_walkTimer == null) return;
        if (CmbWalkInterval.SelectedItem is ComboBoxItem item && item.Tag is string tag && int.TryParse(tag, out int ms))
            _walkTimer.Interval = TimeSpan.FromMilliseconds(ms);
    }

    private void BtnWalkClear_Click(object sender, RoutedEventArgs e)
    {
        _signalSamples.Clear();
        SignalChart.UpdateSamples(_signalSamples, _isLightTheme);
    }

    private void BtnClearSpots_Click(object sender, RoutedEventArgs e) => _checkpoints.Clear();

    private async Task RefreshBluetoothAsync(bool issueInquiry)
    {
        if (_btScanning) return;
        _btScanning = true;
        try
        {
            var found = await BluetoothScannerService.ScanAsync(issueInquiry: issueInquiry, includePnp: true);

            // Track Bluetooth device appeared / disappeared events
            var currentBtKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in found)
            {
                string k = (!string.IsNullOrWhiteSpace(d.Address) && d.Address != "PnP") ? d.Address : d.Name;
                if (!currentBtKeys.ContainsKey(k))
                    currentBtKeys[k] = d.Name;
            }
            if (_btBaselineCaptured)
            {
                foreach (var kv in currentBtKeys)
                    if (!_lastBtKeys.ContainsKey(kv.Key))
                        LogPresenceEvent("BT", "+ NEW", kv.Value, kv.Key, "Device appeared");
                foreach (var kv in _lastBtKeys)
                    if (!currentBtKeys.ContainsKey(kv.Key))
                        LogPresenceEvent("BT", "- LOST", kv.Value, kv.Key, "Device left range");
            }
            else if (currentBtKeys.Count > 0)
            {
                _btBaselineCaptured = true;
                LogPresenceEvent("BT", "INIT", $"{currentBtKeys.Count} device(s) detected", "—", "Initial scan baseline");
            }
            _lastBtKeys = currentBtKeys;

            BluetoothScannerService.MergeAndPersist(_btDevices, found, ChkBtAutoSave.IsChecked == true);
            ApplyBtFilter();
            TxtHeaderBadge.Text = $"Wi-Fi: {_networks.Count} AP • BT: {_btDevices.Count} dev";
        }
        finally { _btScanning = false; }
    }

    private void ApplyBtFilter()
    {
        string q = (TxtBtFilter.Text ?? "").Trim().ToLowerInvariant();
        var list = _btDevices.Values
            .Where(d => string.IsNullOrEmpty(q) || d.SearchableText.Contains(q))
            .OrderByDescending(d => d.IsConnected)
            .ThenByDescending(d => d.LastSeen)
            .ToList();
        GridBluetooth.ItemsSource = list;
        if (TxtBtCount != null) TxtBtCount.Text = $"{list.Count} / {_btDevices.Count} BT";
    }

    private void LogPresenceEvent(string source, string eventType, string name, string identifier, string details)
    {
        _presenceEvents.Insert(0, new PresenceEventEntry
        {
            Time = DateTime.Now.ToString("HH:mm:ss"),
            Source = source,
            EventType = eventType,
            Name = name,
            Identifier = identifier,
            Details = details
        });
        while (_presenceEvents.Count > 200) _presenceEvents.RemoveAt(_presenceEvents.Count - 1);
    }

    private void BtnClearEvents_Click(object sender, RoutedEventArgs e) => _presenceEvents.Clear();

    private async void GridProfiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridProfiles.SelectedItem is not SavedWifiProfile prof) return;
        TxtProfileDetails.Text = $"Loading details for '{prof.Name}'...";
        TxtProfilePassword.Text = "…";
        _selectedProfile = await Task.Run(() => WifiScannerService.GetProfileDetails(prof.Name));
        _showProfilePassword = false;
        UpdateProfilePasswordDisplay();
        TxtProfileDetails.Text =
            $"SSID: {_selectedProfile.Name}\n" +
            $"Authentication: {_selectedProfile.Authentication}\n" +
            $"Cipher: {_selectedProfile.Cipher}\n" +
            $"Mode: {_selectedProfile.ConnectionMode}";
    }

    private void UpdateProfilePasswordDisplay()
    {
        if (_selectedProfile == null || !_selectedProfile.HasPassword)
        {
            TxtProfilePassword.Text = "(No key / Open)";
            BtnTogglePassword.Content = "👁 Show";
            return;
        }
        TxtProfilePassword.Text = _showProfilePassword
            ? _selectedProfile.Password
            : new string('•', Math.Max(8, Math.Min(16, _selectedProfile.Password.Length)));
        BtnTogglePassword.Content = _showProfilePassword ? "🙈 Hide" : "👁 Show";
    }

    private void BtnTogglePassword_Click(object sender, RoutedEventArgs e)
    {
        _showProfilePassword = !_showProfilePassword;
        UpdateProfilePasswordDisplay();
    }

    private void BtnCopyPassword_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProfile != null && _selectedProfile.HasPassword && TryCopy(_selectedProfile.Password))
            TxtFooterStatus.Text = $"Copied password for '{_selectedProfile.Name}'";
        else
            TxtFooterStatus.Text = "No saved password to copy for selected profile";
    }

    private void TxtBtFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyBtFilter();

    private void BtnToggleBtLive_Click(object sender, RoutedEventArgs e)
    {
        _btLiveEnabled = !_btLiveEnabled;
        BtnBtLive.Content = _btLiveEnabled ? "● Live" : "⏸ Paused";
    }

    private async void BtnBtScanNow_Click(object sender, RoutedEventArgs e)
    {
        BtnBtScanNow.IsEnabled = false;
        TxtFooterStatus.Text = "Scanning Bluetooth & BLE devices...";
        try
        {
            await RefreshBluetoothAsync(issueInquiry: true);
            TxtFooterStatus.Text = $"Bluetooth scan complete: {_btDevices.Count} unique device(s) logged";
        }
        finally { BtnBtScanNow.IsEnabled = true; }
    }

    private void BtnClearBtLog_Click(object sender, RoutedEventArgs e)
    {
        _btDevices.Clear();
        ApplyBtFilter();
        try { if (File.Exists(BluetoothScannerService.HistoryFilePath)) File.Delete(BluetoothScannerService.HistoryFilePath); } catch { }
        TxtFooterStatus.Text = "Cleared Bluetooth device history log";
    }

    private void BtnCopyBssid_Click(object sender, RoutedEventArgs e)
    {
        if (GridWifi.SelectedItem is WifiNetworkEntry ap && TryCopy(ap.Bssid))
            TxtFooterStatus.Text = $"Copied BSSID: {ap.Bssid}";
    }

    private void BtnSearchVendor_Click(object sender, RoutedEventArgs e)
    {
        if (GridWifi.SelectedItem is WifiNetworkEntry ap)
        {
            string q = !string.IsNullOrWhiteSpace(ap.Vendor) && ap.Vendor != "—" && ap.Vendor != "Randomized / LAA"
                ? $"{ap.Vendor} router specs"
                : $"MAC vendor lookup {ap.Bssid}";
            try { Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(q)}") { UseShellExecute = true }); } catch { }
        }
    }

    private void BtnExportWifiCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"wifi_scan_{DateTime.Now:yyyyMMdd_HHmm}.csv" };
        if (dlg.ShowDialog() != true) return;
        var sb = new StringBuilder();
        sb.AppendLine("SSID,BSSID,Vendor,Band,Channel,SignalPct,RSSI_dBm,RadioType,Security,Overlaps");
        foreach (var n in _networks)
            sb.AppendLine($"\"{n.Ssid}\",\"{n.Bssid}\",\"{n.Vendor}\",\"{n.Band}\",{n.Channel},{n.SignalPercent},{n.RssiDbm},\"{n.RadioType}\",\"{n.Security}\",{n.OverlappingCount}");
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

    private async void BtnPingTest_Click(object sender, RoutedEventArgs e)
    {
        TxtPingResult.Text = "Pinging gateway & 1.1.1.1...";
        double gw = await WifiScannerService.PingHostAsync(_connection.Gateway);
        double cf = await WifiScannerService.PingHostAsync("1.1.1.1");
        string gwText = gw >= 0 ? $"{gw:0} ms" : "n/a";
        string cfText = cf >= 0 ? $"{cf:0} ms" : "offline";
        TxtPingResult.Text = $"Gateway ({_connection.Gateway}): {gwText}   •   Cloudflare (1.1.1.1): {cfText}";
    }

    private void BtnCopyConnInfo_Click(object sender, RoutedEventArgs e)
    {
        if (TryCopy(TxtConnDetails.Text)) TxtFooterStatus.Text = "Copied Wi-Fi connection details";
    }

    private void BtnOpenNetAdapters_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ncpa.cpl") { UseShellExecute = true }); } catch { }
    }

    private void BtnOpenBtSettings_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { }
    }

    private void BtnOpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory); } catch { }
    }

    private void BtnFlushDns_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe", "/k ipconfig /flushdns") { UseShellExecute = true });
        }
        catch { }
    }

    private async void BtnRefreshProfiles_Click(object sender, RoutedEventArgs e)
    {
        GridProfiles.ItemsSource = await Task.Run(() => WifiScannerService.GetSavedProfiles());
    }

    private void BtnToTray_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        ShowInTaskbar = false;
    }

    private void BtnToggleTheme_Click(object sender, RoutedEventArgs e) => ApplyTheme(!_isLightTheme, save: true);

    private void LoadThemePreference()
    {
        try
        {
            if (File.Exists(SettingsPath) && File.ReadAllText(SettingsPath).Contains("theme=light"))
                ApplyTheme(true, save: false);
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
        await Task.Delay(400);
        SavePng(Path.Combine(outDir, "01-wifi-scanner.png"));

        MainTabControl.SelectedIndex = 1;
        await Task.Delay(300);
        SavePng(Path.Combine(outDir, "02-channel-radar.png"));

        MainTabControl.SelectedIndex = 2;
        // Add a few realistic live samples so the walk-test graph renders nicely
        for (int i = 0; i < 6; i++)
        {
            await RefreshWifiAsync(triggerHardwareScan: false);
            await Task.Delay(180);
        }
        BtnMarkSpot_Click(this, new RoutedEventArgs());
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "03-walk-test.png"));

        MainTabControl.SelectedIndex = 3;
        await Task.Delay(600);
        SavePng(Path.Combine(outDir, "04-bluetooth-live.png"));

        MainTabControl.SelectedIndex = 4;
        if (GridProfiles.Items.Count > 0) GridProfiles.SelectedIndex = 0;
        await Task.Delay(1200);
        SavePng(Path.Combine(outDir, "05-wifi-tools.png"));

        bool origLight = _isLightTheme;
        ApplyTheme(!origLight, save: false);
        MainTabControl.SelectedIndex = 1;
        await Task.Delay(250);
        SavePng(Path.Combine(outDir, "06-channel-radar-light.png"));
        ApplyTheme(origLight, save: false);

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
