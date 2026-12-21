using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SystemInspector.Services;

public sealed class TrayService : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private readonly NotifyIcon _icon;
    private Icon? _currentIcon;
    private bool _disposed;

    public event Action? RestoreRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open System Inspector", null, (_, _) => RestoreRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Task Manager", null, (_, _) => Launch("taskmgr.exe"));
        menu.Items.Add("Registry Editor", null, (_, _) => Launch("regedit.exe"));
        menu.Items.Add("Device Manager", null, (_, _) => Launch("devmgmt.msc"));
        menu.Items.Add("Disk Management", null, (_, _) => Launch("diskmgmt.msc"));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke());

        _icon = new NotifyIcon
        {
            Text = "System Inspector",
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.DoubleClick += (_, _) => RestoreRequested?.Invoke();
        Update(0, 0);
    }

    public void Update(double cpuPct, double ramPct)
    {
        if (_disposed) return;

        string tip = $"System Inspector\nCPU: {cpuPct:0}% • RAM: {ramPct:0}%";
        if (tip.Length > 63) tip = tip.Substring(0, 63);
        _icon.Text = tip;

        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            Color accent = cpuPct >= 80
                ? Color.FromArgb(239, 68, 68)
                : (cpuPct >= 50 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(56, 189, 248));

            using var bg = new SolidBrush(Color.FromArgb(15, 23, 42));
            using var pen = new Pen(accent, 2.2f);
            g.FillRectangle(bg, 1, 1, 29, 29);
            g.DrawRectangle(pen, 1, 1, 29, 29);

            string txt = $"{(int)Math.Round(cpuPct)}";
            using var font = new Font("Segoe UI", txt.Length >= 3 ? 9.5f : 12.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Color.FromArgb(248, 250, 252));
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(txt, font, brush, new RectangleF(1, 1, 30, 26), sf);

            int barW = Math.Max(2, (int)(24 * Math.Min(100, Math.Max(0, ramPct)) / 100.0));
            using var ramBrush = new SolidBrush(Color.FromArgb(34, 197, 94));
            g.FillRectangle(ramBrush, 4, 26, barW, 2);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            var next = (Icon)Icon.FromHandle(hIcon).Clone();
            _icon.Icon = next;
            _currentIcon?.Dispose();
            _currentIcon = next;
        }
        finally { DestroyIcon(hIcon); }
    }

    private static void Launch(string cmd)
    {
        try { Process.Start(new ProcessStartInfo(cmd) { UseShellExecute = true }); } catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();
        _currentIcon?.Dispose();
    }
}
