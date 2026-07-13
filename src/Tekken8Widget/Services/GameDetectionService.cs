using System.Diagnostics;

namespace Tekken8Widget.Services;

// Tekken 8 runs on Unreal Engine, so like most UE games its actual executable is the generic
// "<Project>-Win64-Shipping.exe" rather than something named "Tekken8.exe". If a future patch
// renames it, update processName below (or pass a different one in) - Process.GetProcessesByName
// matches without the .exe suffix.
public sealed class GameDetectionService(string processName)
{
    public bool IsRunning()
    {
        Process[] processes = Process.GetProcessesByName(processName);
        foreach (Process p in processes)
            p.Dispose();
        return processes.Length > 0;
    }

    // The actual moment the game process launched - a more direct "how long have I been playing"
    // than anything derived from match history, and needs no Steam API/auth to get at.
    public DateTimeOffset? GetStartTime()
    {
        Process[] processes = Process.GetProcessesByName(processName);
        try
        {
            return processes.Length > 0 ? new DateTimeOffset(processes[0].StartTime) : null;
        }
        finally
        {
            foreach (Process p in processes)
                p.Dispose();
        }
    }
}
