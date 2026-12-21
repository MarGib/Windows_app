using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using BatteryHealthMonitor.Controls;
using BatteryHealthMonitor.Models;
using BatteryHealthMonitor.Services;
using Microsoft.Win32;

namespace BatteryHealthMonitor;

public partial class MainWindow : Window
{
    private const int MaxLiveSamples = 40;

    private readonly BatteryTelemetryService _telemetryService = new();
    private readonly BatteryReportService _reportService = new();
    private readonly RuntimePredictionService _predictionService = new();
    private readonly DispatcherTimer _timer;
    private readonly List<PowerSample> _liveSamples = new();

    private SystemPowerSummary _currentSummary = new();
    private BatteryReportData _currentReport = new();
    private HealthAssessment _currentAssessment = new();
    private bool _demoMode;

    public MainWindow()
    {
        InitializeComponent();

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _timer.Tick += (_, _) => RefreshTelemetry();

        Loaded += async (_, _) =>
        {
            RefreshTelemetry();
            await LoadReportAsync();
            _timer.Start();
        };
    }

    private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshTelemetry();
        await LoadReportAsync();
    }

    private async void BtnToggleDemo_Click(object sender, RoutedEventArgs e)
    {
        _demoMode = !_demoMode;
        _liveSamples.Clear();
        BtnToggleDemo.Content = _demoMode ? "Wyłącz Demo" : "Tryb Demo";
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

    private void BtnCopyBatteryModel_Click(object sender, RoutedEventArgs e)
    {
        var bat = _currentSummary.Batteries.FirstOrDefault();
        string model = bat?.BestModelIdentifier ?? _currentSummary.DeviceIdentity.SmbiosBatteryName ?? string.Empty;
        if (string.IsNullOrWhiteSpace(model) || model.StartsWith("Nieznany", StringComparison.OrdinalIgnoreCase))
        {
            TxtFooterStatus.Text = "Brak wykrytego modelu baterii do skopiowania.";
            return;
        }

        string clean = model.Replace(" (Demo)", "", StringComparison.OrdinalIgnoreCase).Trim();
        Clipboard.SetText(clean);
        TxtFooterStatus.Text = $"Skopiowano model baterii: {clean}";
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
        Clipboard.SetText(text);
        TxtFooterStatus.Text = "Skopiowano pełną identyfikację urządzenia i baterii do schowka.";
    }

    private void BtnSearchReplacement_Click(object sender, RoutedEventArgs e)
    {
        var bat = _currentSummary.Batteries.FirstOrDefault();
        string query = _currentSummary.DeviceIdentity.BuildReplacementSearchQuery(bat);
        string url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            TxtFooterStatus.Text = $"Otwarto wyszukiwanie zamiennika: {query}";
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
        UpdateUi();
    }

    private async Task LoadReportAsync()
    {
        TxtReportMeta.Text = "Ładowanie raportu systemowego Windows...";

        if (_demoMode)
        {
            _currentReport = _reportService.CreateDemoReport();
        }
        else
        {
            _currentReport = await _reportService.LoadSystemReportAsync();
        }

        _currentAssessment = _predictionService.Evaluate(_currentSummary, _currentReport);
        UpdateReportUi();
        UpdateUi();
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

        TxtLastUpdated.Text = $"Ostatnia aktualizacja: {s.CapturedAt:HH:mm:ss}";
        TxtActiveScheme.Text = s.ActivePowerSchemeName;
        TxtPowerSourceBadge.Text = s.IsSimulated
            ? (s.IsOnAcPower ? "● DEMO • Zasilacz AC" : "● DEMO • Bateria")
            : (s.IsOnAcPower ? "● Zasilacz AC" : "● Praca na baterii");

        // Header & Overview identification card
        var id = s.DeviceIdentity;
        string deviceHeadline = !string.IsNullOrWhiteSpace(id.SystemFamily) && !id.ProductName.Contains(id.SystemFamily, StringComparison.OrdinalIgnoreCase)
            ? $"{id.FullDeviceDisplay} ({id.SystemFamily})"
            : id.FullDeviceDisplay;
        TxtSubtitle.Text = $"{deviceHeadline} • {id.ChassisType}";
        TxtIdDeviceModel.Text = deviceHeadline;
        TxtIdDeviceDetails.Text =
            $"S/N: {id.SystemSerialNumber}  •  Płyta: {id.BaseBoardProduct}" +
            (string.IsNullOrWhiteSpace(id.SystemSku) ? "" : $"  •  SKU: {id.SystemSku}");

        var firstBat = s.Batteries.FirstOrDefault();
        if (firstBat != null)
        {
            TxtIdBatteryModel.Text = firstBat.BestModelIdentifier;
            TxtIdBatteryDetails.Text =
                $"Producent: {firstBat.Manufacturer}  •  {firstBat.Chemistry}  •  " +
                $"{firstBat.DesignCapacityWh:0.0} Wh ({firstBat.DesignCapacityMwh:N0} mWh)" +
                (firstBat.VoltageMv > 0 ? $"  •  {firstBat.VoltageV:0.0} V" : "") +
                $"  •  S/N: {firstBat.SerialNumber}";
        }
        else if (!string.IsNullOrWhiteSpace(id.SmbiosBatteryName))
        {
            TxtIdBatteryModel.Text = id.SmbiosBatteryName;
            TxtIdBatteryDetails.Text = $"SMBIOS: {id.SmbiosBatteryManufacturer ?? "—"}  •  {id.SmbiosBatteryChemistry ?? "—"}";
        }
        else
        {
            TxtIdBatteryModel.Text = "Brak wykrytej baterii";
            TxtIdBatteryDetails.Text = "Podłącz laptop lub włącz Tryb Demo, aby zobaczyć podgląd identyfikacji.";
        }

        // Banner visibility
        if (!string.IsNullOrWhiteSpace(s.StatusMessage))
        {
            BannerStatus.Visibility = Visibility.Visible;
            TxtBannerMessage.Text = s.StatusMessage;
            BtnBannerAction.Content = _demoMode ? "Wróć do danych na żywo" : "Włącz tryb Demo";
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
            GaugeHealth.Subtitle = "Brak baterii";
            GaugeHealth.AccentBrush = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));

            GaugeCharge.Value = 0;
            GaugeCharge.CenterText = "AC";
            GaugeCharge.Subtitle = "Sieć";
            GaugeCharge.AccentBrush = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));

            TxtHealthGrade.Text = "Brak baterii";
            TxtHealthGrade.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            TxtWearSummary.Text = "Zużycie: nie dotyczy";
            TxtChargeState.Text = "Zasilanie sieciowe";
            TxtRemainingEnergy.Text = "—";

            TxtKpiWear.Text = "—";
            TxtKpiRuntime.Text = "—";
            TxtKpiCapacity.Text = "—";
            TxtKpiCycles.Text = "Cykle ładowania: —";
            TxtKpiPower.Text = "—";
            TxtKpiVoltageTemp.Text = "Napięcie: —  •  Temp.: —";

            TxtScoreNumber.Text = "—";
            TxtScoreNumber.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            ScoreBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));
            TxtAssessmentSummary.Text = a.Summary;
        }
        else
        {
            double health = s.OverallHealthPercent;
            double wear = s.OverallWearPercent;
            double charge = s.OverallChargePercent;

            // Health gauge
            GaugeHealth.Value = Math.Min(100, health);
            GaugeHealth.CenterText = $"{health:0.0}%";
            GaugeHealth.Subtitle = "Zdrowie";
            GaugeHealth.AccentBrush = accentBrush;

            TxtHealthGrade.Text = a.Grade;
            TxtHealthGrade.Foreground = accentBrush;
            TxtWearSummary.Text = $"Zużycie: {wear:0.0}%";

            // Charge gauge
            var chargeColor = s.IsOnAcPower
                ? Color.FromRgb(0x38, 0xBD, 0xF8)
                : (charge < 20 ? Color.FromRgb(0xEF, 0x44, 0x44) : Color.FromRgb(0x22, 0xC5, 0x5E));

            GaugeCharge.Value = charge;
            GaugeCharge.CenterText = $"{charge:0}%";
            GaugeCharge.Subtitle = s.IsOnAcPower ? "Ładowanie / AC" : "Na baterii";
            GaugeCharge.AccentBrush = new SolidColorBrush(chargeColor);

            var primaryBat = s.Batteries.FirstOrDefault();
            TxtChargeState.Text = primaryBat?.PowerStateDisplay ?? "—";
            TxtChargeState.Foreground = new SolidColorBrush(chargeColor);
            TxtRemainingEnergy.Text = $"{s.TotalRemainingCapacityMwh:N0} / {s.TotalFullChargedCapacityMwh:N0} mWh";

            // KPIs
            TxtKpiWear.Text = $"{wear:0.0}%";
            TxtKpiWearSub.Text = s.TotalDesignCapacityMwh >= s.TotalFullChargedCapacityMwh
                ? $"Utrata: {s.TotalDesignCapacityMwh - s.TotalFullChargedCapacityMwh:N0} mWh"
                : "Pojemność powyżej wartości projektowej";

            if (s.IsOnAcPower && a.TimeToFullCharge.HasValue)
            {
                TxtKpiRuntimeTitle.Text = "CZAS DO PEŁNEGO NAŁADOWANIA";
                TxtKpiRuntime.Text = RuntimeEstimate.FormatDuration(a.TimeToFullCharge.Value);
                TxtKpiRuntimeSub.Text = "Z uwzględnieniem spowolnienia CC/CV";
            }
            else if (s.IsOnAcPower)
            {
                TxtKpiRuntimeTitle.Text = "ZASILANIE SIECIOWE (AC)";
                TxtKpiRuntime.Text = s.OverallChargePercent >= 98 ? "Naładowano" : "Podłączona";
                TxtKpiRuntimeSub.Text = "Brak aktywnego rozładowywania";
            }
            else
            {
                TxtKpiRuntimeTitle.Text = "SZACOWANY CZAS PRACY";
                var currentEst = a.RuntimeEstimates.FirstOrDefault(e => e.Scenario.StartsWith("Bieżące"));
                TxtKpiRuntime.Text = currentEst?.RemainingLabel ?? "—";
                TxtKpiRuntimeSub.Text = currentEst != null ? $"Przy obciążeniu ~{currentEst.PowerWatts:0.0} W" : "Obliczanie...";
            }

            TxtKpiCapacity.Text = $"{s.TotalFullChargedCapacityMwh:N0} / {s.TotalDesignCapacityMwh:N0} mWh";
            TxtKpiCycles.Text = s.MaxCycleCount > 0 ? $"Cykle ładowania: {s.MaxCycleCount}" : "Cykle ładowania: nieudostępnione";

            double watts = Math.Abs(s.TotalRateMw) / 1000.0;
            string sign = s.TotalRateMw > 0 ? "+" : s.TotalRateMw < 0 ? "-" : "";
            TxtKpiPower.Text = watts > 0.05 ? $"{sign}{watts:0.0} W" : "0.0 W";
            string voltText = s.AverageVoltageV.HasValue ? $"{s.AverageVoltageV.Value:0.00} V" : "—";
            string tempText = s.MaxTemperatureC.HasValue ? $"{s.MaxTemperatureC.Value:0.0} °C" : "brak czujnika";
            TxtKpiVoltageTemp.Text = $"Napięcie: {voltText}  •  Temp.: {tempText}";

            // Assessment banner
            TxtScoreNumber.Text = $"{a.Score:0}";
            TxtScoreNumber.Foreground = accentBrush;
            ScoreBadge.BorderBrush = accentBrush;
            TxtAssessmentSummary.Text = a.Summary;

            // Comparison bars
            TxtBarDesignVal.Text = $"{s.TotalDesignCapacityMwh:N0} mWh (100%)";
            TxtBarFullVal.Text = $"{s.TotalFullChargedCapacityMwh:N0} mWh ({health:0.0}%)";
            TxtBarCurrentVal.Text = $"{s.TotalRemainingCapacityMwh:N0} mWh ({charge:0.0}%)";
            BarHealthCompare.Value = Math.Clamp(health, 0, 100);
            BarHealthCompare.Foreground = accentBrush;
            BarChargeCompare.Value = Math.Clamp(s.TotalDesignCapacityMwh > 0
                ? (double)s.TotalRemainingCapacityMwh / s.TotalDesignCapacityMwh * 100.0
                : 0, 0, 100);
        }

        // Live chart
        TxtChartSampleCount.Text = $"Próbki: {_liveSamples.Count}";
        if (_liveSamples.Count > 0)
        {
            ChartLivePower.SetData(
                new List<ChartSeries>
                {
                    new()
                    {
                        Label = "Moc (W)",
                        Color = Color.FromRgb(0x38, 0xBD, 0xF8),
                        FillArea = true,
                        Values = _liveSamples.Select(x => x.PowerWatts).ToList()
                    }
                },
                _liveSamples.Select(x => x.Timestamp.ToString("HH:mm:ss")).ToList(),
                unit: "W",
                minY: 0);
        }

        // Predictions & degradation
        GridRuntimeEstimates.ItemsSource = a.RuntimeEstimates;
        TxtDegYearly.Text = a.Degradation.YearlyWearPercent.HasValue
            ? $"{a.Degradation.YearlyWearPercent.Value:0.0}% / rok"
            : "—";
        TxtDegTo80.Text = a.Degradation.MonthsTo80Percent.HasValue
            ? (a.Degradation.MonthsTo80Percent.Value <= 0 ? "Osiągnięto" : $"~{a.Degradation.MonthsTo80Percent.Value:0} mies.")
            : "—";
        TxtDegSummary.Text = a.Degradation.Summary;

        // Tips
        ListDiagnosticTips.ItemsSource = a.Tips;

        // Details & power telemetry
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
                batRows.Add(new($"{prefix}Nazwa / Model baterii", b.BestModelIdentifier));
                batRows.Add(new($"{prefix}Producent", b.Manufacturer));
                batRows.Add(new($"{prefix}Numer seryjny", b.SerialNumber));
                if (!string.IsNullOrWhiteSpace(b.UniqueId))
                    batRows.Add(new($"{prefix}Unique ID (ACPI)", b.UniqueId));
                batRows.Add(new($"{prefix}Chemia ogniwa", b.Chemistry));
                batRows.Add(new($"{prefix}Data produkcji", b.ManufactureDate?.ToString("dd.MM.yyyy") ?? "Nieznana"));
                batRows.Add(new($"{prefix}Stan zasilania", b.PowerStateDisplay));
                batRows.Add(new($"{prefix}Zdrowie baterii", $"{b.HealthPercent:0.00}%"));
                batRows.Add(new($"{prefix}Zużycie baterii", $"{b.WearPercent:0.00}%"));
                batRows.Add(new($"{prefix}Pojemność projektowa", $"{b.DesignCapacityMwh:N0} mWh ({b.DesignCapacityWh:0.0} Wh)"));
                batRows.Add(new($"{prefix}Pojemność pełnego ładowania", $"{b.FullChargedCapacityMwh:N0} mWh"));
                batRows.Add(new($"{prefix}Pozostała energia", $"{b.RemainingCapacityMwh:N0} mWh ({b.ChargePercent:0.0}%)"));
                batRows.Add(new($"{prefix}Napięcie bieżące", b.VoltageMv > 0 ? $"{b.VoltageMv:N0} mV ({b.VoltageV:0.00} V)" : "Nieznane"));
                batRows.Add(new($"{prefix}Moc ładowania / rozładowania", $"{b.RateMw:+#,0;-#,0;0} mW ({Math.Abs(b.RateMw) / 1000.0:0.00} W)"));
                batRows.Add(new($"{prefix}Natężenie (est.)", b.CurrentMa > 0 ? $"{b.CurrentMa:0} mA" : "0 mA"));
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
