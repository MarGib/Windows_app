using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovaCommander.Models;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using DataGrid = System.Windows.Controls.DataGrid;
using ListBox = System.Windows.Controls.ListBox;
using MessageBox = System.Windows.MessageBox;
using TextBox = System.Windows.Controls.TextBox;

namespace NovaCommander.Services;

public static class ProDialogsService
{
    // #2 Browse Inside ZIP Archive like a Folder + Extract single file
    public static void ShowZipBrowser(Window owner, string zipPath, string extractDest)
    {
        bool pl = LocalizationService.CurrentCode == "pl";
        var entries = new List<ZipRow>();
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            foreach (var e in zip.Entries.OrderBy(x => x.FullName))
                entries.Add(new ZipRow { FullName = e.FullName, Size = FileEntryItem.FormatBytes(e.Length), Compressed = FileEntryItem.FormatBytes(e.CompressedLength) });
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "ZIP", MessageBoxButton.OK, MessageBoxImage.Error); return; }

        var win = new Window
        {
            Title = $"ZIP — {Path.GetFileName(zipPath)} ({entries.Count})",
            Width = 760, Height = 500, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (Brush)owner.FindResource("BgPopup")
        };
        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var grid = new DataGrid { ItemsSource = entries, AutoGenerateColumns = false, IsReadOnly = true };
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Ścieżka w archiwum" : "Entry Path", Binding = new System.Windows.Data.Binding("FullName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Rozmiar" : "Size", Binding = new System.Windows.Data.Binding("Size"), Width = 95 });
        grid.Columns.Add(new DataGridTextColumn { Header = pl ? "Skompres." : "Packed", Binding = new System.Windows.Data.Binding("Compressed"), Width = 95 });
        Grid.SetRow(grid, 0); root.Children.Add(grid);

        var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var bOne = new Button { Content = pl ? "📂 Wypakuj zaznaczony" : "📂 Extract selected", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 6, 0) };
        var bAll = new Button { Content = pl ? "📦 Wypakuj wszystko" : "📦 Extract all", Style = (Style)owner.FindResource("PrimaryButton") };
        bOne.Click += (_, _) =>
        {
            if (grid.SelectedItem is not ZipRow r) return;
            try
            {
                string fullRoot = Path.GetFullPath(extractDest).TrimEnd('\\') + "\\";
                string outPath = Path.GetFullPath(Path.Combine(extractDest, r.FullName.Replace('/', '\\')));
                if (!outPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) return;
                using var zip = ZipFile.OpenRead(zipPath);
                var e = zip.GetEntry(r.FullName);
                if (e != null && !string.IsNullOrEmpty(e.Name))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                    e.ExtractToFile(outPath, true);
                    MessageBox.Show($"Extracted: {outPath}", "ZIP", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "ZIP"); }
        };
        bAll.Click += async (_, _) =>
        {
            await FileSystemService.UnpackZipAsync(zipPath, Path.Combine(extractDest, Path.GetFileNameWithoutExtension(zipPath)));
            win.Close();
        };
        btns.Children.Add(bOne); btns.Children.Add(bAll);
        Grid.SetRow(btns, 1); root.Children.Add(btns);
        win.Content = root; win.ShowDialog();
    }

    private sealed class ZipRow { public string FullName { get; set; } = ""; public string Size { get; set; } = ""; public string Compressed { get; set; } = ""; }

    // #3 Side-by-Side Text / Code Diff Viewer
    public static void ShowDiffDialog(Window owner, string leftFile, string rightFile)
    {
        if (!File.Exists(leftFile) || !File.Exists(rightFile)) return;
        var lLines = File.ReadAllLines(leftFile, Encoding.UTF8);
        var rLines = File.ReadAllLines(rightFile, Encoding.UTF8);
        int max = Math.Min(2000, Math.Max(lLines.Length, rLines.Length));
        var sb = new StringBuilder();
        int diffs = 0;
        for (int i = 0; i < max; i++)
        {
            string l = i < lLines.Length ? lLines[i] : "<EOF>";
            string r = i < rLines.Length ? rLines[i] : "<EOF>";
            if (l != r)
            {
                diffs++;
                sb.AppendLine($"[Line {i + 1}] ≠");
                sb.AppendLine($"  - L: {l}");
                sb.AppendLine($"  + R: {r}");
            }
        }
        if (diffs == 0) sb.AppendLine("Files are 100% identical!");

        var win = new Window
        {
            Title = $"Diff — {Path.GetFileName(leftFile)} ↔ {Path.GetFileName(rightFile)} ({diffs} diff lines)",
            Width = 900, Height = 580, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (Brush)owner.FindResource("BgPopup")
        };
        win.Content = new TextBox
        {
            Text = sb.ToString(), IsReadOnly = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = (Brush)owner.FindResource("BgInput"), Foreground = (Brush)owner.FindResource("TextPrimary"),
            FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12, Padding = new Thickness(12)
        };
        win.ShowDialog();
    }

    // #19 Metadata / EXIF Viewer Dialog
    public static void ShowMetadataDialog(Window owner, string path)
    {
        if (!File.Exists(path)) return;
        var win = new Window
        {
            Title = $"Metadata / EXIF — {Path.GetFileName(path)}",
            Width = 520, Height = 360, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (Brush)owner.FindResource("BgPopup")
        };
        win.Content = new TextBox
        {
            Text = ProToolsService.ReadMetadata(path), IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            Background = (Brush)owner.FindResource("BgInput"), Foreground = (Brush)owner.FindResource("TextPrimary"),
            FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12, Padding = new Thickness(14)
        };
        win.ShowDialog();
    }

    // #24 Theme Preset Picker (Dark Ocean, Dracula, Solarized, High Contrast, Light Clean)
    public static string? ShowThemePicker(Window owner)
    {
        string? chosen = null;
        var win = new Window
        {
            Title = "Theme Creator / Presets", Width = 360, Height = 290, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (Brush)owner.FindResource("BgPopup")
        };
        var sp = new StackPanel { Margin = new Thickness(16) };
        foreach (var (id, label) in new[] { ("dark", "🌊 Dark Ocean"), ("dracula", "🧛 Dracula"), ("solarized", "🌅 Solarized Dark"), ("contrast", "⚡ High Contrast"), ("light", "☀ Light Clean") })
        {
            var b = new Button { Content = label, Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(12, 8, 12, 8) };
            b.Click += (_, _) => { chosen = id; win.DialogResult = true; };
            sp.Children.Add(b);
        }
        win.Content = sp;
        return win.ShowDialog() == true ? chosen : null;
    }

    // #15 Custom Macros / Script Buttons Manager
    public static void ShowMacrosDialog(Window owner, string activePath)
    {
        var macros = ProToolsService.LoadMacros();
        var win = new Window
        {
            Title = "Custom Macros & Scripts", Width = 580, Height = 380,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (Brush)owner.FindResource("BgPopup")
        };
        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var lb = new ListBox { Background = (Brush)owner.FindResource("BgInput"), Foreground = (Brush)owner.FindResource("TextPrimary") };
        foreach (var m in macros) lb.Items.Add($"{m.Label}  →  {m.Command}");
        Grid.SetRow(lb, 0); root.Children.Add(lb);

        var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        var bAdd = new Button { Content = "+ Add", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 6, 0) };
        var bRun = new Button { Content = "▶ Run in folder", Style = (Style)owner.FindResource("PrimaryButton") };
        bAdd.Click += (_, _) =>
        {
            string? lbl = DialogsService.PromptText(win, "Macro Name", "Label:", "List files");
            if (string.IsNullOrWhiteSpace(lbl)) return;
            string? cmd = DialogsService.PromptText(win, "Command", "Command ({dir} = active path):", "cmd /c dir \"{dir}\"");
            if (string.IsNullOrWhiteSpace(cmd)) return;
            macros.Add((lbl!, cmd!));
            ProToolsService.SaveMacros(macros);
            lb.Items.Add($"{lbl}  →  {cmd}");
        };
        bRun.Click += (_, _) =>
        {
            if (lb.SelectedIndex < 0 || lb.SelectedIndex >= macros.Count) return;
            string cmd = macros[lb.SelectedIndex].Command.Replace("{dir}", activePath);
            try { Process.Start(new ProcessStartInfo("cmd.exe", $"/k {cmd}") { WorkingDirectory = activePath, UseShellExecute = true }); } catch { }
        };
        row.Children.Add(bAdd); row.Children.Add(bRun);
        Grid.SetRow(row, 1); root.Children.Add(row);
        win.Content = root; win.ShowDialog();
    }
}
