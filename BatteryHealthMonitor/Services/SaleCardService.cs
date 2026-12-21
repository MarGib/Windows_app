using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using BatteryHealthMonitor.Models;

namespace BatteryHealthMonitor.Services;

/// <summary>
/// Generates a clean, shareable 1200x630 PNG battery health report card — ideal for selling a laptop.
/// Uses pure GDI+ (System.Drawing) with zero external dependencies.
/// </summary>
public static class SaleCardService
{
    public static void SavePngCard(string filePath, SystemPowerSummary summary, HealthAssessment assessment)
    {
        const int W = 1200;
        const int H = 630;
        using var bmp = new Bitmap(W, H);
        using var g = Graphics.FromImage(bmp);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        // Deep gradient background
        using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H),
                   Color.FromArgb(8, 14, 28), Color.FromArgb(14, 24, 44), 35f))
        {
            g.FillRectangle(bg, 0, 0, W, H);
        }

        // Outer border card
        using (var cardPath = RoundedRect(new Rectangle(36, 36, W - 72, H - 72), 24))
        using (var cardBrush = new SolidBrush(Color.FromArgb(20, 31, 52)))
        using (var cardPen = new Pen(Color.FromArgb(46, 68, 102), 2f))
        {
            g.FillPath(cardBrush, cardPath);
            g.DrawPath(cardPen, cardPath);
        }

        var id = summary.DeviceIdentity;
        var bat = summary.Batteries.FirstOrDefault();
        double health = summary.OverallHealthPercent;
        double wear = summary.OverallWearPercent;
        double fullWh = summary.TotalFullChargedCapacityMwh / 1000.0;
        double designWh = summary.TotalDesignCapacityMwh / 1000.0;

        Color accent = health >= 85
            ? Color.FromArgb(34, 197, 94)
            : (health >= 70 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68));

        using var fTitle = new Font("Segoe UI", 28, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fSub = new Font("Segoe UI", 18, FontStyle.Regular, GraphicsUnit.Pixel);
        using var fBig = new Font("Segoe UI", 64, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fLabel = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fVal = new Font("Segoe UI", 24, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fFoot = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel);

        using var white = new SolidBrush(Color.FromArgb(248, 250, 252));
        using var muted = new SolidBrush(Color.FromArgb(148, 163, 184));
        using var accentBrush = new SolidBrush(accent);
        using var cyanBrush = new SolidBrush(Color.FromArgb(56, 189, 248));

        // Header
        g.DrawString(LocalizationService.T("AppTitle"), fTitle, white, 78, 74);
        string deviceLine = !string.IsNullOrWhiteSpace(id.SystemFamily)
            ? $"{id.Manufacturer} {id.ProductName} ({id.SystemFamily})"
            : id.FullDeviceDisplay;
        g.DrawString(deviceLine, fSub, muted, 78, 116);

        // Date top-right
        string dateText = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        var ds = g.MeasureString(dateText, fSub);
        g.DrawString(dateText, fSub, muted, W - 78 - ds.Width, 82);

        // Divider
        using (var pen = new Pen(Color.FromArgb(40, 56, 82), 1.5f))
            g.DrawLine(pen, 78, 164, W - 78, 164);

        // Left: Health Ring Gauge
        Rectangle ringRect = new Rectangle(96, 206, 280, 280);
        using (var trackPen = new Pen(Color.FromArgb(39, 50, 68), 26f))
            g.DrawEllipse(trackPen, ringRect);

        using (var glowPen = new Pen(Color.FromArgb(55, accent), 38f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(glowPen, ringRect, -90f, (float)(Math.Min(100, health) * 3.6));

        using (var valPen = new Pen(accent, 26f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(valPen, ringRect, -90f, (float)(Math.Min(100, health) * 3.6));

        var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString($"{health:0.0}%", fBig, white, new RectangleF(ringRect.X, ringRect.Y - 12, ringRect.Width, ringRect.Height), sfCenter);
        g.DrawString(LocalizationService.TranslateGrade(health), fVal, accentBrush, new RectangleF(ringRect.X, ringRect.Y + 52, ringRect.Width, ringRect.Height), sfCenter);

        // Right: Stats Grid
        int rx = 435;
        DrawStat(g, rx, 210, LocalizationService.T("WearTitle"), $"{wear:0.0}%", white, fLabel, fVal, muted);
        DrawStat(g, rx + 340, 210, LocalizationService.T("CyclesPrefix").ToUpperInvariant(),
            summary.MaxCycleCount > 0 ? summary.MaxCycleCount.ToString() : "—", cyanBrush, fLabel, fVal, muted);

        DrawStat(g, rx, 310, LocalizationService.T("CapacityTitle"),
            $"{summary.TotalFullChargedCapacityMwh:N0} / {summary.TotalDesignCapacityMwh:N0} mWh ({fullWh:0.0} / {designWh:0.0} Wh)",
            white, fLabel, fVal, muted);

        string batModel = bat?.DisplayModelWithSource ?? "—";
        DrawStat(g, rx, 410, LocalizationService.T("BatteryPrefix").ToUpperInvariant(),
            $"{batModel}  •  {bat?.Chemistry ?? "—"}", cyanBrush, fLabel, fVal, muted);

        if (summary.NewBatteryRuntimeGainPercent >= 1.0)
        {
            string gainText = string.Format(LocalizationService.T("GainFromTo"), fullWh, designWh, summary.NewBatteryRuntimeGainPercent);
            g.DrawString(gainText, fSub, muted, rx, 488);
        }

        // Footer
        g.DrawString("Generated by BatteryHealthMonitor  •  Mariusz Gibki (MarGib)  •  github.com/MarGib/Windows_app  •  margib.blogspot.com",
            fFoot, muted, 78, H - 72);

        bmp.Save(filePath, System.Drawing.Imaging.ImageFormat.Png);
    }

    private static void DrawStat(Graphics g, int x, int y, string label, string value, Brush valBrush, Font fLabel, Font fVal, Brush muted)
    {
        g.DrawString(label, fLabel, muted, x, y);
        g.DrawString(value, fVal, valBrush, x, y + 24);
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
