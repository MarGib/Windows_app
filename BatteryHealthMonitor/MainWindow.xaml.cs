using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using BatteryHealthMonitor.Controls;
using BatteryHealthMonitor.Models;
using BatteryHealthMonitor.Services;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;

namespace BatteryHealthMonitor;

public partial class MainWindow : Window
{
    private const int MaxLiveSamples = 40;

    private readonly BatteryTelemetryService _telemetryService = new();
    private readonly BatteryReportService _reportService = new();
    private readonly RuntimePredictionService _predictionService = new();
    private readonly TrayIconService _trayService = new();
    private readonly DispatcherTimer _timer;
    private readonly List<PowerSample> _liveSamples = new();

    private SystemPowerSummary _currentSummary = new();
    private BatteryReportData _currentReport = new();
    private HealthAssessment _currentAssessment = new();
    private bool _demoMode;
    private bool _isExiting;
    private string _lastAutoQuery = string.Empty;

    public MainWindow()
    {
        InitializeComponent();

        // Auto-fit window cleanly inside current screen work area (never clips on HiDPI laptops)
        var work = SystemParameters.WorkArea;
        if (Width > work.Width - 20) Width = Math.Max(MinWidth, work.Width - 20);
        if (Height > work.Height - 20) Height = Math.Max(MinHeight, work.Height - 20);

        // Populate 10-language selector (+ any external lang/*.lang files) and pre-select OS language
        CmbLanguage.ItemsSource = LocalizationService.SupportedLanguages;
        CmbLanguage.SelectedValuePath = "Code";
        CmbLanguage.SelectedValue = LocalizationService.CurrentCode;

        ApplyLanguage();
        LocalizationService.LanguageChanged += () => Dispatcher.Invoke(() =>
        {
            ApplyLanguage();
            _lastAutoQuery = string.Empty;
            if (!string.IsNullOrEmpty(_currentSummary.DeviceIdentity.ProductName))
            {
                string autoQ = BuildLocalizedSearchQuery(_currentSummary.DeviceIdentity, _currentSummary.Batteries.FirstOrDefault());
                TxtReplacementQuery.Text = autoQ;
                _lastAutoQuery = autoQ;
            }
            UpdateUi();
            _trayService.Update(_currentSummary, _currentAssessment);
        });

        _trayService.RestoreRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _trayService.RefreshRequested += () => Dispatcher.Invoke(async () =>
        {
            RefreshTelemetry();
            await LoadReportAsync();
        });
        _trayService.CopyBatteryModelRequested += () => Dispatcher.Invoke(CopyBatteryModel);
        _trayService.SearchReplacementRequested += () => Dispatcher.Invoke(SearchReplacement);
        _trayService.DemoToggleRequested += () => Dispatcher.Invoke(ToggleDemoMode);
        _trayService.ExitRequested += () => Dispatcher.Invoke(ExitApplication);

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _timer.Tick += (_, _) => RefreshTelemetry();

        Loaded += async (_, _) =>
        {
            var args = Environment.GetCommandLineArgs();
            int langIdx = Array.IndexOf(args, "--lang");
            if (langIdx >= 0 && langIdx + 1 < args.Length)
            {
                string code = args[langIdx + 1];
                LocalizationService.SetLanguage(code);
                CmbLanguage.SelectedValue = LocalizationService.CurrentCode;
                ApplyLanguage();
            }

            int capIdx = Array.IndexOf(args, "--capture-screenshots");
            if (capIdx >= 0 && capIdx + 1 < args.Length)
            {
                await CaptureScreenshotsAsync(args[capIdx + 1]);
                return;
            }
            int lightIdx = Array.IndexOf(args, "--capture-light");
            if (lightIdx >= 0 && lightIdx + 1 < args.Length)
            {
                await CaptureLightScreenshotAsync(args[lightIdx + 1]);
                return;
            }

            RefreshTelemetry();
            await LoadReportAsync();
            _timer.Start();
        };

        Closing += MainWindow_Closing;
        Closed += (_, _) => _trayService.Dispose();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (!_isExiting)
        {
            e.Cancel = true;
            HideToTray();
        }
    }

    private void HideToTray()
    {
        Hide();
        ShowInTaskbar = false;
        _trayService.ShowMinimizeHintOnce();
    }

    private void RestoreFromTray()
    {
        Show();
        ShowInTaskbar = true;
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        _timer.Stop();
        _trayService.Dispose();
        System.Windows.Application.Current.Shutdown();
    }

