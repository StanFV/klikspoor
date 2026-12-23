using Klikspoor.Core.Model;
using static Klikspoor.Capture.NativeMethods;

namespace Klikspoor.Capture;

public static class OwnWindows
{
    public static bool Contains(PixelPoint desktopPoint)
    {
        var window = WindowFromPoint(new POINT { X = desktopPoint.X, Y = desktopPoint.Y });
        return window != 0
            && GetWindowThreadProcessId(window, out var processId) != 0
            && processId == Environment.ProcessId;
    }

    /// <summary>Lets clicks fall through to the window below, also for the search for the clicked window.</summary>
    public static void LetClicksThrough(nint window) => SetWindowLongPtr(
        window, GWL_EXSTYLE, (nint)(GetWindowLongPtr(window, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));

    public static PixelRect GetArea(nint window)
    {
        GetWindowRect(window, out var rect);
        return PixelRect.FromEdges(rect.Left, rect.Top, rect.Right, rect.Bottom);
    }

    /// <summary>Moves a window by its top left corner in physical pixels.</summary>
    public static void MoveTo(nint window, PixelPoint position)
    {
        // The first move can reach a screen with another scaling, where Windows changes the size and the place.
        for (var i = 0; i < 2; i++)
        {
            SetWindowPos(window, 0, position.X, position.Y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }
    }

    public static bool IsOnScreen(PixelPoint point) =>
        MonitorFromPoint(new POINT { X = point.X, Y = point.Y }, MONITOR_DEFAULTTONULL) != 0;

    /// <summary>Lets the user click a window without taking the focus away from the program being recorded.</summary>
    public static void PreventActivation(nint window) => SetWindowLongPtr(
        window, GWL_EXSTYLE, (nint)(GetWindowLongPtr(window, GWL_EXSTYLE) | WS_EX_NOACTIVATE));

    /// <summary>Keeps a window out of every screen capture, or makes it visible again.</summary>
    /// <returns>False when Windows refuses.</returns>
    public static bool SetHiddenFromCapture(nint window, bool hidden) =>
        SetWindowDisplayAffinity(window, hidden ? WDA_EXCLUDEFROMCAPTURE : WDA_NONE);
}
