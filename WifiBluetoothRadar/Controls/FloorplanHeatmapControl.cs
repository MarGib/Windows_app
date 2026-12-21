using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;
using FlowDirection = System.Windows.FlowDirection;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace WifiBluetoothRadar.Controls;

public sealed class HeatmapPoint
{
    public double NormX { get; set; }
    public double NormY { get; set; }
    public int SignalPercent { get; set; }
    public int RssiDbm { get; set; }
    public string Label { get; set; } = string.Empty;
}

public sealed class FloorplanHeatmapControl : FrameworkElement
{
    private readonly List<HeatmapPoint> _points = new();
    private BitmapImage? _bgImage;
    private bool _isLight;

    public IReadOnlyList<HeatmapPoint> Points => _points;

    public void SetTheme(bool isLight) { _isLight = isLight; InvalidateVisual(); }
    public void SetFloorplan(string imagePath)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(imagePath);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            _bgImage = bmp;
            InvalidateVisual();
        }
        catch { }
    }

    public void AddPoint(double normX, double normY, int signalPct, int rssiDbm, string label)
    {
        _points.Add(new HeatmapPoint
        {
            NormX = Math.Max(0.03, Math.Min(0.97, normX)),
            NormY = Math.Max(0.05, Math.Min(0.95, normY)),
            SignalPercent = signalPct,
            RssiDbm = rssiDbm,
            Label = label
        });
        InvalidateVisual();
    }

    public void ClearPoints() { _points.Clear(); InvalidateVisual(); }
    public void ClearImage() { _bgImage = null; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 60 || h < 60) return;

        // Background
        var bgBrush = new SolidColorBrush(_isLight ? Color.FromRgb(0xF1, 0xF5, 0xF9) : Color.FromRgb(0x0B, 0x11, 0x20));
        dc.DrawRectangle(bgBrush, null, new Rect(0, 0, w, h));

        if (_bgImage != null)
        {
            dc.DrawImage(_bgImage, new Rect(0, 0, w, h));
        }
        else
        {
            // Clean architectural grid
            var gridPen = new Pen(new SolidColorBrush(_isLight ? Color.FromArgb(45, 100, 116, 139) : Color.FromArgb(35, 148, 163, 184)), 1);
            double step = 40;
            for (double x = step; x < w; x += step) dc.DrawLine(gridPen, new Point(x, 0), new Point(x, h));
            for (double y = step; y < h; y += step) dc.DrawLine(gridPen, new Point(0, y), new Point(w, y));
        }

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var tf = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var radius = Math.Min(w, h) * 0.28;

        // Radial heat blobs
        foreach (var pt in _points)
        {
            double cx = pt.NormX * w;
            double cy = pt.NormY * h;
            Color c = pt.SignalPercent >= 75 ? Color.FromRgb(0x22, 0xC5, 0x5E)
                : pt.SignalPercent >= 50 ? Color.FromRgb(0xF5, 0x9E, 0x0B)
                : Color.FromRgb(0xEF, 0x44, 0x44);

            var grad = new RadialGradientBrush(
                Color.FromArgb(145, c.R, c.G, c.B),
                Color.FromArgb(0, c.R, c.G, c.B));
            dc.DrawEllipse(grad, null, new Point(cx, cy), radius, radius);
        }

        // Sharp pins + labels on top
        foreach (var pt in _points)
        {
            double cx = pt.NormX * w;
            double cy = pt.NormY * h;
            Color c = pt.SignalPercent >= 75 ? Color.FromRgb(0x22, 0xC5, 0x5E)
                : pt.SignalPercent >= 50 ? Color.FromRgb(0xF5, 0x9E, 0x0B)
                : Color.FromRgb(0xEF, 0x44, 0x44);

            dc.DrawEllipse(new SolidColorBrush(c), new Pen(System.Windows.Media.Brushes.White, 2), new Point(cx, cy), 7, 7);
            string text = $"{(string.IsNullOrWhiteSpace(pt.Label) ? "" : pt.Label + " ")}{pt.SignalPercent}% ({pt.RssiDbm} dBm)";
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 11,
                new SolidColorBrush(_isLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(248, 250, 252)), dpi);
            double lx = Math.Max(6, Math.Min(w - ft.Width - 10, cx - ft.Width / 2));
            double ly = Math.Max(4, cy - ft.Height - 10);
            var pill = new Rect(lx - 4, ly - 2, ft.Width + 8, ft.Height + 4);
            dc.DrawRoundedRectangle(new SolidColorBrush(_isLight ? Color.FromArgb(215, 255, 255, 255) : Color.FromArgb(215, 15, 23, 42)), null, pill, 4, 4);
            dc.DrawText(ft, new Point(lx, ly));
        }

        if (_points.Count == 0)
        {
            var hint = new FormattedText("Click anywhere on this floorplan to pin your current Wi-Fi signal % & RSSI",
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 13,
                new SolidColorBrush(_isLight ? Color.FromRgb(71, 85, 105) : Color.FromRgb(148, 163, 184)), dpi);
            dc.DrawText(hint, new Point((w - hint.Width) / 2, (h - hint.Height) / 2));
        }
    }
}
