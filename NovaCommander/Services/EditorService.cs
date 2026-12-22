using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Button = System.Windows.Controls.Button;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using TextBox = System.Windows.Controls.TextBox;

namespace NovaCommander.Services;

public static class EditorService
{
    public static bool OpenEditor(Window owner, string path)
    {
        if (!File.Exists(path)) return false;
        bool pl = LocalizationService.CurrentCode == "pl";
        bool dirty = false;
        bool savedAny = false;

        string content;
        Encoding enc = Encoding.UTF8;
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length > 2 * 1024 * 1024)
            {
                MessageBox.Show(pl ? "Plik jest większy niż 2 MB — otwieram w Quick Look." : "File exceeds 2 MB — opening in Quick Look.", "Editor", MessageBoxButton.OK, MessageBoxImage.Information);
                QuickLookService.Show(owner, path);
                return false;
            }
            content = enc.GetString(bytes);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Editor", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        var win = new Window
        {
            Title = $"{Path.GetFileName(path)} — NovaCommander Editor",
            Width = 920, Height = 640,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgPrimary")
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Toolbar
        var bar = new Border
        {
            Background = (System.Windows.Media.Brush)owner.FindResource("BgCard"),
            BorderBrush = (System.Windows.Media.Brush)owner.FindResource("BorderSubtle"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 6, 10, 6)
        };
        var dock = new DockPanel();
        var rightTools = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        var tbFind = new TextBox { Width = 160, Style = (Style)owner.FindResource("SearchFieldStyle"), Margin = new Thickness(0, 0, 4, 0), Padding = new Thickness(6, 3, 6, 3) };
        var btnFind = new Button { Content = pl ? "🔍 Szukaj" : "🔍 Find", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnWrap = new Button { Content = pl ? "↩ Zawijanie" : "↩ Wrap", Style = (Style)owner.FindResource("ActionButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnSave = new Button { Content = pl ? "💾 Zapisz (Ctrl+S)" : "💾 Save (Ctrl+S)", Style = (Style)owner.FindResource("PrimaryButton") };
        rightTools.Children.Add(tbFind); rightTools.Children.Add(btnFind); rightTools.Children.Add(btnWrap); rightTools.Children.Add(btnSave);
        DockPanel.SetDock(rightTools, Dock.Right);
        dock.Children.Add(rightTools);
        dock.Children.Add(new TextBlock
        {
            Text = path, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary"),
            FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 10, 0)
        });
        bar.Child = dock;
        Grid.SetRow(bar, 0);
        root.Children.Add(bar);

        // Editor body
        var tb = new TextBox
        {
            Text = content,
            AcceptsReturn = true,
            AcceptsTab = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            FontSize = 13,
            Background = (System.Windows.Media.Brush)owner.FindResource("BgInput"),
            Foreground = (System.Windows.Media.Brush)owner.FindResource("TextPrimary"),
            CaretBrush = (System.Windows.Media.Brush)owner.FindResource("AccentBlue"),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 10, 12, 10)
        };
        Grid.SetRow(tb, 1);
        root.Children.Add(tb);

        // Status bar
        var statusBar = new Border
        {
            Background = (System.Windows.Media.Brush)owner.FindResource("BgCard"),
            BorderBrush = (System.Windows.Media.Brush)owner.FindResource("BorderSubtle"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 4, 12, 4)
        };
        var txtStatus = new TextBlock { FontSize = 11, Foreground = (System.Windows.Media.Brush)owner.FindResource("TextSecondary") };
        statusBar.Child = txtStatus;
        Grid.SetRow(statusBar, 2);
        root.Children.Add(statusBar);

        void UpdateStatus()
        {
            int lines = tb.LineCount;
            int idx = tb.CaretIndex;
            int line = tb.GetLineIndexFromCharacterIndex(idx) + 1;
            int col = idx - tb.GetCharacterIndexFromLineIndex(Math.Max(0, line - 1)) + 1;
            txtStatus.Text = $"{(dirty ? "● " : "")}Ln {line}, Col {col}  •  {lines} {(pl ? "wierszy" : "lines")}  •  {tb.Text.Length:N0} {(pl ? "znaków" : "chars")}  •  UTF-8";
            win.Title = $"{(dirty ? "● " : "")}{Path.GetFileName(path)} — NovaCommander Editor";
        }

        void Save()
        {
            try
            {
                File.WriteAllText(path, tb.Text, enc);
                dirty = false; savedAny = true;
                UpdateStatus();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Save Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        void FindNext()
        {
            string q = tbFind.Text;
            if (string.IsNullOrEmpty(q)) return;
            int start = Math.Min(tb.Text.Length, tb.SelectionStart + tb.SelectionLength);
            int found = tb.Text.IndexOf(q, start, StringComparison.OrdinalIgnoreCase);
            if (found < 0) found = tb.Text.IndexOf(q, 0, StringComparison.OrdinalIgnoreCase);
            if (found >= 0) { tb.Select(found, q.Length); tb.Focus(); }
        }

        tb.TextChanged += (_, _) => { dirty = true; UpdateStatus(); };
        tb.SelectionChanged += (_, _) => UpdateStatus();
        btnSave.Click += (_, _) => Save();
        btnFind.Click += (_, _) => FindNext();
        btnWrap.Click += (_, _) => tb.TextWrapping = tb.TextWrapping == TextWrapping.Wrap ? TextWrapping.NoWrap : TextWrapping.Wrap;
        tbFind.KeyDown += (_, e) => { if (e.Key == Key.Enter) FindNext(); };

        win.PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S) { Save(); e.Handled = true; }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { tbFind.Focus(); tbFind.SelectAll(); e.Handled = true; }
            else if (e.Key == Key.Escape) { win.Close(); e.Handled = true; }
        };
        win.Closing += (_, e) =>
        {
            if (!dirty) return;
            var r = MessageBox.Show(pl ? "Zapisać niezapisane zmiany?" : "Save unsaved changes?", "Editor", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Yes) Save();
            else if (r == MessageBoxResult.Cancel) e.Cancel = true;
        };

        UpdateStatus();
        win.Content = root;
        win.ShowDialog();
        return savedAny;
    }
}
