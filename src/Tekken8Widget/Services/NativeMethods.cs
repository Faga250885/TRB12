using System.Runtime.InteropServices;

namespace Tekken8Widget.Services;

internal static class NativeMethods
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;

    private static readonly nint HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(nint hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(nint hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    // Makes the window click-through: mouse events fall through to whatever is beneath it (the
    // game) instead of being captured by this HUD, since it's meant to be glanced at, not clicked.
    public static void MakeClickThrough(nint hWnd)
    {
        int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
        SetWindowLong(hWnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_LAYERED);
    }

    // WPF's Window.Topmost only ranks the window among other topmost windows by whichever was
    // shown/activated most recently - a game (or any other always-on-top overlay) that raises
    // itself afterward can still stack above us. Re-asserting HWND_TOPMOST periodically is the
    // same trick RTSS/Discord's overlay use to keep winning that race.
    public static void ForceTopmost(nint hWnd)
    {
        SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
