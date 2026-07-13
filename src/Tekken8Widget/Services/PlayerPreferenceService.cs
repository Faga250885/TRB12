using Microsoft.Win32;

namespace Tekken8Widget.Services;

// Persists which wank.wavu.wiki player the widget tracks, so a chosen player survives restarts -
// same HKCU pattern as StartupService, just a different key/value.
public static class PlayerPreferenceService
{
    private const string RegistryKeyPath = @"Software\Tekken8Widget";
    private const string ValueName = "PlayerId";

    public static string? GetSavedPlayerId()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, writable: false);
        return key?.GetValue(ValueName) as string;
    }

    public static void SavePlayerId(string playerId)
    {
        using RegistryKey key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
        key.SetValue(ValueName, playerId);
    }
}
