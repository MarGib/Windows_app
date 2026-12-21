using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using WifiBluetoothRadar.Models;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FlowDirection = System.Windows.FlowDirection;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace WifiBluetoothRadar.Controls;

public sealed class ChannelSpectrumControl : FrameworkElement
{
    private List<WifiNetworkEntry> _networks = new();
    private string _band = "2.4 GHz";
    private bool _isLight;

    private static readonly Color[] Palette =
    {
        Color.FromRgb(0x38, 0xBD, 0xF8),
        Color.FromRgb(0x22, 0xC5, 0x5E),
        Color.FromRgb(0xF5, 0x9E, 0x0B),
        Color.FromRgb(0xA8, 0x55, 0xF7),
        Color.FromRgb(0xEC, 0x48, 0x99),
        Color.FromRgb(0x14, 0xB8, 0xA6),
        Color.FromRgb(0xEF, 0x44, 0x44),
        Color.FromRgb(0x63, 0x66, 0xF1),
        Color.FromRgb(0x84, 0xCC, 0x16),
        Color.FromRgb(0xF9, 0x73, 0x16)
    };

    public void UpdateData(List<WifiNetworkEntry> networks, string band, bool isLightTheme)
    {
        _networks = networks ?? new List<WifiNetworkEntry>();
        _band = band;
        _isLight = isLightTheme;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 80 || h < 60) return;

        double padL = 56, padR = 16, padT = 22, padB = 26;
        double plotW = w - padL - padR;
        double plotH = h - padT - padB;

        var gridColor = _isLight ? Color.FromArgb(60, 100, 116, 139) : Color.FromArgb(50, 148, 163, 184);
        var textColor = _isLight ? Color.FromRgb(51, 65, 85) : Color.FromRgb(148, 163, 184);
        var gridPen = new Pen(new SolidColorBrush(gridColor), 1);
        var textBrush = new SolidColorBrush(textColor);
        var tf = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var tfBold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // Horizontal dBm lines (-100 to -30)
        int[] dbmSteps = { -30, -50, -70, -90, -100 };
        foreach (int dbm in dbmSteps)
        {
            double y = padT + plotH * (1.0 - (dbm + 100) / 70.0);
            dc.DrawLine(gridPen, new Point(padL, y), new Point(w - padR, y));
            var ft = new FormattedText($"{dbm} dBm", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 10, textBrush, dpi);
            dc.DrawText(ft, new Point(2, y - ft.Height / 2));
        }

        // X axis channels
        double minCh, maxCh;
        int[] labelChannels;
        if (_band == "2.4 GHz")
        {
            minCh = -1;
            maxCh = 15;
            labelChannels = Enumerable.Range(1, 13).ToArray();
        }
        else if (_band == "6 GHz")
        {
            minCh = 1;
            maxCh = 233;
            labelChannels = new[] { 5, 21, 37, 53, 69, 85, 101, 117, 133, 149, 165, 181, 197, 213, 229 };
        }
        else
        {
            minCh = 32;
            maxCh = 170;
            labelChannels = new[] { 36, 44, 52, 60, 100, 112, 124, 136, 149, 157, 165 };
        }

        double ChToX(double ch) => padL + plotW * ((ch - minCh) / (maxCh - minCh));
        double DbmToY(double dbm) => padT + plotH * (1.0 - Math.Max(0, Math.Min(70, dbm + 100)) / 70.0);

        foreach (int ch in labelChannels)
        {
            double x = ChToX(ch);
            dc.DrawLine(gridPen, new Point(x, padT), new Point(x, padT + plotH));
            var ft = new FormattedText(ch.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 10, textBrush, dpi);
            dc.DrawText(ft, new Point(x - ft.Width / 2, padT + plotH + 5));
        }

        // Render AP bell curves
        var bandNets = _networks
            .Where(n => n.Band == _band && n.Channel > 0)
            .OrderByDescending(n => n.RssiDbm)
            .Take(16)
            .ToList();

        double halfWidth = _band == "2.4 GHz" ? 2.2 : 3.5;

        for (int i = 0; i < bandNets.Count; i++)
        {
            var ap = bandNets[i];
            var baseColor = ap.IsConnected ? Color.FromRgb(0x22, 0xC5, 0x5E) : Palette[i % Palette.Length];
            var strokeBrush = new SolidColorBrush(baseColor);
            var fillBrush = new SolidColorBrush(Color.FromArgb(ap.IsConnected ? (byte)65 : (byte)32, baseColor.R, baseColor.G, baseColor.B));
            var pen = new Pen(strokeBrush, ap.IsConnected ? 2.4 : 1.6);

            double xLeft = ChToX(ap.Channel - halfWidth);
            double xRight = ChToX(ap.Channel + halfWidth);
            double xPeak = ChToX(ap.Channel);
            double yBase = padT + plotH;
            double yPeak = DbmToY(Math.Max(-98, Math.Min(-30, ap.RssiDbm)));

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(xLeft, yBase), true, true);
                ctx.QuadraticBezierTo(new Point(xLeft + (xPeak - xLeft) * 0.45, yPeak), new Point(xPeak, yPeak), true, true);
                ctx.QuadraticBezierTo(new Point(xRight - (xRight - xPeak) * 0.45, yPeak), new Point(xRight, yBase), true, true);
            }
            geo.Freeze();
            dc.PushClip(new RectangleGeometry(new Rect(padL, padT - 18, plotW, plotH + 20)));
            dc.DrawGeometry(fillBrush, pen, geo);
            dc.Pop();

            // Label strongest 10 APs cleanly
            if (i < 10)
            {
                string label = ap.Ssid.Length > 14 ? ap.Ssid.Substring(0, 13) + "…" : ap.Ssid;
                if (ap.IsConnected) label = "★ " + label;
                var ft = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, ap.IsConnected ? tfBold : tf, 9.5, strokeBrush, dpi);
                double lx = Math.Max(padL, Math.Min(w - padR - ft.Width, xPeak - ft.Width / 2));
                double ly = Math.Max(2, yPeak - ft.Height - 2);
                dc.DrawText(ft, new Point(lx, ly));
            }
        }

        if (bandNets.Count == 0)
        {
            var ft = new FormattedText($"No {_band} access points detected", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 12, textBrush, dpi);
            dc.DrawText(ft, new Point(padL + (plotW - ft.Width) / 2, padT + (plotH - ft.Height) / 2));
        }
    }
}
