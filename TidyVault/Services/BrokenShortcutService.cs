using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;

namespace TidyVault.Services;

public static class BrokenShortcutService
{
    public static Task<(int Scanned, int Removed, List<string> Names)> CleanBrokenShortcutsAsync()
    {
        return Task.Run(() =>
        {
            int scanned = 0, removed = 0;
            var names = new List<string>();
            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
            };

            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return (0, 0, names);
            object? shell = Activator.CreateInstance(shellType);
            if (shell == null) return (0, 0, names);

            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (var lnk in Directory.GetFiles(root, "*.lnk", System.IO.SearchOption.AllDirectories))
                {
                    scanned++;
                    try
                    {
                        object? shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                        if (shortcut == null) continue;
                        string target = (shortcut.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, shortcut, null) as string) ?? "";
                        if (string.IsNullOrWhiteSpace(target)) continue;
                        if (target.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!File.Exists(target) && !Directory.Exists(target))
                        {
                            FileSystem.DeleteFile(lnk, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                            names.Add(Path.GetFileName(lnk));
                            removed++;
                        }
                    }
                    catch { }
                }
            }
            return (scanned, removed, names);
        });
    }
}