    private void BtnMinimizeTray_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch { }
        e.Handled = true;
    }

    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbLanguage.SelectedValue is string code)
            LocalizationService.SetLanguage(code);
    }

    private void ApplyLanguage()
    {
        Title = LocalizationService.T("WindowTitle");
        TxtAppTitle.Text = LocalizationService.T("AppTitle");
        BtnExportCsv.Content = "CSV";
        BtnMinimizeTray.Content = LocalizationService.T("ToTray");
        BtnRefresh.Content = LocalizationService.T("Refresh");

        TabOverview.Header = LocalizationService.T("TabOverview");
        TabRuntime.Header = LocalizationService.T("TabRuntime");
        TabHistory.Header = LocalizationService.T("TabHistory");
        TabDetails.Header = LocalizationService.T("TabDetails");
        TabTips.Header = LocalizationService.T("TabTips");

        TxtHealthTitle.Text = LocalizationService.T("HealthTitle");
        TxtChargeTitle.Text = LocalizationService.T("ChargeTitle");
        TxtWearTitle.Text = LocalizationService.T("WearTitle");
        TxtCapacityTitle.Text = LocalizationService.T("CapacityTitle");
        TxtPowerVoltTempTitle.Text = LocalizationService.T("PowerVoltTempTitle");
        TxtLookupTitle.Text = LocalizationService.T("LookupTitle");
        BtnCopyField.Content = LocalizationService.T("CopyField");
        BtnCopyAll.Content = LocalizationService.T("CopyAll");
        BtnSearchGoogle.Content = LocalizationService.T("SearchGoogle");
        TxtOverallScoreTitle.Text = LocalizationService.T("OverallScore");
        TxtLiveChartTitle.Text = LocalizationService.T("LiveChartTitle");
        TxtFooterStatus.Text = LocalizationService.T("FooterReady");
        RunAuthorPrefix.Text = LocalizationService.T("AuthorPrefix");
    }

    private static string BuildLocalizedSearchQuery(DeviceIdentityInfo id, BatteryDeviceInfo? bat)
    {
        var terms = new List<string>();
        if (!string.IsNullOrWhiteSpace(id.Manufacturer) && id.Manufacturer != "Nieznany")
            terms.Add(id.Manufacturer.Trim());
        if (!string.IsNullOrWhiteSpace(id.SystemFamily))
            terms.Add(id.SystemFamily.Trim());
        else if (!string.IsNullOrWhiteSpace(id.ProductName) && id.ProductName != "Nieznany")
            terms.Add(id.ProductName.Trim());
        if (bat != null && !string.IsNullOrWhiteSpace(bat.BestModelIdentifier))
        {
            string cleanModel = bat.BestModelIdentifier.ReplaceIgnoreCase(" (Demo)", "").Trim();
            if (!string.IsNullOrWhiteSpace(cleanModel))
                terms.Add(cleanModel);
        }
        terms.Add(LocalizationService.T("SearchKeyword"));
        return string.Join(" ", terms.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private bool _isCapturingScreenshots;

    private async Task CaptureLightScreenshotAsync(string outputPath)
    {
        _isCapturingScreenshots = true;
        _demoMode = true;
        _trayService.SetDemoChecked(true);
        ApplyTheme(isLight: true);

        var baseTime = DateTime.Now.AddSeconds(-54);
        for (int i = 0; i < 18; i++)
        {
            _currentSummary = _telemetryService.CreateDemoSnapshot();
            _currentSummary.CapturedAt = baseTime.AddSeconds(i * 3);
            _currentAssessment = _predictionService.Evaluate(_currentSummary, _currentReport);
            RecordLiveSample(_currentSummary);
        }
        await LoadReportAsync();
        UpdateUi();
        await Task.Delay(750);
        UpdateLayout();
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
        SaveWindowPng(outputPath);
        ExitApplication();
    }

    private async Task CaptureScreenshotsAsync(string outputDir)
    {
        _isCapturingScreenshots = true;
        Directory.CreateDirectory(outputDir);
        _demoMode = true;
        _trayService.SetDemoChecked(true);

        // Generate a smooth series of live power samples spaced 3 s apart
        var baseTime = DateTime.Now.AddSeconds(-54);
        for (int i = 0; i < 18; i++)
        {
            _currentSummary = _telemetryService.CreateDemoSnapshot();
            _currentSummary.CapturedAt = baseTime.AddSeconds(i * 3);
            _currentAssessment = _predictionService.Evaluate(_currentSummary, _currentReport);
            RecordLiveSample(_currentSummary);
        }
        await LoadReportAsync();
        UpdateUi();

        // Wait for startup & ring gauge animations to complete
        await Task.Delay(750);

        var captures = new (int TabIndex, string FileName)[]
        {
            (0, "01-przeglad.png"),
            (1, "02-czas-pracy.png"),
            (2, "03-historia.png"),
            (3, "04-szczegoly.png")
        };

        foreach (var (tabIndex, fileName) in captures)
        {
            MainTabControl.SelectedIndex = tabIndex;
            if (MainTabControl.Template?.FindName("PART_SelectedContentHost", MainTabControl) is FrameworkElement host)
            {
                host.BeginAnimation(OpacityProperty, null);
                host.Opacity = 1.0;
                if (host.RenderTransform is TranslateTransform tt && !tt.IsFrozen)
                {
                    tt.BeginAnimation(TranslateTransform.YProperty, null);
                    tt.Y = 0;
                }
            }
            UpdateLayout();
            await Task.Delay(320);
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);

            SaveWindowPng(Path.Combine(outputDir, fileName));
        }

        ExitApplication();
    }

    private void SaveWindowPng(string path)
    {
        double dpiX = 96.0;
        double dpiY = 96.0;
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
        {
            dpiX = 96.0 * source.CompositionTarget.TransformToDevice.M11;
            dpiY = 96.0 * source.CompositionTarget.TransformToDevice.M22;
        }

        int width = Math.Max(1, (int)Math.Ceiling(ActualWidth * dpiX / 96.0));
        int height = Math.Max(1, (int)Math.Ceiling(ActualHeight * dpiY / 96.0));

        var rtb = new RenderTargetBitmap(width, height, dpiX, dpiY, PixelFormats.Pbgra32);
        rtb.Render(this);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    private void MainTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != MainTabControl || _isCapturingScreenshots) return;
        if (MainTabControl.Template?.FindName("PART_SelectedContentHost", MainTabControl) is FrameworkElement host)
        {
            var fade = new DoubleAnimation(0.05, 1.0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            };
            host.Opacity = 1.0;
            host.BeginAnimation(OpacityProperty, fade);

            if (host.RenderTransform is not TranslateTransform tt || tt.IsFrozen)
            {
                tt = new TranslateTransform(0, 0);
                host.RenderTransform = tt;
            }
            var slide = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            };
            tt.Y = 0;
            tt.BeginAnimation(TranslateTransform.YProperty, slide);
        }
    }

    private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
    {
        _lastAutoQuery = string.Empty;
        RefreshTelemetry();
        await LoadReportAsync();
    }

    private async void BtnToggleDemo_Click(object sender, RoutedEventArgs e) => await ToggleDemoModeAsync();

    private void ToggleDemoMode() => _ = ToggleDemoModeAsync();

    private async Task ToggleDemoModeAsync()
    {
        _demoMode = !_demoMode;
        _liveSamples.Clear();
        _lastAutoQuery = string.Empty;
        _trayService.SetDemoChecked(_demoMode);
        RefreshTelemetry();
        await LoadReportAsync();
    }

    private async void BtnOpenHtmlReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string tempHtml = Path.Combine(Path.GetTempPath(), $"RaportBaterii_{DateTime.Now:yyyyMMdd_HHmmss}.html");
            await _reportService.ExportHtmlReportAsync(tempHtml);
            Process.Start(new ProcessStartInfo(tempHtml) { UseShellExecute = true });
            TxtFooterStatus.Text = $"Wygenerowano raport HTML: {Path.GetFileName(tempHtml)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Nie udało się wygenerować raportu systemowego HTML:\n{ex.Message}",
                "Raport baterii",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void BtnExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Zapisz podsumowanie baterii (CSV)",
            Filter = "Plik CSV (*.csv)|*.csv",
            FileName = $"bateria_statystyki_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                _reportService.ExportCsvSummary(dialog.FileName, _currentSummary, _currentReport, _currentAssessment);
                TxtFooterStatus.Text = $"Wyeksportowano CSV: {Path.GetFileName(dialog.FileName)}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd zapisu pliku CSV:\n{ex.Message}", "Eksport CSV", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private bool _isLightTheme;

    private void BtnToggleTheme_Click(object sender, RoutedEventArgs e) => ApplyTheme(!_isLightTheme);

    private void ApplyTheme(bool isLight)
    {
        _isLightTheme = isLight;
        var res = System.Windows.Application.Current.Resources;

        if (isLight)
        {
            res["WindowBgGradient"] = new LinearGradientBrush(
                Color.FromRgb(0xF1, 0xF5, 0xF9), Color.FromRgb(0xE2, 0xE8, 0xF0), 45);
            res["CardBgGradient"] = new LinearGradientBrush(
                Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF8, 0xFA, 0xFC), 45);

            res["BgPrimary"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
            res["BgCard"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
            res["BgTabSelected"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["BgBanner"] = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));
            res["BgPopup"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));

            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["BorderHover"] = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));

            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["TextBanner"] = new SolidColorBrush(Color.FromRgb(0x0C, 0x4A, 0x6E));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7));

            var darkText = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            var subText = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));
            var lightTrack = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            GaugeHealth.TextBrush = darkText;
            GaugeHealth.SubTextBrush = subText;
            GaugeHealth.TrackBrush = lightTrack;
            GaugeCharge.TextBrush = darkText;
            GaugeCharge.SubTextBrush = subText;
            GaugeCharge.TrackBrush = lightTrack;
            BtnToggleTheme.Content = "☾";
        }
        else
        {
            res["WindowBgGradient"] = new LinearGradientBrush(
                Color.FromRgb(0x08, 0x0E, 0x1C), Color.FromRgb(0x07, 0x0C, 0x17), 45);
            res["CardBgGradient"] = new LinearGradientBrush(
                Color.FromRgb(0x16, 0x21, 0x36), Color.FromRgb(0x10, 0x18, 0x29), 45);

            res["BgPrimary"] = new SolidColorBrush(Color.FromRgb(0x0B, 0x11, 0x20));
            res["BgCard"] = new SolidColorBrush(Color.FromRgb(0x13, 0x1C, 0x2E));
            res["BgSurface"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
            res["BgSurfaceHover"] = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x52));
            res["BgInput"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            res["BgAltRow"] = new SolidColorBrush(Color.FromRgb(0x17, 0x22, 0x35));
            res["BgTabSelected"] = new SolidColorBrush(Color.FromRgb(0x1B, 0x28, 0x40));
            res["BgTabHover"] = new SolidColorBrush(Color.FromRgb(0x15, 0x20, 0x36));
            res["BgBadge"] = new SolidColorBrush(Color.FromRgb(0x16, 0x22, 0x35));
            res["BgBanner"] = new SolidColorBrush(Color.FromRgb(0x17, 0x24, 0x3A));
            res["BgPopup"] = new SolidColorBrush(Color.FromRgb(0x12, 0x1C, 0x2E));

            res["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0x25, 0x34, 0x4E));
            res["BorderControl"] = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            res["BorderHover"] = new SolidColorBrush(Color.FromRgb(0x3A, 0x52, 0x7A));
            res["GridLineBrush"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x2D, 0x45));

            res["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            res["TextSecondary"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            res["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            res["TextBanner"] = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            res["AccentBlue"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));

            var whiteText = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
            var subText = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            var darkTrack = new SolidColorBrush(Color.FromRgb(0x27, 0x32, 0x44));
            GaugeHealth.TextBrush = whiteText;
            GaugeHealth.SubTextBrush = subText;
            GaugeHealth.TrackBrush = darkTrack;
            GaugeCharge.TextBrush = whiteText;
            GaugeCharge.SubTextBrush = subText;
            GaugeCharge.TrackBrush = darkTrack;
            BtnToggleTheme.Content = "◐";
        }

        ChartLivePower.SetTheme(isLight);
        ChartCapacityHistory.SetTheme(isLight);
    }

    private void BtnExportSaleCard_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = LocalizationService.IsEnglish ? "Save Battery Health Card (PNG)" : "Zapisz kartę zdrowia baterii (PNG)",
            Filter = "PNG Image (*.png)|*.png",
            FileName = $"battery_card_{DateTime.Now:yyyyMMdd_HHmm}.png"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                SaleCardService.SavePngCard(dialog.FileName, _currentSummary, _currentAssessment);
                TxtFooterStatus.Text = $"PNG saved: {Path.GetFileName(dialog.FileName)}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "PNG Export", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private static bool TrySetClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void BtnCopySearchField_Click(object sender, RoutedEventArgs e)
    {
        string text = TxtReplacementQuery.Text.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            TxtFooterStatus.Text = "—";
            return;
        }
        if (TrySetClipboard(text))
            TxtFooterStatus.Text = $"{LocalizationService.T("CopyField")}: {text}";
    }

    private void CopyBatteryModel()
    {
        var bat = _currentSummary.Batteries.FirstOrDefault();
        string model = bat?.BestModelIdentifier ?? _currentSummary.DeviceIdentity.SmbiosBatteryName ?? string.Empty;
        if (string.IsNullOrWhiteSpace(model) || model.StartsWith("Nieznany", StringComparison.OrdinalIgnoreCase))
        {
            TxtFooterStatus.Text = "Brak wykrytego modelu baterii do skopiowania.";
            return;
        }

        string clean = model.ReplaceIgnoreCase(" (Demo)", "").Trim();
        if (TrySetClipboard(clean))
            TxtFooterStatus.Text = $"{LocalizationService.T("BatteryPrefix")}: {clean}";
    }

    private void BtnCopyFullIdentity_Click(object sender, RoutedEventArgs e)
    {
        var id = _currentSummary.DeviceIdentity;
        var bat = _currentSummary.Batteries.FirstOrDefault();

        var lines = new List<string>
        {
            "=== Identyfikacja urządzenia ===",
            $"Producent: {id.Manufacturer}",
            $"Model: {id.ProductName}",
            $"Seria / Rodzina: {(string.IsNullOrWhiteSpace(id.SystemFamily) ? "—" : id.SystemFamily)}",
            $"SKU: {(string.IsNullOrWhiteSpace(id.SystemSku) ? "—" : id.SystemSku)}",
            $"Numer seryjny: {id.SystemSerialNumber}",
            $"Typ obudowy: {id.ChassisType}",
            $"Płyta główna: {id.BaseBoardManufacturer} {id.BaseBoardProduct}",
            $"BIOS: {id.BiosVendor} {id.BiosVersion} ({id.BiosReleaseDate})",
            $"System: {id.OsDescription}",
            "",
            "=== Identyfikacja baterii ==="
        };

        if (bat != null)
        {
            lines.Add($"Model baterii: {bat.BestModelIdentifier}");
            lines.Add($"Producent baterii: {bat.Manufacturer}");
            lines.Add($"Numer seryjny baterii: {bat.SerialNumber}");
            if (!string.IsNullOrWhiteSpace(bat.UniqueId))
                lines.Add($"Unique ID: {bat.UniqueId}");
            lines.Add($"Chemia: {bat.Chemistry}");
            lines.Add($"Pojemność projektowa: {bat.DesignCapacityMwh:N0} mWh ({bat.DesignCapacityWh:0.0} Wh)");
            if (bat.VoltageMv > 0)
                lines.Add($"Napięcie bieżące: {bat.VoltageV:0.00} V ({bat.VoltageMv:N0} mV)");
            lines.Add($"Zdrowie / Zużycie: {bat.HealthPercent:0.0}% / {bat.WearPercent:0.0}%");
        }
        else
        {
            lines.Add("Brak wykrytej fizycznej baterii.");
        }

        string text = string.Join(Environment.NewLine, lines);
        if (TrySetClipboard(text))
            TxtFooterStatus.Text = LocalizationService.T("CopyAll") + " ✓";
    }

    private void BtnSearchReplacement_Click(object sender, RoutedEventArgs e) => SearchReplacement();

    private void SearchReplacement()
    {
        string query = TxtReplacementQuery.Text.Trim();
        if (string.IsNullOrWhiteSpace(query))
            query = BuildLocalizedSearchQuery(_currentSummary.DeviceIdentity, _currentSummary.Batteries.FirstOrDefault());

        string url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            TxtFooterStatus.Text = $"Otwarto Google: {query}";
        }
        catch (Exception ex)
        {
            Clipboard.SetText(query);
            TxtFooterStatus.Text = $"Skopiowano zapytanie ({query}) — błąd otwierania przeglądarki: {ex.Message}";
        }
    }

    private void RefreshTelemetry()
    {
        _currentSummary = _demoMode
            ? _telemetryService.CreateDemoSnapshot()
            : _telemetryService.CollectLiveSnapshot();

        _currentAssessment = _predictionService.Evaluate(_currentSummary, _currentReport);

        RecordLiveSample(_currentSummary);
        HealthHistoryStore.RecordDailySnapshot(_currentSummary);
        UpdateUi();
        _trayService.Update(_currentSummary, _currentAssessment);
    }

    private async Task LoadReportAsync()
    {
        TxtReportMeta.Text = "Ładowanie raportu systemowego Windows...";

        _currentReport = _demoMode
            ? _reportService.CreateDemoReport()
            : await _reportService.LoadSystemReportAsync();

        if (!_demoMode)
        {
            var localHist = HealthHistoryStore.LoadLocalHistory();
            foreach (var pt in localHist)
            {
                if (!_currentReport.CapacityHistory.Any(h => h.Date.Date == pt.Date.Date))
                    _currentReport.CapacityHistory.Add(pt);
            }
            if (_currentReport.CapacityHistory.Count > 0 && !_currentReport.IsLoaded)
                _currentReport.IsLoaded = true;
        }

        _currentAssessment = _predictionService.Evaluate(_currentSummary, _currentReport);
        UpdateReportUi();
        UpdateUi();
        _trayService.Update(_currentSummary, _currentAssessment);
    }

    private void RecordLiveSample(SystemPowerSummary summary)
    {
        if (!summary.HasPhysicalBattery) return;

        double signedW = summary.TotalRateMw / 1000.0;
        _liveSamples.Add(new PowerSample
        {
            Timestamp = summary.CapturedAt,
            PowerWatts = Math.Abs(signedW),
            SignedWatts = signedW,
            ChargePercent = summary.OverallChargePercent,
            VoltageV = summary.AverageVoltageV ?? 0
        });

        while (_liveSamples.Count > MaxLiveSamples)
            _liveSamples.RemoveAt(0);
    }

    private void UpdateUi()
    {
        var s = _currentSummary;
        var a = _currentAssessment;

        TxtLastUpdated.Text = $"{LocalizationService.T("LastUpdated")}: {s.CapturedAt:HH:mm:ss}";
        TxtActiveScheme.Text = $"{LocalizationService.T("PlanPrefix")}: {s.ActivePowerSchemeName}";

        // Clean rectangular header power source badge
        Color dotColor = s.IsOnAcPower
            ? Color.FromRgb(0x38, 0xBD, 0xF8)
            : (s.OverallChargePercent < 20 ? Color.FromRgb(0xEF, 0x44, 0x44) : Color.FromRgb(0x22, 0xC5, 0x5E));
        DotPowerSource.Fill = new SolidColorBrush(dotColor);
        TxtPowerSourceBadge.Text = s.IsSimulated
            ? (s.IsOnAcPower ? LocalizationService.T("DemoAc") : LocalizationService.T("DemoDc"))
            : (s.IsOnAcPower ? LocalizationService.T("AcSource") : LocalizationService.T("DcSource"));

        // Identification & single replacement search box
        var id = s.DeviceIdentity;
        string deviceHeadline = !string.IsNullOrWhiteSpace(id.SystemFamily) && !id.ProductName.ContainsIgnoreCase(id.SystemFamily)
            ? $"{id.FullDeviceDisplay} ({id.SystemFamily})"
            : id.FullDeviceDisplay;
        var batInfoPrefix = s.Batteries.Count > 1 ? $" ({s.Batteries.Count} bat.)" : "";
        TxtSubtitle.Text = $"{deviceHeadline} • {id.ChassisType}{batInfoPrefix}";

        var firstBat = s.Batteries.FirstOrDefault();
        string batModelDisplay = firstBat != null
            ? firstBat.DisplayModelWithSource
            : (!string.IsNullOrWhiteSpace(id.SmbiosBatteryName) ? id.SmbiosBatteryName : "Brak wykrytej baterii");

        TxtQuickDeviceLine.Text = $"{LocalizationService.T("DevicePrefix")}: {deviceHeadline}";
        TxtQuickBatteryLine.Text = firstBat != null
            ? $"{LocalizationService.T("BatteryPrefix")}: {batModelDisplay} • {firstBat.DesignCapacityWh:0.0} Wh • {firstBat.Chemistry}"
            : $"{LocalizationService.T("BatteryPrefix")}: {batModelDisplay}";

        TxtIdCompactMeta.Text = firstBat != null
            ? (!string.IsNullOrWhiteSpace(firstBat.CompatiblePartNumber)
                ? $"{LocalizationService.T("CompatPrefix")}: {firstBat.CompatiblePartNumber} (ACPI: {firstBat.DeviceName}) • {firstBat.DesignCapacityWh:0.0} Wh"
                : $"{LocalizationService.T("ManufacturerPrefix")}: {firstBat.Manufacturer} • S/N: {firstBat.SerialNumber} • {firstBat.DesignCapacityWh:0.0} Wh" + (firstBat.VoltageMv > 0 ? $" • {firstBat.VoltageV:0.0} V" : ""))
            : $"{LocalizationService.T("DevicePrefix")} S/N: {id.SystemSerialNumber}";

        // Auto-populate the editable single search field if unchanged
        string autoQuery = BuildLocalizedSearchQuery(id, firstBat);
        if (string.IsNullOrWhiteSpace(TxtReplacementQuery.Text) || TxtReplacementQuery.Text == _lastAutoQuery)
        {
            TxtReplacementQuery.Text = autoQuery;
            _lastAutoQuery = autoQuery;
        }

        // Banner visibility
        if (!string.IsNullOrWhiteSpace(s.StatusMessage))
        {
            BannerStatus.Visibility = Visibility.Visible;
            TxtBannerMessage.Text = s.IsSimulated
                ? LocalizationService.T("BannerDemoActive")
                : (!s.HasPhysicalBattery ? LocalizationService.T("BannerNoBattery") : s.StatusMessage);
            BtnBannerAction.Content = _demoMode
                ? LocalizationService.T("BannerReturnLive")
                : LocalizationService.T("BannerEnableDemo");
        }
        else
        {
            BannerStatus.Visibility = Visibility.Collapsed;
        }

        var accentColor = ParseColor(a.AccentHex);
        var accentBrush = new SolidColorBrush(accentColor);

        if (!s.HasPhysicalBattery)
        {
            GaugeHealth.Value = 0;
            GaugeHealth.CenterText = "—";
            GaugeHealth.Subtitle = "Brak";
            GaugeHealth.AccentBrush = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));

            GaugeCharge.Value = 0;
            GaugeCharge.CenterText = "AC";
            GaugeCharge.Subtitle = "Sieć";
            GaugeCharge.AccentBrush = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));

            TxtHealthGrade.Text = LocalizationService.T("NoBattery");
            TxtHealthGrade.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            TxtWearSummary.Text = $"{LocalizationService.T("WearPrefix")}: —";
            TxtChargeState.Text = LocalizationService.T("AcLine");
            TxtRemainingEnergy.Text = "—";

            TxtKpiWear.Text = "—";
            TxtKpiRuntime.Text = "—";
            TxtKpiCapacity.Text = "—";
            TxtKpiCycles.Text = $"{LocalizationService.T("CyclesPrefix")}: —";
            TxtKpiPower.Text = "—";
            TxtKpiVoltageTemp.Text = $"{LocalizationService.T("VoltagePrefix")}: —  •  {LocalizationService.T("TempPrefix")}: —";

            TxtScoreNumber.Text = "—";
            TxtScoreNumber.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            ScoreBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));
            TxtAssessmentSummary.Text = LocalizationService.T("BannerNoBattery");
        }
        else
        {
            double health = s.OverallHealthPercent;
            double wear = s.OverallWearPercent;
            double charge = s.OverallChargePercent;
            double fullWh = s.TotalFullChargedCapacityMwh / 1000.0;
            double designWh = s.TotalDesignCapacityMwh / 1000.0;

            GaugeHealth.Value = Math.Min(100, health);
            GaugeHealth.CenterText = $"{health:0.0}%";
            GaugeHealth.Subtitle = LocalizationService.T("HealthSub");
            GaugeHealth.AccentBrush = accentBrush;

            TxtHealthGrade.Text = LocalizationService.TranslateGrade(health);
            TxtHealthGrade.Foreground = accentBrush;
            TxtWearSummary.Text = $"{LocalizationService.T("WearPrefix")}: {wear:0.0}%";

            var chargeColor = s.IsOnAcPower
                ? Color.FromRgb(0x38, 0xBD, 0xF8)
                : (charge < 20 ? Color.FromRgb(0xEF, 0x44, 0x44) : Color.FromRgb(0x22, 0xC5, 0x5E));

            GaugeCharge.Value = charge;
            GaugeCharge.CenterText = $"{charge:0}%";
            GaugeCharge.Subtitle = s.IsOnAcPower ? "AC" : LocalizationService.T("BatterySub");
            GaugeCharge.AccentBrush = new SolidColorBrush(chargeColor);

            TxtChargeState.Text = firstBat != null
                ? LocalizationService.TranslatePowerState(firstBat.IsCritical, firstBat.IsCharging, firstBat.IsDischarging, firstBat.IsPowerOnline)
                : "—";
            TxtChargeState.Foreground = new SolidColorBrush(chargeColor);
            TxtRemainingEnergy.Text = $"{s.TotalRemainingCapacityMwh:N0} / {s.TotalFullChargedCapacityMwh:N0} mWh";

            TxtKpiWear.Text = $"{wear:0.0}%";
            if (s.NewBatteryRuntimeGainPercent >= 0.5)
            {
                TxtKpiWearSub.Text = string.Format(LocalizationService.T("GainFromTo"), fullWh, designWh, s.NewBatteryRuntimeGainPercent);
            }
            else
            {
                TxtKpiWearSub.Text = LocalizationService.T("FullCapacityNote");
            }

            if (s.IsOnAcPower && a.TimeToFullCharge.HasValue)
            {
                TxtKpiRuntimeTitle.Text = LocalizationService.T("TimeToFullTitle");
                TxtKpiRuntime.Text = LocalizationService.FormatDuration(a.TimeToFullCharge.Value);
                TxtKpiRuntimeSub.Text = LocalizationService.T("CcCvNote");
            }
            else if (s.IsOnAcPower)
            {
                TxtKpiRuntimeTitle.Text = LocalizationService.T("AcTitle");
                TxtKpiRuntime.Text = s.OverallChargePercent >= 98
                    ? LocalizationService.T("FullWord")
                    : LocalizationService.T("PluggedInWord");
                TxtKpiRuntimeSub.Text = LocalizationService.T("NotDischarging");
            }
            else
            {
                TxtKpiRuntimeTitle.Text = LocalizationService.T("RuntimeTitle");
                var currentEst = a.RuntimeEstimates.FirstOrDefault(e => e.Scenario.StartsWith("Bieżące"));
                TxtKpiRuntime.Text = currentEst != null ? LocalizationService.FormatDuration(currentEst.EstimatedRemaining) : "—";
                string loadSuffix = LocalizationService.T("LoadSuffix");
                TxtKpiRuntimeSub.Text = currentEst != null
                    ? $"{LocalizationService.T("AtLoadPrefix")} ~{currentEst.PowerWatts:0.0} W" + (string.IsNullOrEmpty(loadSuffix) ? "" : $" {loadSuffix}")
                    : LocalizationService.T("Calculating");
            }

            TxtKpiCapacity.Text = $"{s.TotalFullChargedCapacityMwh:N0} / {s.TotalDesignCapacityMwh:N0} mWh";
            TxtKpiCycles.Text = s.MaxCycleCount > 0
                ? $"{LocalizationService.T("CyclesPrefix")}: {s.MaxCycleCount}"
                : $"{LocalizationService.T("CyclesPrefix")}: {LocalizationService.T("CyclesNA")}";

            double watts = Math.Abs(s.TotalRateMw) / 1000.0;
            string sign = s.TotalRateMw > 0 ? "+" : s.TotalRateMw < 0 ? "-" : "";
            var charger = ChargerInfoService.Analyze(s);
            TxtKpiPower.Text = watts > 0.05 ? $"{sign}{watts:0.0} W" : "0.0 W";
            string voltText = s.AverageVoltageV.HasValue ? $"{s.AverageVoltageV.Value:0.00} V" : "—";
            string currText = charger.CurrentA > 0.02 ? $" • {charger.CurrentA:0.00} A" : "";
            string tempText = s.MaxTemperatureC.HasValue ? $"{s.MaxTemperatureC.Value:0.0} °C" : LocalizationService.T("NoSensor");
            TxtKpiVoltageTemp.Text = $"{voltText}{currText} • {LocalizationService.T("TempPrefix")}: {tempText}";

            if (s.IsOnAcPower && charger.IsCharging)
            {
                TxtKpiRuntimeTitle.Text = LocalizationService.T("TimeToFullTitle");
                TxtKpiRuntime.Text = charger.TimeTo100Percent.HasValue
                    ? LocalizationService.FormatDuration(charger.TimeTo100Percent.Value)
                    : "—";
                string t80 = charger.TimeTo80Percent.HasValue
                    ? $" • 80%: {LocalizationService.FormatDuration(charger.TimeTo80Percent.Value)}"
                    : "";
                TxtKpiRuntimeSub.Text = $"{charger.PowerTierLabel}{t80}";
            }

            TxtScoreNumber.Text = $"{a.Score:0}";
            TxtScoreNumber.Foreground = accentBrush;
            ScoreBadge.BorderBrush = accentBrush;
            TxtAssessmentSummary.Text = LocalizationService.FormatAssessmentSummary(health, wear, fullWh, designWh, s.NewBatteryRuntimeGainPercent);

            TxtBarDesignVal.Text = $"{s.TotalDesignCapacityMwh:N0} mWh / {s.TotalDesignCapacityMwh / 1000.0:0.0} Wh (100%)";
            TxtBarFullVal.Text = $"{s.TotalFullChargedCapacityMwh:N0} mWh / {s.TotalFullChargedCapacityMwh / 1000.0:0.0} Wh ({health:0.0}%)";
            TxtBarCurrentVal.Text = $"{s.TotalRemainingCapacityMwh:N0} mWh / {s.TotalRemainingCapacityMwh / 1000.0:0.0} Wh ({charge:0.0}%)";
            TxtNewBatteryGainHeadline.Text = s.NewBatteryComparisonText;
            BarHealthCompare.Value = Compat.Clamp(health, 0, 100);
            BarHealthCompare.Foreground = accentBrush;
            BarChargeCompare.Value = Compat.Clamp(s.TotalDesignCapacityMwh > 0
                ? (double)s.TotalRemainingCapacityMwh / s.TotalDesignCapacityMwh * 100.0
                : 0, 0, 100);
        }

        // Live chart
        TxtChartSampleCount.Text = $"{LocalizationService.T("SamplesPrefix")}: {_liveSamples.Count}";
        if (_liveSamples.Count > 0)
        {
            ChartLivePower.SetData(
                new List<ChartSeries>
                {
                    new()
                    {
                        Label = LocalizationService.T("LiveChartLegend"),
                        Color = Color.FromRgb(0x38, 0xBD, 0xF8),
                        FillArea = true,
                        Values = _liveSamples.Select(x => x.PowerWatts).ToList()
                    }
                },
                _liveSamples.Select(x => x.Timestamp.ToString("HH:mm:ss")).ToList(),
                unit: "W",
                minY: 0);
        }

        GridRuntimeEstimates.ItemsSource = a.RuntimeEstimates;
        TxtDegYearly.Text = a.Degradation.YearlyWearPercent.HasValue
            ? $"{a.Degradation.YearlyWearPercent.Value:0.0}% / rok"
            : "—";
        TxtDegTo80.Text = a.Degradation.MonthsTo80Percent.HasValue
            ? (a.Degradation.MonthsTo80Percent.Value <= 0 ? "Osiągnięto" : $"~{a.Degradation.MonthsTo80Percent.Value:0} mies.")
            : "—";
        TxtDegSummary.Text = a.Degradation.Summary;

        ListDiagnosticTips.ItemsSource = a.Tips;
        UpdateDetailsTables(s);
    }

    private void UpdateReportUi()
    {
        var r = _currentReport;

        if (!r.IsLoaded)
        {
            TxtReportMeta.Text = r.ErrorMessage ?? "Nie udało się załadować raportu baterii.";
            TxtWinActiveFull.Text = "—";
            TxtWinActiveDesign.Text = "—";
            TxtWinStandbyFull.Text = "—";
            TxtWinStandbyDesign.Text = "—";
            ChartCapacityHistory.SetData(new List<ChartSeries>());
            GridCapacityHistory.ItemsSource = null;
            GridRecentUsage.ItemsSource = null;
            return;
        }

        string tag = r.IsSimulated ? " (DANE DEMO)" : "";
        TxtReportMeta.Text =
            $"{r.ComputerName} • {r.SystemProductName} • BIOS: {r.BiosVersion} • Modern Standby: {r.ConnectedStandby}{tag}";

        TxtWinActiveFull.Text = r.EstimatedActiveRuntimeFull.HasValue ? RuntimeEstimate.FormatDuration(r.EstimatedActiveRuntimeFull.Value) : "—";
        TxtWinActiveDesign.Text = r.EstimatedActiveRuntimeDesign.HasValue ? RuntimeEstimate.FormatDuration(r.EstimatedActiveRuntimeDesign.Value) : "—";
        TxtWinStandbyFull.Text = r.EstimatedStandbyRuntimeFull.HasValue ? RuntimeEstimate.FormatDuration(r.EstimatedStandbyRuntimeFull.Value) : "—";
        TxtWinStandbyDesign.Text = r.EstimatedStandbyRuntimeDesign.HasValue ? RuntimeEstimate.FormatDuration(r.EstimatedStandbyRuntimeDesign.Value) : "—";

        GridCapacityHistory.ItemsSource = r.CapacityHistory.OrderByDescending(h => h.Date).ToList();
        GridRecentUsage.ItemsSource = r.RecentUsage;

        if (r.CapacityHistory.Count > 0)
        {
            var ordered = r.CapacityHistory.OrderBy(h => h.Date).ToList();
            ChartCapacityHistory.SetData(
                new List<ChartSeries>
                {
                    new()
                    {
                        Label = "Projektowa (mWh)",
                        Color = Color.FromRgb(0x64, 0x74, 0x8B),
                        Dashed = true,
                        Values = ordered.Select(x => (double)x.DesignCapacityMwh).ToList()
                    },
                    new()
                    {
                        Label = "Maks. aktualna (mWh)",
                        Color = Color.FromRgb(0x22, 0xC5, 0x5E),
                        FillArea = true,
                        Values = ordered.Select(x => (double)x.FullChargeCapacityMwh).ToList()
                    }
                },
                ordered.Select(x => x.Date.ToString("MM.yyyy")).ToList(),
                unit: "",
                minY: 0);
        }
        else
        {
            ChartCapacityHistory.SetData(new List<ChartSeries>());
        }
    }

    private void UpdateDetailsTables(SystemPowerSummary s)
    {
        var batRows = new List<KeyValuePair<string, string>>();
        if (s.Batteries.Count == 0)
        {
            batRows.Add(new("Status", "Brak wykrytej fizycznej baterii"));
        }
        else
        {
            foreach (var b in s.Batteries)
            {
                string prefix = s.Batteries.Count > 1 ? $"[Bateria {b.Index + 1}] " : "";
                batRows.Add(new($"{prefix}Nazwa / Model baterii", b.DisplayModelWithSource));
                if (!string.IsNullOrWhiteSpace(b.CompatiblePartNumber))
                    batRows.Add(new($"{prefix}Model zamiennika (baza zgodności)", $"{b.CompatiblePartNumber} — {b.CompatibilityNote}"));
                batRows.Add(new($"{prefix}Nazwa ACPI (firmware)", b.DeviceName));
                batRows.Add(new($"{prefix}Producent", b.Manufacturer));
                batRows.Add(new($"{prefix}Numer seryjny", b.SerialNumber));
                if (!string.IsNullOrWhiteSpace(b.UniqueId))
                    batRows.Add(new($"{prefix}Unique ID (ACPI)", b.UniqueId));
                batRows.Add(new($"{prefix}Chemia ogniwa", b.Chemistry));
                batRows.Add(new($"{prefix}Data produkcji", b.ManufactureDate?.ToString("dd.MM.yyyy") ?? "Nieznana"));
                batRows.Add(new($"{prefix}Stan zasilania", b.PowerStateDisplay));
                batRows.Add(new($"{prefix}Zdrowie baterii", $"{b.HealthPercent:0.00}%"));
                batRows.Add(new($"{prefix}Zużycie baterii", $"{b.WearPercent:0.00}%"));
                batRows.Add(new($"{prefix}Zysk czasu z nową baterią",
                    b.NewBatteryRuntimeGainPercent >= 0.5
                        ? $"ok. +{b.NewBatteryRuntimeGainPercent:0.#}% dłużej ({b.FullChargedCapacityWh:0.0} Wh → {b.DesignCapacityWh:0.0} Wh)"
                        : "0% (pełna pojemność projektowa)"));
                batRows.Add(new($"{prefix}Pojemność projektowa", $"{b.DesignCapacityMwh:N0} mWh ({b.DesignCapacityWh:0.0} Wh)"));
                batRows.Add(new($"{prefix}Pojemność pełnego ładowania", $"{b.FullChargedCapacityMwh:N0} mWh"));
                batRows.Add(new($"{prefix}Pozostała energia", $"{b.RemainingCapacityMwh:N0} mWh ({b.ChargePercent:0.0}%)"));
                batRows.Add(new($"{prefix}Napięcie bieżące", b.VoltageMv > 0 ? $"{b.VoltageMv:N0} mV ({b.VoltageV:0.00} V)" : "Nieznane"));
                batRows.Add(new($"{prefix}Moc ładowania / rozładowania", $"{b.RateMw:+#,0;-#,0;0} mW ({Math.Abs(b.RateMw) / 1000.0:0.00} W)"));
                batRows.Add(new($"{prefix}Natężenie (prąd)", b.CurrentMa > 0 ? $"{b.CurrentMa:0} mA ({b.CurrentMa / 1000.0:0.00} A)" : "0 mA"));
                var chInfo = ChargerInfoService.Analyze(s);
                batRows.Add(new($"{prefix}Klasa ładowarki / stan", chInfo.PowerTierLabel));
                if (chInfo.TimeTo80Percent.HasValue)
                    batRows.Add(new($"{prefix}Szacowany czas do 80%", LocalizationService.FormatDuration(chInfo.TimeTo80Percent.Value)));
                if (chInfo.TimeTo100Percent.HasValue)
                    batRows.Add(new($"{prefix}Szacowany czas do 100%", LocalizationService.FormatDuration(chInfo.TimeTo100Percent.Value)));
                batRows.Add(new($"{prefix}Uwaga (ACPI)", chInfo.ChargerNote));
                batRows.Add(new($"{prefix}Liczba cykli", b.CycleCount > 0 ? b.CycleCount.ToString() : "Nieudostępniona"));
                batRows.Add(new($"{prefix}Temperatura", b.TemperatureC.HasValue ? $"{b.TemperatureC.Value:0.0} °C" : "Brak czujnika"));
                batRows.Add(new($"{prefix}Próg ostrzegawczy (Alert 2)", $"{b.DefaultAlert2Mwh:N0} mWh"));
                batRows.Add(new($"{prefix}Próg krytyczny (Alert 1)", $"{b.DefaultAlert1Mwh:N0} mWh"));
            }
        }
        GridBatteryDetails.ItemsSource = batRows;

        var c = s.Capabilities;
        var capRows = new List<KeyValuePair<string, string>>
        {
            new("Źródło zasilania", s.AcLineDisplay),
            new("Oszczędzanie baterii", s.IsBatterySaverOn ? "Włączone" : "Wyłączone"),
            new("Modern Standby (S0 AoAc)", YesNo(c.AoAc)),
            new("Tradycyjny sen (S3)", YesNo(c.SystemS3)),
            new("Hibernacja (S4)", YesNo(c.SystemS4)),
            new("Plik hibernacji", YesNo(c.HiberFilePresent)),
            new("Szybki rozruch (Fast S4)", YesNo(c.FastSystemS4)),
            new("Czujnik pokrywy (Lid)", YesNo(c.LidPresent)),
            new("Kontrola termiczna", YesNo(c.ThermalControl)),
            new("Throttling CPU", c.ProcessorThrottle ? $"Tak ({c.ProcessorMinThrottle}% – {c.ProcessorMaxThrottle}%)" : "Nie"),
            new("Przyciemnianie ekranu", YesNo(c.VideoDimPresent)),
            new("Zasilacz UPS", YesNo(c.UpsPresent)),
            new("Baterie systemowe", YesNo(c.SystemBatteriesPresent))
        };
        GridSystemCapabilities.ItemsSource = capRows;

        ListPowerSchemes.ItemsSource = s.PowerSchemes;
        GridCpuPower.ItemsSource = s.CpuPowerInfos;

        var id = s.DeviceIdentity;
        var idRows = new List<KeyValuePair<string, string>>
        {
            new("Nazwa komputera", id.ComputerName),
            new("Producent urządzenia", id.Manufacturer),
            new("Model urządzenia (Product Name)", id.ProductName),
            new("Rodzina / Seria (Family)", string.IsNullOrWhiteSpace(id.SystemFamily) ? "Nieznana" : id.SystemFamily),
            new("Wersja modelu", string.IsNullOrWhiteSpace(id.SystemVersion) ? "Nieznana" : id.SystemVersion),
            new("SKU", string.IsNullOrWhiteSpace(id.SystemSku) ? "Nieznane" : id.SystemSku),
            new("Numer seryjny urządzenia", id.SystemSerialNumber),
            new("Typ obudowy", id.ChassisType),
            new("Płyta główna (Producent)", id.BaseBoardManufacturer),
            new("Płyta główna (Model)", id.BaseBoardProduct),
            new("Płyta główna (Wersja / S/N)", $"{(string.IsNullOrWhiteSpace(id.BaseBoardVersion) ? "—" : id.BaseBoardVersion)} / {(string.IsNullOrWhiteSpace(id.BaseBoardSerialNumber) ? "—" : id.BaseBoardSerialNumber)}"),
            new("BIOS (Producent / Wersja / Data)", $"{id.BiosVendor} • {id.BiosVersion} • {(string.IsNullOrWhiteSpace(id.BiosReleaseDate) ? "—" : id.BiosReleaseDate)}"),
            new("System operacyjny", id.OsDescription)
        };
        if (!string.IsNullOrWhiteSpace(id.SmbiosBatteryName) || !string.IsNullOrWhiteSpace(id.SmbiosBatteryManufacturer))
        {
            idRows.Add(new("SMBIOS Bateria — Model", id.SmbiosBatteryName ?? "—"));
            idRows.Add(new("SMBIOS Bateria — Producent", id.SmbiosBatteryManufacturer ?? "—"));
            idRows.Add(new("SMBIOS Bateria — S/N", id.SmbiosBatterySerial ?? "—"));
            if (id.SmbiosBatteryDesignVoltageMv.HasValue)
                idRows.Add(new("SMBIOS Bateria — Napięcie proj.", $"{id.SmbiosBatteryDesignVoltageMv.Value / 1000.0:0.00} V ({id.SmbiosBatteryDesignVoltageMv.Value} mV)"));
        }
        GridDeviceIdentity.ItemsSource = idRows;
    }

    private static string YesNo(bool value) => value ? "Tak" : "Nie";

    private static Color ParseColor(string hex)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return Color.FromRgb(0x22, 0xC5, 0x5E);
        }
    }
}
