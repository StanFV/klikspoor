namespace Klikspoor.Core.Model;

public sealed record AppSettings
{
    public CaptureMode CaptureMode { get; init; } = CaptureMode.Screen;

    /// <summary>Null means that the action has no hotkey.</summary>
    /// <remarks>Ctrl + Alt equals AltGr. H and F make no character with AltGr on a US international keyboard, P and S do.</remarks>
    public Hotkey? StartStopHotkey { get; init; } = new(true, true, false, 'R');
    public Hotkey? PauseHotkey { get; init; } = new(true, true, false, 'H');
    public Hotkey? ScreenshotHotkey { get; init; } = new(true, true, false, 'F');

    /// <summary>The top left corner of the recording bar on the virtual desktop. Null means the standard place.</summary>
    public PixelPoint? BarPosition { get; init; }

    public bool IsBarCompact { get; init; }

    /// <summary>Whether exports say that they were made with Klikspoor.</summary>
    public bool ShowsCredit { get; init; } = true;

    public bool ShowsCover { get; init; } = true;

    /// <summary>The export template that was used last. Null means the style of Klikspoor.</summary>
    public Guid? TemplateId { get; init; }
}

public enum CaptureMode
{
    Screen,
    ActiveWindow,
}
