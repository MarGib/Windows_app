using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using FlowDirection = System.Windows.FlowDirection;

namespace BatteryHealthMonitor.Controls;

public sealed class ChartSeries
{
    public string Label { get; set; } = string.Empty;
    public Color Color { get; set; } = Colors.Cyan;
    public bool FillArea { get; set; }
    public bool Dashed { get; set; }
    public List<double> Values { get; set; } = new();
}

public sealed class SparklineChartControl : FrameworkElement
{
    private List<ChartSeries> _series = new();
    private List<string> _xLabels = new();
    private string _unit = string.Empty;
    private double? _forcedMin;
    private double? _forcedMax;

    private bool _isLightMode;

    public void SetTheme(bool isLight)
    {
        _isLightMode = isLight;
        InvalidateVisual();
    }

    public void SetData(
        List<ChartSeries> series,
        List<string>? xLabels = null,
        string unit = "",
        double? minY = null,
        double? maxY = null)
    {
        _series = series ?? new List<ChartSeries>();
        _xLabels = xLabels ?? new List<string>();
        _unit = unit;
        _forcedMin = minY;
        _forcedMax = maxY;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 80 || height < 60) return;

        double padLeft = 52;
        double padRight = 16;
        double padTop = 20;
        double padBottom = 26;

        double plotW = width - padLeft - padRight;
        double plotH = height - padTop - padBottom;
        if (plotW <= 10 || plotH <= 10) return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var axisTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var labelBrush = new SolidColorBrush(_isLightMode ? Color.FromRgb(0x47, 0x55, 0x69) : Color.FromRgb(0x94, 0xA3, 0xB8));
        var gridPen = new Pen(new SolidColorBrush(_isLightMode ? Color.FromArgb(0x50, 0x94, 0xA3, 0xB8) : Color.FromArgb(0x45, 0x47, 0x55, 0x69)), 1);

        var allValues = _series.SelectMany(s => s.Values).ToList();
        if (allValues.Count == 0)
        {
            var emptyText = new FormattedText(
                "Brak danych do wyświetlenia wykresu",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                axisTypeface,
                12,
                labelBrush,
                dpi);
            dc.DrawText(emptyText, new Point(padLeft + (plotW - emptyText.Width) / 2, padTop + (plotH - emptyText.Height) / 2));
            return;
        }

        double minY = _forcedMin ?? Math.Min(0, allValues.Min());
        double maxY = _forcedMax ?? allValues.Max();
        if (Math.Abs(maxY - minY) < 0.01)
        {
            maxY = minY + 10;
        }
        else if (!_forcedMax.HasValue)
        {
            maxY += (maxY - minY) * 0.12;
        }

        // Horizontal grid lines & Y labels
        const int gridSteps = 4;
        for (int i = 0; i <= gridSteps; i++)
        {
            double t = (double)i / gridSteps;
            double y = padTop + plotH * (1.0 - t);
            double val = minY + (maxY - minY) * t;

            dc.DrawLine(gridPen, new Point(padLeft, y), new Point(padLeft + plotW, y));

            string fmt = val >= 1000 ? $"{val:0}" : $"{val:0.#}";
            if (!string.IsNullOrEmpty(_unit)) fmt += $" {_unit}";

            var text = new FormattedText(
                fmt, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                axisTypeface, 10, labelBrush, dpi);
            dc.DrawText(text, new Point(Math.Max(2, padLeft - text.Width - 6), y - text.Height / 2));
        }

        // X labels (first, middle, last)
        if (_xLabels.Count > 0)
        {
            DrawXLabel(dc, _xLabels[0], padLeft, padTop + plotH + 6, axisTypeface, labelBrush, dpi, alignLeft: true);
            if (_xLabels.Count >= 3)
            {
                int mid = _xLabels.Count / 2;
                DrawXLabel(dc, _xLabels[mid], padLeft + plotW / 2, padTop + plotH + 6, axisTypeface, labelBrush, dpi, center: true);
            }
            if (_xLabels.Count >= 2)
            {
                DrawXLabel(dc, _xLabels[_xLabels.Count - 1], padLeft + plotW, padTop + plotH + 6, axisTypeface, labelBrush, dpi, alignRight: true);
            }
        }

        // Plot each series
        foreach (var series in _series)
        {
            if (series.Values.Count == 0) continue;

            var points = new List<Point>(series.Values.Count);
            int count = series.Values.Count;
            for (int i = 0; i < count; i++)
            {
                double x = count == 1 ? padLeft + plotW / 2 : padLeft + plotW * i / (count - 1);
                double norm = (series.Values[i] - minY) / (maxY - minY);
                double y = padTop + plotH * (1.0 - Compat.Clamp(norm, 0.0, 1.0));
                points.Add(new Point(x, y));
            }

            if (series.FillArea && points.Count >= 2)
            {
                var areaGeo = new StreamGeometry();
                using (var ctx = areaGeo.Open())
                {
                    ctx.BeginFigure(new Point(points[0].X, padTop + plotH), true, true);
                    ctx.LineTo(points[0], false, false);
                    for (int i = 1; i < points.Count; i++)
                        ctx.LineTo(points[i], false, false);
                    ctx.LineTo(new Point(points[points.Count - 1].X, padTop + plotH), false, false);
                }

                var fillBrush = new LinearGradientBrush(
                    Color.FromArgb(0x66, series.Color.R, series.Color.G, series.Color.B),
                    Color.FromArgb(0x05, series.Color.R, series.Color.G, series.Color.B),
                    90);
                dc.DrawGeometry(fillBrush, null, areaGeo);
            }

            var linePen = new Pen(new SolidColorBrush(series.Color), 2.2)
            {
                LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            if (series.Dashed)
                linePen.DashStyle = new DashStyle(new double[] { 4, 3 }, 0);

            if (points.Count == 1)
            {
                dc.DrawEllipse(new SolidColorBrush(series.Color), null, points[0], 3.5, 3.5);
            }
            else
            {
                var lineGeo = new StreamGeometry();
                using (var ctx = lineGeo.Open())
                {
                    ctx.BeginFigure(points[0], false, false);
                    for (int i = 1; i < points.Count; i++)
                        ctx.LineTo(points[i], true, false);
                }
                dc.DrawGeometry(null, linePen, lineGeo);

                // Endpoint dot
                dc.DrawEllipse(new SolidColorBrush(series.Color), null, points[points.Count - 1], 3.5, 3.5);
            }
        }

        // Legend (top-right)
        double legendX = padLeft + plotW;
        for (int i = _series.Count - 1; i >= 0; i--)
        {
            var s = _series[i];
            if (string.IsNullOrEmpty(s.Label)) continue;

            var txt = new FormattedText(
                s.Label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                axisTypeface, 10.5, new SolidColorBrush(_isLightMode ? Color.FromRgb(0x33, 0x41, 0x55) : Color.FromRgb(0xCB, 0xD5, 0xE1)), dpi);

            legendX -= txt.Width;
            dc.DrawText(txt, new Point(legendX, 2));
            legendX -= 14;
            dc.DrawRoundedRectangle(new SolidColorBrush(s.Color), null, new Rect(legendX, 7, 10, 4), 2, 2);
            legendX -= 14;
        }
    }

    private static void DrawXLabel(
        DrawingContext dc, string text, double x, double y,
        Typeface tf, Brush brush, double dpi,
        bool alignLeft = false, bool center = false, bool alignRight = false)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tf, 10, brush, dpi);
        double drawX = x;
        if (center) drawX = x - ft.Width / 2;
        else if (alignRight) drawX = x - ft.Width;
        dc.DrawText(ft, new Point(drawX, y));
    }
}
