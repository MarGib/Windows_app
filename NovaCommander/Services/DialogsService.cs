using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovaCommander.Models;
using Color = System.Windows.Media.Color;
using TextBox = System.Windows.Controls.TextBox;
using ComboBox = System.Windows.Controls.ComboBox;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ListBox = System.Windows.Controls.ListBox;
using MessageBox = System.Windows.MessageBox;

namespace NovaCommander.Services;

public static class DialogsService
{
    public static string? PromptText(Window owner, string title, string label, string initial = "")
    {
        string? res = null;
        var win = new Window
        {
            Title = title, Width = 430, Height = 175, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPopup")
        };
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = label, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), Margin = new Thickness(0, 0, 0, 6), FontSize = 12 });
        var tb = new TextBox { Text = initial, Style = (Style)owner.FindResource("SearchFieldStyle") };
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var ok = new Button { Content = "OK", IsDefault = true, Style = (Style)owner.FindResource("PrimaryButton"), Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(0, 0, 6, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Style = (Style)owner.FindResource("ActionButton"), Padding = new Thickness(14, 5, 14, 5) };
        ok.Click += (_, _) => { res = tb.Text; win.DialogResult = true; };
        row.Children.Add(ok); row.Children.Add(cancel);
        sp.Children.Add(tb); sp.Children.Add(row);
        win.Content = sp;
        tb.SelectAll(); tb.Focus();
        return win.ShowDialog() == true ? res : null;
    }

    public static (RemoteSite? Site, string? Password) ShowSiteManager(Window owner)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        var sites = RemoteClientService.LoadSites();
        RemoteSite? chosen = null;
        string? chosenPw = null;

        var win = new Window
        {
            Title = pl ? "Menedżer serwerów — FTP / FTPS / SFTP" : "Site Manager — FTP / FTPS / SFTP",
            Width = 680, Height = 440,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPopup")
        };

        var root = new Grid { Margin = new Thickness(14) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lb = new ListBox
        {
            Background = (System.Windows.Media.Brush)owner.FindResource("BgInput"),
            Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary"),
            BorderBrush = (System.Windows.Media.Brush)owner.FindResource("BorderControl"),
            DisplayMemberPath = "Name",
            Margin = new Thickness(0, 0, 12, 0)
        };
        foreach (var s in sites) lb.Items.Add(s);
        Grid.SetColumn(lb, 0);
        root.Children.Add(lb);

        var form = new StackPanel();
        TextBox Field(string lbl, string val = "")
        {
            form.Children.Add(new TextBlock { Text = lbl, FontSize = 11, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), Margin = new Thickness(0, 6, 0, 2) });
            var tb = new TextBox { Text = val, Style = (Style)owner.FindResource("SearchFieldStyle") };
            form.Children.Add(tb);
            return tb;
        }

        var tbName = Field(pl ? "Nazwa połączenia" : "Site Name", "My Server");
        form.Children.Add(new TextBlock { Text = pl ? "Protokół" : "Protocol", FontSize = 11, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), Margin = new Thickness(0, 6, 0, 2) });
        var cmbProto = new ComboBox { ItemsSource = new[] { "FTP", "FTPS", "SFTP" }, SelectedIndex = 0, Height = 28 };
        form.Children.Add(cmbProto);
        var tbHost = Field(pl ? "Host / IP" : "Host / IP", "");
        var tbPort = Field(pl ? "Port (21 FTP/FTPS, 22 SFTP)" : "Port (21 FTP/FTPS, 22 SFTP)", "21");
        var tbUser = Field(pl ? "Użytkownik" : "Username", "anonymous");
        form.Children.Add(new TextBlock { Text = pl ? "Hasło (tylko na sesję — nie jest zapisywane)" : "Password (session only — never saved to disk)", FontSize = 11, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), Margin = new Thickness(0, 6, 0, 2) });
        var pb = new PasswordBox { Padding = new Thickness(6, 4, 6, 4), Background = (System.Windows.Media.Brush)owner.FindResource("BgInput"), Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary") };
        form.Children.Add(pb);
        var tbPath = Field(pl ? "Ścieżka zdalna" : "Remote Path", "/");

        lb.SelectionChanged += (_, _) =>
        {
            if (lb.SelectedItem is RemoteSite s)
            {
                tbName.Text = s.Name; cmbProto.SelectedItem = s.Protocol; tbHost.Text = s.Host;
                tbPort.Text = s.Port.ToString(); tbUser.Text = s.Username; tbPath.Text = s.RemotePath;
            }
        };
        cmbProto.SelectionChanged += (_, _) =>
        {
            if (cmbProto.SelectedItem is string pr)
                tbPort.Text = pr == "SFTP" ? "22" : "21";
        };

        var btns = new WrapPanel { Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        var bSave = new Button { Content = pl ? "💾 Zapisz" : "💾 Save", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 6, 0) };
        var bDel = new Button { Content = pl ? "🗑 Usuń" : "🗑 Delete", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 6, 0) };
        var bConn = new Button { Content = pl ? "⚡ Połącz" : "⚡ Connect", Style = (Style)owner.FindResource("PrimaryButton") };

        RemoteSite ReadSite()
        {
            int.TryParse(tbPort.Text, out int p);
            string proto = cmbProto.SelectedItem as string ?? "FTP";
            return new RemoteSite
            {
                Name = string.IsNullOrWhiteSpace(tbName.Text) ? tbHost.Text : tbName.Text.Trim(),
                Protocol = proto,
                Host = tbHost.Text.Trim(),
                Port = p > 0 ? p : (proto == "SFTP" ? 22 : 21),
                Username = tbUser.Text.Trim(),
                RemotePath = string.IsNullOrWhiteSpace(tbPath.Text) ? "/" : tbPath.Text.Trim()
            };
        }

        bSave.Click += (_, _) =>
        {
            var s = ReadSite();
            if (string.IsNullOrWhiteSpace(s.Host)) return;
            sites.RemoveAll(x => x.Name.Equals(s.Name, StringComparison.OrdinalIgnoreCase));
            sites.Add(s);
            RemoteClientService.SaveSites(sites);
            lb.Items.Clear(); foreach (var x in sites) lb.Items.Add(x);
        };
        bDel.Click += (_, _) =>
        {
            if (lb.SelectedItem is RemoteSite s) { sites.Remove(s); RemoteClientService.SaveSites(sites); lb.Items.Remove(s); }
        };
        bConn.Click += (_, _) =>
        {
            var s = ReadSite();
            if (string.IsNullOrWhiteSpace(s.Host)) return;
            chosen = s; chosenPw = pb.Password; win.DialogResult = true;
        };

        btns.Children.Add(bSave); btns.Children.Add(bDel); btns.Children.Add(bConn);
        form.Children.Add(btns);
        Grid.SetColumn(form, 1);
        root.Children.Add(form);

        win.Content = root;
        return win.ShowDialog() == true ? (chosen, chosenPw) : (null, null);
    }

    public static int ShowMultiRenameDialog(Window owner, List<FileEntryItem> items)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        var files = items.Where(i => !i.IsParentEntry && !i.IsRemote).ToList();
        if (files.Count == 0) return 0;

        int renamed = 0;
        var win = new Window
        {
            Title = pl ? $"Masowa zmiana nazw ({files.Count} elem.)" : $"Multi-Rename Tool ({files.Count} items)",
            Width = 660, Height = 460,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPopup")
        };

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var inputs = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        inputs.Children.Add(new TextBlock { Text = pl ? "Szukaj: " : "Find: ", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), VerticalAlignment = VerticalAlignment.Center });
        var tbFind = new TextBox { Width = 120, Style = (Style)owner.FindResource("SearchFieldStyle"), Margin = new Thickness(0, 0, 10, 0) };
        inputs.Children.Add(tbFind);
        inputs.Children.Add(new TextBlock { Text = pl ? "Zamień: " : "Replace: ", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), VerticalAlignment = VerticalAlignment.Center });
        var tbRepl = new TextBox { Width = 120, Style = (Style)owner.FindResource("SearchFieldStyle"), Margin = new Thickness(0, 0, 10, 0) };
        inputs.Children.Add(tbRepl);
        inputs.Children.Add(new TextBlock { Text = pl ? "Prefiks: " : "Prefix: ", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), VerticalAlignment = VerticalAlignment.Center });
        var tbPref = new TextBox { Width = 100, Style = (Style)owner.FindResource("SearchFieldStyle") };
        inputs.Children.Add(tbPref);
        Grid.SetRow(inputs, 0);
        root.Children.Add(inputs);

        var preview = new TextBox
        {
            IsReadOnly = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgInput"),
            Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary"),
            FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12, Padding = new Thickness(10)
        };
        Grid.SetRow(preview, 1);
        root.Children.Add(preview);

        List<(FileEntryItem Item, string NewName)> BuildPlan()
        {
            var plan = new List<(FileEntryItem, string)>();
            int idx = 1;
            foreach (var it in files)
            {
                string stem = it.IsDirectory ? it.Name : Path.GetFileNameWithoutExtension(it.Name);
                string ext = it.IsDirectory ? "" : Path.GetExtension(it.Name);
                if (!string.IsNullOrEmpty(tbFind.Text))
                    stem = stem.Replace(tbFind.Text, tbRepl.Text);
                string pref = tbPref.Text.Replace("[C]", idx.ToString("000"));
                plan.Add((it, pref + stem + ext));
                idx++;
            }
            return plan;
        }

        void RefreshPreview()
        {
            var lines = BuildPlan().Select(p => $"{p.Item.Name}   →   {p.NewName}");
            preview.Text = string.Join("\n", lines);
        }

        tbFind.TextChanged += (_, _) => RefreshPreview();
        tbRepl.TextChanged += (_, _) => RefreshPreview();
        tbPref.TextChanged += (_, _) => RefreshPreview();
        RefreshPreview();

        var bApply = new Button { Content = pl ? "✓ Zmień nazwy" : "✓ Apply Rename", Style = (Style)owner.FindResource("PrimaryButton"), HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        bApply.Click += (_, _) =>
        {
            foreach (var (it, newName) in BuildPlan())
            {
                if (newName == it.Name) continue;
                try
                {
                    string dir = Path.GetDirectoryName(it.FullPath)!;
                    string dest = Path.Combine(dir, newName);
                    if (it.IsDirectory) Directory.Move(it.FullPath, dest);
                    else File.Move(it.FullPath, dest);
                    renamed++;
                }
                catch { }
            }
            win.DialogResult = true;
        };
        Grid.SetRow(bApply, 2);
        root.Children.Add(bApply);

        win.Content = root;
        win.ShowDialog();
        return renamed;
    }

    public static void ShowHashesDialog(Window owner, string fileName, string sha256, string md5)
    {
        var win = new Window
        {
            Title = $"Checksums — {fileName}", Width = 580, Height = 210, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPopup")
        };
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = "SHA-256", FontWeight = FontWeights.Bold, Foreground = (System.Windows.Media.Brush)owner.FindResource("AccentBlue"), FontSize = 11 });
        sp.Children.Add(new TextBox { Text = sha256, IsReadOnly = true, Style = (Style)owner.FindResource("SearchFieldStyle"), Margin = new Thickness(0, 2, 0, 10), FontFamily = new System.Windows.Media.FontFamily("Consolas") });
        sp.Children.Add(new TextBlock { Text = "MD5", FontWeight = FontWeights.Bold, Foreground = (System.Windows.Media.Brush)owner.FindResource("AccentGreen"), FontSize = 11 });
        sp.Children.Add(new TextBox { Text = md5, IsReadOnly = true, Style = (Style)owner.FindResource("SearchFieldStyle"), Margin = new Thickness(0, 2, 0, 10), FontFamily = new System.Windows.Media.FontFamily("Consolas") });
        var bCopy = new Button { Content = "📋 Copy SHA-256", Style = (Style)owner.FindResource("PrimaryButton"), HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        bCopy.Click += (_, _) => { try { System.Windows.Clipboard.SetText(sha256); } catch { } win.Close(); };
        sp.Children.Add(bCopy);
        win.Content = sp;
        win.ShowDialog();
    }

    public static bool ShowConfirm(Window owner, string title, string message, bool isDanger = false)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        bool result = false;
        var win = BuildStyledDialogWindow(owner, title, isDanger ? "#EF4444" : "#38BDF8", isDanger ? "🗑" : "?", message, out var btnRow);
        var btnYes = new Button
        {
            Content = pl ? (isDanger ? "🗑 Usuń" : "✓ Tak") : (isDanger ? "🗑 Delete" : "✓ Yes"),
            IsDefault = true,
            Style = (Style)owner.FindResource("PrimaryButton"),
            Padding = new Thickness(18, 6, 18, 6),
            Margin = new Thickness(0, 0, 8, 0)
        };
        if (isDanger) btnYes.Background = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));
        var btnNo = new Button
        {
            Content = pl ? "Nie" : "No",
            IsCancel = true,
            Style = (Style)owner.FindResource("ActionButton"),
            Padding = new Thickness(18, 6, 18, 6)
        };
        btnYes.Click += (_, _) => { result = true; win.Close(); };
        btnNo.Click += (_, _) => { result = false; win.Close(); };
        btnRow.Children.Add(btnYes);
        btnRow.Children.Add(btnNo);
        win.ShowDialog();
        return result;
    }

    public static void ShowInfo(Window owner, string title, string message, string glyph = "ℹ", string accentHex = "#38BDF8")
    {
        var win = BuildStyledDialogWindow(owner, title, accentHex, glyph, message, out var btnRow);
        var btnOk = new Button
        {
            Content = "OK",
            IsDefault = true,
            IsCancel = true,
            Style = (Style)owner.FindResource("PrimaryButton"),
            Padding = new Thickness(24, 6, 24, 6)
        };
        btnOk.Click += (_, _) => win.Close();
        btnRow.Children.Add(btnOk);
        win.ShowDialog();
    }

    private static Window BuildStyledDialogWindow(Window owner, string title, string accentHex, string glyph, string message, out StackPanel btnRow)
    {
        var accent = (SolidColorBrush)new BrushConverter().ConvertFromString(accentHex)!;
        var win = new Window
        {
            Width = 440, SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = System.Windows.Media.Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            ShowInTaskbar = false
        };

        var card = new Border
        {
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPopup"),
            BorderBrush = (System.Windows.Media.Brush)owner.FindResource("BorderControl"),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(12),
            Margin = new Thickness(12),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 6, Opacity = 0.45 }
        };
        var root = new StackPanel { Margin = new Thickness(20, 16, 20, 18) };

        // Draggable header
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        head.MouseLeftButtonDown += (_, _) => { try { win.DragMove(); } catch { } };
        var bClose = new Button { Content = "✕", Width = 26, Height = 26, Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = (System.Windows.Media.Brush)owner.FindResource("TextMuted"), Cursor = System.Windows.Input.Cursors.Hand };
        bClose.Click += (_, _) => win.Close();
        DockPanel.SetDock(bClose, Dock.Right);
        head.Children.Add(bClose);
        head.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary"), VerticalAlignment = VerticalAlignment.Center });
        root.Children.Add(head);

        // Icon + Message
        var body = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
        var iconBadge = new Border
        {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(19),
            Background = new SolidColorBrush(Color.FromArgb(40, accent.Color.R, accent.Color.G, accent.Color.B)),
            BorderBrush = accent, BorderThickness = new Thickness(1.2),
            Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top
        };
        iconBadge.Child = new TextBlock { Text = glyph, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = accent, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(iconBadge, Dock.Left);
        body.Children.Add(iconBadge);
        body.Children.Add(new TextBlock { Text = message, FontSize = 12.5, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, LineHeight = 19 });
        root.Children.Add(body);

        // Action Buttons
        btnRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        root.Children.Add(btnRow);

        card.Child = root;
        win.Content = card;
        return win;
    }

    public sealed class AppSetup
    {
        public bool IsLightTheme { get; set; }
        public bool ShowHidden { get; set; }
        public bool ConfirmDelete { get; set; } = true;
        public int TooltipDelayMs { get; set; } = 1800;
        public int BufferSizeKb { get; set; } = 256;
        public double FontSize { get; set; } = 12;
        public string DefaultSort { get; set; } = "date_desc"; // date_desc, date_asc, name_asc, size_desc, ext_asc
    }

    public static bool ShowSetupDialog(Window owner, AppSetup cfg)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        var win = new Window
        {
            Title = pl ? "Konfiguracja — NovaCommander" : "Setup / Options — NovaCommander",
            Width = 440, Height = 425, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPopup")
        };
        var sp = new StackPanel { Margin = new Thickness(18) };
        var chkLight = new CheckBox { Content = pl ? "Jasny motyw (Light Mode)" : "Light Theme", IsChecked = cfg.IsLightTheme, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary"), Margin = new Thickness(0, 0, 0, 8) };
        var chkHidden = new CheckBox { Content = pl ? "Pokazuj pliki ukryte domyślnie (Ctrl+H)" : "Show hidden files by default (Ctrl+H)", IsChecked = cfg.ShowHidden, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary"), Margin = new Thickness(0, 0, 0, 8) };
        var chkConfirm = new CheckBox { Content = pl ? "Pytaj przed przeniesieniem do Kosza" : "Confirm before moving to Recycle Bin", IsChecked = cfg.ConfirmDelete, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary"), Margin = new Thickness(0, 0, 0, 12) };

        sp.Children.Add(chkLight);
        sp.Children.Add(chkHidden);
        sp.Children.Add(chkConfirm);

        sp.Children.Add(new TextBlock { Text = pl ? "Bufor kopiowania (szybkość dużych transferów):" : "Copy buffer size (large transfer speed):", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 3) });
        var cmbBuf = new ComboBox { ItemsSource = new[] { 64, 256, 1024, 4096 }, SelectedItem = cfg.BufferSizeKb, Height = 28, Margin = new Thickness(0, 0, 0, 10) };
        sp.Children.Add(cmbBuf);

        sp.Children.Add(new TextBlock { Text = pl ? "Opóźnienie dymka podpowiedzi (ms):" : "Hover tooltip delay (ms):", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 3) });
        var tbDelay = new TextBox { Text = cfg.TooltipDelayMs.ToString(), Style = (Style)owner.FindResource("SearchFieldStyle"), Margin = new Thickness(0, 0, 0, 10) };
        sp.Children.Add(tbDelay);

        sp.Children.Add(new TextBlock { Text = pl ? "Rozmiar czcionki listy plików:" : "File list font size:", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 3) });
        var cmbFont = new ComboBox { ItemsSource = new double[] { 11, 11.5, 12, 13, 14 }, SelectedItem = cfg.FontSize, Height = 28, Margin = new Thickness(0, 0, 0, 10) };
        sp.Children.Add(cmbFont);

        sp.Children.Add(new TextBlock { Text = pl ? "Domyślne sortowanie nowych katalogów:" : "Default sort for new folders:", Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 3) });
        var sortOpts = new[]
        {
            new { Id = "date_desc", Label = pl ? "Data (od najnowszych)" : "Date (newest first)" },
            new { Id = "date_asc", Label = pl ? "Data (od najstarszych)" : "Date (oldest first)" },
            new { Id = "name_asc", Label = pl ? "Nazwa (A → Z)" : "Name (A → Z)" },
            new { Id = "size_desc", Label = pl ? "Rozmiar (od największych)" : "Size (largest first)" },
            new { Id = "ext_asc", Label = pl ? "Rozszerzenie (A → Z)" : "Extension (A → Z)" }
        };
        var cmbSort = new ComboBox { ItemsSource = sortOpts, DisplayMemberPath = "Label", SelectedValuePath = "Id", SelectedValue = cfg.DefaultSort, Height = 28 };
        sp.Children.Add(cmbSort);

        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var ok = new Button { Content = pl ? "✓ Zapisz" : "✓ Save", IsDefault = true, Style = (Style)owner.FindResource("PrimaryButton"), Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(0, 0, 6, 0) };
        var cancel = new Button { Content = pl ? "Anuluj" : "Cancel", IsCancel = true, Style = (Style)owner.FindResource("ActionButton"), Padding = new Thickness(12, 5, 12, 5) };
        ok.Click += (_, _) =>
        {
            cfg.IsLightTheme = chkLight.IsChecked == true;
            cfg.ShowHidden = chkHidden.IsChecked == true;
            cfg.ConfirmDelete = chkConfirm.IsChecked == true;
            if (cmbBuf.SelectedItem is int kb) cfg.BufferSizeKb = kb;
            if (int.TryParse(tbDelay.Text, out int ms) && ms >= 200 && ms <= 10000) cfg.TooltipDelayMs = ms;
            if (cmbFont.SelectedItem is double fs) cfg.FontSize = fs;
            if (cmbSort.SelectedValue is string ds) cfg.DefaultSort = ds;
            win.DialogResult = true;
        };
        row.Children.Add(ok); row.Children.Add(cancel);
        sp.Children.Add(row);
        win.Content = sp;
        return win.ShowDialog() == true;
    }
}
