using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using FlowDirection = System.Windows.FlowDirection;

namespace BatteryHealthMonitor.Controls;

public sealed class RingGaugeControl : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(0.0, OnValueChanged));

    private static readonly DependencyProperty AnimatedValueProperty =
        DependencyProperty.Register(nameof(AnimatedValue), typeof(double), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is RingGaugeControl gauge)
        {
            double target = (double)e.NewValue;
            var anim = new DoubleAnimation
            {
                To = target,
                Duration = TimeSpan.FromMilliseconds(550),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            gauge.BeginAnimation(AnimatedValueProperty, anim);
        }
    }

    private double AnimatedValue
    {
        get => (double)GetValue(AnimatedValueProperty);
        set => SetValue(AnimatedValueProperty, value);
    }

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CenterTextProperty =
        DependencyProperty.Register(nameof(CenterText), typeof(string), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata("0%", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AccentBrushProperty =
        DependencyProperty.Register(nameof(AccentBrush), typeof(Brush), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)),
                FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextBrushProperty =
        DependencyProperty.Register(nameof(TextBrush), typeof(Brush), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
                FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SubTextBrushProperty =
        DependencyProperty.Register(nameof(SubTextBrush), typeof(Brush), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty =
        DependencyProperty.Register(nameof(TrackBrush), typeof(Brush), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x27, 0x32, 0x44)),
                FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(RingGaugeControl),
            new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public string CenterText
    {
        get => (string)GetValue(CenterTextProperty);
        set => SetValue(CenterTextProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public Brush SubTextBrush
    {
        get => (Brush)GetValue(SubTextBrushProperty);
        set => SetValue(SubTextBrushProperty, value);
    }

    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double width = ActualWidth;
        double height = ActualHeight;
        double size = Math.Min(width, height);
        if (size <= StrokeThickness * 2) return;

        double radius = (size - StrokeThickness) / 2.0;
        var center = new Point(width / 2.0, height / 2.0);

        // Background track ring
        var trackPen = new Pen(TrackBrush, StrokeThickness);
        dc.DrawEllipse(null, trackPen, center, radius, radius);

        // Active sweep arc (smoothly animated with soft outer glow)
        double ratio = Maximum > 0 ? Compat.Clamp(AnimatedValue / Maximum, 0.0, 1.0) : 0.0;
        if (ratio > 0.001)
        {
            Brush glowBrush = AccentBrush.Clone();
            glowBrush.Opacity = 0.24;
            var glowPen = new Pen(glowBrush, StrokeThickness + 8)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };

            var accentPen = new Pen(AccentBrush, StrokeThickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };

            if (ratio >= 0.999)
            {
                dc.DrawEllipse(null, glowPen, center, radius, radius);
                dc.DrawEllipse(null, accentPen, center, radius, radius);
            }
            else
            {
                double angleRad = (-90.0 + ratio * 360.0) * Math.PI / 180.0;
                var startPoint = new Point(center.X, center.Y - radius);
                var endPoint = new Point(
                    center.X + radius * Math.Cos(angleRad),
                    center.Y + radius * Math.Sin(angleRad));

                var figure = new PathFigure { StartPoint = startPoint };
                figure.Segments.Add(new ArcSegment
                {
                    Point = endPoint,
                    Size = new Size(radius, radius),
                    IsLargeArc = ratio > 0.5,
                    SweepDirection = SweepDirection.Clockwise
                });

                var geometry = new PathGeometry();
                geometry.Figures.Add(figure);
                dc.DrawGeometry(null, glowPen, geometry);
                dc.DrawGeometry(null, accentPen, geometry);
            }
        }

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // Center value text
        var mainText = new FormattedText(
            CenterText ?? string.Empty,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
            Math.Max(16, size * 0.20),
            TextBrush,
            dpi);

        double mainY = string.IsNullOrEmpty(Subtitle)
            ? center.Y - mainText.Height / 2.0
            : center.Y - mainText.Height * 0.68;
        dc.DrawText(mainText, new Point(center.X - mainText.Width / 2.0, mainY));

        // Subtitle
        if (!string.IsNullOrEmpty(Subtitle))
        {
            var subText = new FormattedText(
                Subtitle,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal),
                Math.Max(10, size * 0.08),
                SubTextBrush,
                dpi);
            dc.DrawText(subText, new Point(center.X - subText.Width / 2.0, mainY + mainText.Height + 1));
        }
    }
}
