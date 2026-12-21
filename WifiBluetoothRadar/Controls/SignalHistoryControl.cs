using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using WifiBluetoothRadar.Models;
using Color = System.Windows.Media.Color;
using FlowDirection = System.Windows.FlowDirection;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace WifiBluetoothRadar.Controls;

public sealed class SignalHistoryControl : FrameworkElement
{
    private List<SignalSample> _samples = new();
    private bool _isLight;

    public void UpdateSamples(List<SignalSample> samples, bool isLightTheme)
    {
        _samples = samples ?? new List<SignalSample>();
        _isLight = isLightTheme;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 80 || h < 60) return;

        double padL = 42, padR = 14, padT = 16, padB = 24;
        double plotW = w - padL - padR;
        double plotH = h - padT - padB;

        var gridColor = _isLight ? Color.FromArgb(60, 100, 116, 139) : Color.FromArgb(50, 148, 163, 184);
        var textColor = _isLight ? Color.FromRgb(51, 65, 85) : Color.FromRgb(148, 163, 184);
        var gridPen = new Pen(new SolidColorBrush(gridColor), 1);
        var textBrush = new SolidColorBrush(textColor);
        var tf = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        int[] pctLines = { 100, 80, 60, 40, 20, 0 };
        foreach (int p in pctLines)
        {
            double y = padT + plotH * (1.0 - p / 100.0);
            dc.DrawLine(gridPen, new Point(padL, y), new Point(w - padR, y));
            var ft = new FormattedText($"{p}%", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 10, textBrush, dpi);
            dc.DrawText(ft, new Point(4, y - ft.Height / 2));
        }

        if (_samples.Count < 2)
        {
            var ft = new FormattedText("Waiting for live signal samples...", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 12, textBrush, dpi);
            dc.DrawText(ft, new Point(padL + (plotW - ft.Width) / 2, padT + (plotH - ft.Height) / 2));
            return;
        }

        var lineColor = Color.FromRgb(0x38, 0xBD, 0xF8);
        var last = _samples[_samples.Count - 1];
        if (last.SignalPercent >= 75) lineColor = Color.FromRgb(0x22, 0xC5, 0x5E);
        else if (last.SignalPercent < 45) lineColor = Color.FromRgb(0xF5, 0x9E, 0x0B);

        var linePen = new Pen(new SolidColorBrush(lineColor), 2.4);
        var fillBrush = new LinearGradientBrush(
            Color.FromArgb(85, lineColor.R, lineColor.G, lineColor.B),
            Color.FromArgb(8, lineColor.R, lineColor.G, lineColor.B),
            new Point(0, 0), new Point(0, 1));

        int maxCount = Math.Max(2, _samples.Count);
        Point GetPt(int idx)
        {
            double x = padL + plotW * ((double)idx / (maxCount - 1));
            double y = padT + plotH * (1.0 - Math.Max(0, Math.Min(100, _samples[idx].SignalPercent)) / 100.0);
            return new Point(x, y);
        }

        var areaGeo = new StreamGeometry();
        var lineGeo = new StreamGeometry();
        using (var aCtx = areaGeo.Open())
        using (var lCtx = lineGeo.Open())
        {
            var p0 = GetPt(0);
            aCtx.BeginFigure(new Point(p0.X, padT + plotH), true, true);
            aCtx.LineTo(p0, true, true);
            lCtx.BeginFigure(p0, false, false);

            for (int i = 1; i < _samples.Count; i++)
            {
                var pt = GetPt(i);
                aCtx.LineTo(pt, true, true);
                lCtx.LineTo(pt, true, true);
            }
            var pLast = GetPt(_samples.Count - 1);
            aCtx.LineTo(new Point(pLast.X, padT + plotH), true, true);
        }
        areaGeo.Freeze();
        lineGeo.Freeze();

        dc.DrawGeometry(fillBrush, null, areaGeo);
        dc.DrawGeometry(null, linePen, lineGeo);

        // Draw checkpoint markers
        var markerBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
        for (int i = 0; i < _samples.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(_samples[i].Label))
            {
                var pt = GetPt(i);
                dc.DrawEllipse(markerBrush, null, pt, 4.5, 4.5);
                var lbl = new FormattedText(_samples[i].Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 9.5, markerBrush, dpi);
                dc.DrawText(lbl, new Point(Math.Max(padL, Math.Min(w - padR - lbl.Width, pt.X - lbl.Width / 2)), Math.Max(0, pt.Y - lbl.Height - 4)));
            }
        }

        // First / last timestamps
        var tFirst = new FormattedText(_samples[0].Timestamp.ToString("HH:mm:ss"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 10, textBrush, dpi);
        var tLast = new FormattedText(last.Timestamp.ToString("HH:mm:ss"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 10, textBrush, dpi);
        dc.DrawText(tFirst, new Point(padL, padT + plotH + 5));
        dc.DrawText(tLast, new Point(w - padR - tLast.Width, padT + plotH + 5));
    }
}
