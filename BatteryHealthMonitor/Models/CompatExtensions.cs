using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace BatteryHealthMonitor;

internal static class Compat
{
    public static double Clamp(double value, double min, double max) =>
        value < min ? min : (value > max ? max : value);

    public static int Clamp(int value, int min, int max) =>
        value < min ? min : (value > max ? max : value);

    public static bool ContainsIgnoreCase(this string source, string value) =>
        !string.IsNullOrEmpty(source) &&
        source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;

    public static string ReplaceIgnoreCase(this string source, string oldValue, string newValue)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(oldValue))
            return source;

        int idx = source.IndexOf(oldValue, StringComparison.OrdinalIgnoreCase);
        while (idx >= 0)
        {
            source = source.Remove(idx, oldValue.Length).Insert(idx, newValue);
            idx = source.IndexOf(oldValue, idx + newValue.Length, StringComparison.OrdinalIgnoreCase);
        }
        return source;
    }

    public static Task WaitForExitAsyncCompat(this Process process) =>
        Task.Run(() => process.WaitForExit());
}
