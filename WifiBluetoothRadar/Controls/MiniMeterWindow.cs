using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace WifiBluetoothRadar.Controls;

/// <summary>
/// Sleek Always-on-Top floating HUD mini-meter for walking around the apartment.
/// </summary>
public sealed class MiniMeterWindow : Window
{
    private readonly TextBlock _txtPct;
    private readonly TextBlock _txtRssi;
    private readonly TextBlock _txtMeta;
    private readonly TextBlock _txtSsid;

    public MiniMeterWindow()
    {
        Title = "Wi-Fi HUD";
        Width = 250;
        Height = 92;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Background = System.Windows.Media.Brushes.Transparent;
        Left = SystemParameters.WorkArea.Right - 270;
        Top = SystemParameters.WorkArea.Top + 20;

        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };

        var border = new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(232, 15, 23, 42)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(12, 8, 12, 8)
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new DockPanel();
        var closeBtn = new System.Windows.Controls.Button
        {
            Content = "×",
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0),
            FontSize = 14,
            Cursor = System.Windows.Input.Cursors.Hand,
            Padding = new Thickness(4, 0, 0, 0)
        };
        closeBtn.Click += (_, _) => Hide();
        DockPanel.SetDock(closeBtn, Dock.Right);
        top.Children.Add(closeBtn);

        _txtSsid = new TextBlock { Text = "Wi-Fi HUD", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), TextTrimming = TextTrimming.CharacterEllipsis };
        top.Children.Add(_txtSsid);
        Grid.SetRow(top, 0);

        var mid = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 1) };
        _txtPct = new TextBlock { Text = "—%", FontSize = 26, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(34, 197, 94)) };
        _txtRssi = new TextBlock { Text = "— dBm", FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248)), Margin = new Thickness(10, 0, 0, 4), VerticalAlignment = VerticalAlignment.Bottom };
        mid.Children.Add(_txtPct);
        mid.Children.Add(_txtRssi);
        Grid.SetRow(mid, 1);

        _txtMeta = new TextBlock { Text = "Rx/Tx: — Mbps • BT: —", FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)) };
        Grid.SetRow(_txtMeta, 2);

        root.Children.Add(top);
        root.Children.Add(mid);
        root.Children.Add(_txtMeta);
        border.Child = root;
        Content = border;
    }

    public void UpdateStats(string ssid, int pct, int rssi, int ch, uint rxMbps, uint txMbps, int btCount)
    {
        _txtSsid.Text = $"{ssid} (Ch {ch})";
        _txtPct.Text = $"{pct}%";
        _txtPct.Foreground = new SolidColorBrush(
            pct >= 75 ? Color.FromRgb(34, 197, 94) :
            pct >= 50 ? Color.FromRgb(245, 158, 11) :
            Color.FromRgb(239, 68, 68));
        _txtRssi.Text = $"{rssi} dBm";
        _txtMeta.Text = $"Rx {rxMbps} / Tx {txMbps} Mbps  •  BT: {btCount}";
    }
}
