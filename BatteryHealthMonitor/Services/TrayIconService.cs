using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using BatteryHealthMonitor.Models;

namespace BatteryHealthMonitor.Services;

public sealed class TrayIconService : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private readonly NotifyIcon _notifyIcon;
    private Icon? _currentIcon;
    private bool _disposed;
    private bool _shownMinimizeHint;

    public event Action? RestoreRequested;
    public event Action? RefreshRequested;
    public event Action? CopyBatteryModelRequested;
    public event Action? SearchReplacementRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Otwórz Monitor Zdrowia Baterii", null, (_, _) => RestoreRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Odśwież statystyki", null, (_, _) => RefreshRequested?.Invoke());
        menu.Items.Add("Kopiuj model baterii", null, (_, _) => CopyBatteryModelRequested?.Invoke());
        menu.Items.Add("Szukaj zamiennika w Google", null, (_, _) => SearchReplacementRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Zakończ", null, (_, _) => ExitRequested?.Invoke());

        _notifyIcon = new NotifyIcon
        {
            Text = "Monitor Zdrowia Baterii",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => RestoreRequested?.Invoke();
        _notifyIcon.Click += (_, e) =>
        {
            if (e is MouseEventArgs me && me.Button == MouseButtons.Left)
                RestoreRequested?.Invoke();
        };

        UpdateIcon(null, false, 0);
    }

    public void Update(SystemPowerSummary summary, HealthAssessment assessment)
    {
        if (_disposed) return;

        int percent = summary.HasPhysicalBattery ? (int)Math.Round(summary.OverallChargePercent) : -1;
        UpdateIcon(summary, summary.IsOnAcPower, percent);

        // .NET Framework 4.8 NotifyIcon.Text enforces a strict 63-character limit.
        string tooltip;
        if (!summary.HasPhysicalBattery)
        {
            tooltip = "Monitor Baterii\nBrak baterii (Zasilacz AC)";
        }
        else
        {
            string source = summary.IsOnAcPower ? "AC" : "Bateria";
            double watts = Math.Abs(summary.TotalRateMw) / 1000.0;
            string sign = summary.TotalRateMw > 0 ? "+" : summary.TotalRateMw < 0 ? "-" : "";
            string runtime = GetShortRuntime(summary, assessment)
                .Replace(" godz. ", "g")
                .Replace(" min", "m")
                .Replace("Pozostało: ", "")
                .Replace("Do pełna: ", "Full ");

            tooltip =
                $"Bateria {percent}% ({source}) • {sign}{watts:0.0}W\n" +
                $"Zdrowie {summary.OverallHealthPercent:0.0}% • {runtime}";
        }

        if (tooltip.Length > 63)
            tooltip = tooltip.Substring(0, 63);

        _notifyIcon.Text = tooltip;
    }

    public void ShowMinimizeHintOnce()
    {
        if (_disposed || _shownMinimizeHint) return;
        _shownMinimizeHint = true;
        _notifyIcon.ShowBalloonTip(
            2800,
            "Monitor Zdrowia Baterii",
            "Aplikacja działa w zasobniku systemowym. Najedź myszką na ikonę, aby zobaczyć stan baterii.",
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
