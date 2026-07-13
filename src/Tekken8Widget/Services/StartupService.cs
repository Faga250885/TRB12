using System.Diagnostics;
using Microsoft.Win32;

namespace Tekken8Widget.Services;

// Toggles a HKCU Run-key entry so the widget launches at Windows logon without needing admin
// rights. It doesn't literally hook "Tekken 8 starting" (Windows has no lightweight event for
// that) - it just means the widget is always resident, ready to show itself the moment its own
// GameDetectionService notices Tekken 8 running, same as if it had been started by hand.
public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Tekken8Widget";

    public static bool IsEnabled()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(ValueName) is string existing &&
               string.Equals(existing.Trim('"'), ExePath, StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled)
    {
        using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);

        if (enabled)
            key.SetValue(ValueName, $"\"{ExePath}\"");
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private static string ExePath => Process.GetCurrentProcess().MainModule!.FileName!;
}
