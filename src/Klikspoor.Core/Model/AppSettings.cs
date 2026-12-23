namespace Klikspoor.Core.Model;

public sealed record AppSettings
{
    public CaptureMode CaptureMode { get; init; } = CaptureMode.Screen;

    /// <summary>Null means that the action has no hotkey.</summary>
    public Hotkey? StartStopHotkey { get; init; } = new(true, false, true, 0x78); // F9
    public Hotkey? PauseHotkey { get; init; } = new(true, false, true, 0x79); // F10
    public Hotkey? ScreenshotHotkey { get; init; } = new(true, false, true, 0x7A); // F11
}

public enum CaptureMode
{
    Screen,
    ActiveWindow,
}
