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

    /// <summary>Lets the user click a window without taking the focus away from the program being recorded.</summary>
    public static void PreventActivation(nint window) => SetWindowLongPtr(
        window, GWL_EXSTYLE, (nint)(GetWindowLongPtr(window, GWL_EXSTYLE) | WS_EX_NOACTIVATE));

    /// <summary>Keeps a window out of every screen capture, or makes it visible again.</summary>
    /// <returns>False when Windows refuses.</returns>
    public static bool SetHiddenFromCapture(nint window, bool hidden) =>
        SetWindowDisplayAffinity(window, hidden ? WDA_EXCLUDEFROMCAPTURE : WDA_NONE);
}
