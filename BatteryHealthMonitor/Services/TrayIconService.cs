using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using BatteryHealthMonitor.Models;
using Microsoft.Win32;

namespace BatteryHealthMonitor.Services;

public sealed class TrayIconService : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRunName = "BatteryHealthMonitor";

    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _miOpen;
    private readonly ToolStripMenuItem _miRefresh;
    private readonly ToolStripMenuItem _miCopy;
    private readonly ToolStripMenuItem _miSearch;
    private readonly ToolStripMenuItem _miDemo;
    private readonly ToolStripMenuItem _miAutoStart;
    private readonly ToolStripMenuItem _miExit;
    private Icon? _currentIcon;
    private bool _disposed;
    private bool _shownMinimizeHint;
    private bool _alertedLow20;
    private bool _alertedHigh80;
    private bool _alertedHighTemp;

    public event Action? RestoreRequested;
    public event Action? RefreshRequested;
    public event Action? CopyBatteryModelRequested;
    public event Action? SearchReplacementRequested;
    public event Action? DemoToggleRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        var menu = new ContextMenuStrip();
        _miOpen = new ToolStripMenuItem(LocalizationService.T("TrayOpen"), null, (_, _) => RestoreRequested?.Invoke());
        _miRefresh = new ToolStripMenuItem(LocalizationService.T("TrayRefresh"), null, (_, _) => RefreshRequested?.Invoke());
        _miCopy = new ToolStripMenuItem(LocalizationService.T("TrayCopyModel"), null, (_, _) => CopyBatteryModelRequested?.Invoke());
        _miSearch = new ToolStripMenuItem(LocalizationService.T("TraySearch"), null, (_, _) => SearchReplacementRequested?.Invoke());
        _miDemo = new ToolStripMenuItem(LocalizationService.T("DemoOff"), null, (_, _) => DemoToggleRequested?.Invoke());
        _miAutoStart = new ToolStripMenuItem(LocalizationService.IsEnglish ? "Start with Windows" : "Uruchamiaj z Windows", null, (_, _) => ToggleAutoStart())
        {
            Checked = IsAutoStartEnabled()
        };
        _miExit = new ToolStripMenuItem(LocalizationService.T("TrayExit"), null, (_, _) => ExitRequested?.Invoke());

        menu.Items.Add(_miOpen);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_miRefresh);
        menu.Items.Add(_miCopy);
        menu.Items.Add(_miSearch);
        menu.Items.Add(_miDemo);
        menu.Items.Add(_miAutoStart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_miExit);

        _notifyIcon = new NotifyIcon
        {
            Text = LocalizationService.T("AppTitle"),
            ContextMenuStrip = menu,
            Visible = true
        };

        LocalizationService.LanguageChanged += RefreshMenuLanguage;

        _notifyIcon.DoubleClick += (_, _) => RestoreRequested?.Invoke();
        _notifyIcon.Click += (_, e) =>
        {
            if (e is MouseEventArgs me && me.Button == MouseButtons.Left)
                RestoreRequested?.Invoke();
        };

        UpdateIcon(null, false, 0);
    }

    public void RefreshMenuLanguage()
    {
        if (_disposed) return;
        _miOpen.Text = LocalizationService.T("TrayOpen");
        _miRefresh.Text = LocalizationService.T("TrayRefresh");
        _miCopy.Text = LocalizationService.T("TrayCopyModel");
        _miSearch.Text = LocalizationService.T("TraySearch");
        _miDemo.Text = LocalizationService.T("DemoOff");
        _miAutoStart.Text = LocalizationService.IsEnglish ? "Start with Windows" : "Uruchamiaj z Windows";
        _miExit.Text = LocalizationService.T("TrayExit");
    }

    public void SetDemoChecked(bool isDemo)
    {
        if (_disposed) return;
        _miDemo.Checked = isDemo;
        _miDemo.Text = isDemo ? LocalizationService.T("DemoOn") : LocalizationService.T("DemoOff");
    }

    private static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            return key?.GetValue(AppRunName) is string s && !string.IsNullOrEmpty(s);
        }
        catch { return false; }
    }

    private void ToggleAutoStart()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (IsAutoStartEnabled())
            {
                key?.DeleteValue(AppRunName, false);
                _miAutoStart.Checked = false;
            }
            else
            {
                string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
                if (!string.IsNullOrEmpty(exePath))
                {
                    key?.SetValue(AppRunName, $"\"{exePath}\"");
                    _miAutoStart.Checked = true;
                }
            }
        }
        catch { }
    }

    public void Update(SystemPowerSummary summary, HealthAssessment assessment)
    {
        if (_disposed) return;

        int percent = summary.HasPhysicalBattery ? (int)Math.Round(summary.OverallChargePercent) : -1;
        UpdateIcon(summary, summary.IsOnAcPower, percent);

        bool en = LocalizationService.IsEnglish;
        // .NET Framework 4.8 NotifyIcon.Text enforces a strict 63-character limit.
        string tooltip;
        if (!summary.HasPhysicalBattery)
        {
            tooltip = en
                ? "Battery Monitor\nNo battery (AC Power)"
                : "Monitor Baterii\nBrak baterii (Zasilacz AC)";
        }
        else
        {
            string source = summary.IsOnAcPower ? "AC" : (en ? "Bat" : "Bateria");
            double watts = Math.Abs(summary.TotalRateMw) / 1000.0;
            string sign = summary.TotalRateMw > 0 ? "+" : summary.TotalRateMw < 0 ? "-" : "";
            string runtime = GetShortRuntime(summary, assessment)
                .Replace(" godz. ", en ? "h" : "g")
                .Replace(" min", "m")
                .Replace("Pozostało: ", "")
                .Replace("Do pełna: ", "Full ");

            tooltip = en
                ? $"Battery {percent}% ({source}) • {sign}{watts:0.0}W\nHealth {summary.OverallHealthPercent:0.0}% • {runtime}"
                : $"Bateria {percent}% ({source}) • {sign}{watts:0.0}W\nZdrowie {summary.OverallHealthPercent:0.0}% • {runtime}";
        }

        if (tooltip.Length > 63)
            tooltip = tooltip.Substring(0, 63);

        _notifyIcon.Text = tooltip;

        // Smart one-shot threshold notifications (only for real hardware batteries)
        if (summary.HasPhysicalBattery && !summary.IsSimulated)
        {
            double pct = summary.OverallChargePercent;
            if (!summary.IsOnAcPower && pct <= 20 && pct > 0 && !_alertedLow20)
            {
                _alertedLow20 = true;
                _notifyIcon.ShowBalloonTip(4000, LocalizationService.T("AppTitle"),
                    en ? $"Battery is low ({pct:0}%). Consider plugging in." : $"Niski poziom baterii ({pct:0}%). Podłącz ładowarkę.",
                    ToolTipIcon.Warning);
            }
            else if (summary.IsOnAcPower && pct >= 25)
            {
                _alertedLow20 = false;
            }

            if (summary.IsOnAcPower && summary.TotalRateMw > 250 && pct >= 80 && pct < 99 && !_alertedHigh80)
            {
                _alertedHigh80 = true;
                _notifyIcon.ShowBalloonTip(4000, LocalizationService.T("AppTitle"),
                    en ? $"Charged to {pct:0}%. Unplugging extends battery lifespan." : $"Naładowano do {pct:0}%. Odłączenie wydłuża żywotność ogniw.",
                    ToolTipIcon.Info);
            }
            else if (!summary.IsOnAcPower && pct < 75)
            {
                _alertedHigh80 = false;
            }

            if (summary.MaxTemperatureC.HasValue && summary.MaxTemperatureC.Value >= 45.0 && !_alertedHighTemp)
            {
                _alertedHighTemp = true;
                _notifyIcon.ShowBalloonTip(4500, LocalizationService.T("AppTitle"),
                    en ? $"High battery temperature ({summary.MaxTemperatureC.Value:0.0} °C)!" : $"Wysoka temperatura baterii ({summary.MaxTemperatureC.Value:0.0} °C)!",
                    ToolTipIcon.Warning);
            }
            else if (summary.MaxTemperatureC.HasValue && summary.MaxTemperatureC.Value < 40.0)
            {
                _alertedHighTemp = false;
            }
        }
    }

    public void ShowMinimizeHintOnce()
    {
        if (_disposed || _shownMinimizeHint) return;
        _shownMinimizeHint = true;
        _notifyIcon.ShowBalloonTip(
            2800,
            LocalizationService.T("TrayHintTitle"),
            LocalizationService.T("TrayHintText"),
            ToolTipIcon.Info);
    }

    private static string GetShortRuntime(SystemPowerSummary summary, HealthAssessment assessment)
    {
        if (summary.IsOnAcPower && assessment.TimeToFullCharge.HasValue)
            return $"Do pełna: {RuntimeEstimate.FormatDuration(assessment.TimeToFullCharge.Value)}";
        if (summary.IsOnAcPower)
            return "Podłączono do zasilacza";

        var current = assessment.RuntimeEstimates.Find(e => e.Scenario.StartsWith("Bieżące"));
        return current != null ? $"Pozostało: {current.RemainingLabel}" : "Obliczanie...";
    }

    private void UpdateIcon(SystemPowerSummary? summary, bool isAc, int percent)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            Color accent;
            if (percent < 0)
                accent = Color.FromArgb(56, 189, 248); // cyan (AC/no battery)
            else if (isAc)
                accent = Color.FromArgb(56, 189, 248); // cyan charging
            else if (percent <= 20)
                accent = Color.FromArgb(239, 68, 68);  // red low
            else if (percent <= 45)
                accent = Color.FromArgb(245, 158, 11); // amber
            else
                accent = Color.FromArgb(34, 197, 94);  // green

            // Rounded dark badge background
            using var bgBrush = new SolidBrush(Color.FromArgb(15, 23, 42));
            using var borderPen = new Pen(accent, 2.2f);
            using var path = CreateRoundedRect(new Rectangle(1, 1, 29, 29), 7);
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            // Top mini battery bar or percentage text
            string label = percent < 0 ? "AC" : (percent >= 100 ? "100" : percent.ToString());
            float fontSize = label.Length >= 3 ? 9.5f : 12.5f;
            using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
            using var textBrush = new SolidBrush(Color.FromArgb(248, 250, 252));
            var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString(label, font, textBrush, new RectangleF(1, 2, 30, 26), sf);

            // Small charge indicator bar along bottom inside badge
            if (percent >= 0)
            {
                int barW = Math.Max(2, (int)(22 * Compat.Clamp(percent, 0, 100) / 100.0));
                using var barBrush = new SolidBrush(accent);
                g.FillRectangle(barBrush, 5, 25, barW, 2);
            }
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            var newIcon = (Icon)Icon.FromHandle(hIcon).Clone();
            _notifyIcon.Icon = newIcon;
            _currentIcon?.Dispose();
            _currentIcon = newIcon;
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
