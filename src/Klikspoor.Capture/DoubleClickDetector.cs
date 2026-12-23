using static Klikspoor.Capture.NativeMethods;

namespace Klikspoor.Capture;

/// <summary>Recognises the second half of a double click, by the same rules as Windows.</summary>
public sealed class DoubleClickDetector(uint maximumTime, int width, int height)
{
    private MouseClick? previous;

    public static DoubleClickDetector FromWindowsSettings() => new(
        GetDoubleClickTime(), GetSystemMetrics(SM_CXDOUBLECLK), GetSystemMetrics(SM_CYDOUBLECLK));

    public bool IsSecondClick(MouseClick click)
    {
        // The unsigned subtraction stays correct when the Windows tick count wraps around.
        var isSecond = previous is { } first
            && first.Button == click.Button
            && unchecked(click.Time - first.Time) <= maximumTime
            && Math.Abs(click.Position.X - first.Position.X) <= width / 2
            && Math.Abs(click.Position.Y - first.Position.Y) <= height / 2;

        // As in Windows, a third click starts a new sequence.
        previous = isSecond ? null : click;
        return isSecond;
    }

    public void Reset() => previous = null;
}
