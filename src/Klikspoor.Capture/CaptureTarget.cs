using System.ComponentModel;
using System.Runtime.InteropServices;
using Klikspoor.Core.Model;
using static Klikspoor.Capture.NativeMethods;

namespace Klikspoor.Capture;

/// <summary>Decides which part of the desktop belongs in the image.</summary>
internal sealed record CaptureTarget(PixelRect Area, string? WindowTitle, double Scale)
{
    // The desktop and the taskbar are windows too, but an image of only those is of no use.
    private static readonly string[] ShellClasses = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    public static CaptureTarget ForClick(CaptureMode mode, PixelPoint point)
    {
        var clicked = GetAncestor(WindowFromPoint(new POINT { X = point.X, Y = point.Y }), GA_ROOT);
        var main = FindMainWindow(clicked);
        var area = FindScreen(point);
        if (mode == CaptureMode.ActiveWindow && GetWindowArea(main) is { } mainArea)
        {
            // A menu is a window of its own and may stick out of the window it belongs to.
            var windowArea = clicked != main && GetWindowArea(clicked) is { } popup ? mainArea.Union(popup) : mainArea;
            if (windowArea.Contains(point))
            {
                area = windowArea;
            }
        }

        return new CaptureTarget(area, GetTitle(main), GetScale(point));
    }

    public static CaptureTarget ForCurrent(CaptureMode mode)
    {
        GetCursorPos(out var cursor);
        var window = GetForegroundWindow();
        var area = mode == CaptureMode.ActiveWindow && !IsOwn(window) ? GetWindowArea(window) : null;
        var place = area is { } a ? new PixelPoint(a.X + a.Width / 2, a.Y + a.Height / 2) : new PixelPoint(cursor.X, cursor.Y);
        return new CaptureTarget(area ?? FindScreen(place), IsOwn(window) ? null : GetTitle(window), GetScale(place));
    }

    private static nint FindMainWindow(nint clicked)
    {
        var owner = GetAncestor(clicked, GA_ROOTOWNER);
        if (owner == 0 || (GetWindowLongPtr(owner, GWL_STYLE) & WS_CAPTION) == WS_CAPTION)
        {
            return owner;
        }

        // Some programs open menus without an owner. The active window of the same program is then the main window.
        var foreground = GetForegroundWindow();
        GetWindowThreadProcessId(owner, out var ownerProcess);
        GetWindowThreadProcessId(foreground, out var foregroundProcess);
        return foreground != 0 && ownerProcess == foregroundProcess && !IsShell(foreground) ? foreground : owner;
    }

    private static PixelRect? GetWindowArea(nint window)
    {
        if (window == 0 || IsShell(window)
            || DwmGetWindowAttribute(window, DWMWA_EXTENDED_FRAME_BOUNDS, out var bounds, Marshal.SizeOf<RECT>()) != 0)
        {
            return null;
        }

        var area = ToArea(bounds).Intersect(new PixelRect(
            GetSystemMetrics(SM_XVIRTUALSCREEN), GetSystemMetrics(SM_YVIRTUALSCREEN),
            GetSystemMetrics(SM_CXVIRTUALSCREEN), GetSystemMetrics(SM_CYVIRTUALSCREEN)));
        return area.Width > 0 && area.Height > 0 ? area : null;
    }

    private static PixelRect FindScreen(PixelPoint point)
    {
        var monitor = MonitorFromPoint(new POINT { X = point.X, Y = point.Y }, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        return GetMonitorInfo(monitor, ref info) ? ToArea(info.Monitor) : throw new Win32Exception("Het scherm is niet gevonden.");
    }

    private static double GetScale(PixelPoint point)
    {
        const int effectiveDpi = 0;
        var monitor = MonitorFromPoint(new POINT { X = point.X, Y = point.Y }, MONITOR_DEFAULTTONEAREST);
        return GetDpiForMonitor(monitor, effectiveDpi, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
    }

    private static PixelRect ToArea(RECT rect) => PixelRect.FromEdges(rect.Left, rect.Top, rect.Right, rect.Bottom);

    private static bool IsShell(nint window)
    {
        var buffer = new char[64];
        return ShellClasses.Contains(new string(buffer, 0, GetClassName(window, buffer, buffer.Length)));
    }

    private static bool IsOwn(nint window)
    {
        GetWindowThreadProcessId(window, out var process);
        return process == Environment.ProcessId;
    }

    private static string? GetTitle(nint window)
    {
        var buffer = new char[512];
        var length = GetWindowText(window, buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : null;
    }
}
