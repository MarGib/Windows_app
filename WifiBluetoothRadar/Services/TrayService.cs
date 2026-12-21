using System;
using System.Drawing;
using System.Windows.Forms;

namespace WifiBluetoothRadar.Services;

public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    public event Action? RestoreRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Wi-Fi & BT Radar", null, (_, _) => RestoreRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke());

        _icon = new NotifyIcon
        {
            Text = "Wi-Fi & Bluetooth Radar",
            ContextMenuStrip = menu,
            Visible = true
        };
        try
        {
            var exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _icon.Icon = exeIcon ?? SystemIcons.Information;
        }
        catch { _icon.Icon = SystemIcons.Information; }
        _icon.DoubleClick += (_, _) => RestoreRequested?.Invoke();
    }

    public void Update(string ssid, int signalPct, int rssi, int btCount)
    {
        string text = $"Wi-Fi: {signalPct}% ({rssi} dBm) • BT: {btCount}";
        if (text.Length > 63) text = text.Substring(0, 63);
        try { _icon.Text = text; } catch { }
    }

    public void ShowAlert(string title, string message, ToolTipIcon icon = ToolTipIcon.Info)
    {
        try
        {
            if (message.Length > 200) message = message.Substring(0, 197) + "...";
            _icon.ShowBalloonTip(3500, title, message, icon);
        }
        catch { }
    }

    public void Dispose()
    {
        try
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
        catch { }
    }
}
