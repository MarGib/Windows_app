using System;
using System.Drawing;
using System.Windows.Forms;

namespace TidyVault.Services;

public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    public event Action? RestoreRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open TidyVault", null, (_, _) => RestoreRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke());

        _icon = new NotifyIcon { Text = "TidyVault — Clean & Backup", ContextMenuStrip = menu, Visible = true };
        try { _icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Information; }
        catch { _icon.Icon = SystemIcons.Information; }
        _icon.DoubleClick += (_, _) => RestoreRequested?.Invoke();
    }

    public void UpdateTooltip(string text)
    {
        if (text.Length > 63) text = text.Substring(0, 63);
        try { _icon.Text = text; } catch { }
    }

    public void Dispose()
    {
        try { _icon.Visible = false; _icon.Dispose(); } catch { }
    }
}
