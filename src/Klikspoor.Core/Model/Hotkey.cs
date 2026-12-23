using System.Text.Json.Serialization;

namespace Klikspoor.Core.Model;

/// <summary>A key combination. Only letters, digits and function keys, so the name is the same on every keyboard.</summary>
public sealed record Hotkey(bool Control, bool Alt, bool Shift, int VirtualKey)
{
    private const int F1 = 0x70;
    private const int F24 = 0x87;

    /// <summary>Requires Ctrl or Alt, so ordinary typing never triggers a hotkey.</summary>
    [JsonIgnore]
    public bool IsValid => (Control || Alt) && KeyName is not null;

    private string? KeyName => VirtualKey switch
    {
        >= '0' and <= '9' or >= 'A' and <= 'Z' => ((char)VirtualKey).ToString(),
        >= F1 and <= F24 => $"F{VirtualKey - F1 + 1}",
        _ => null,
    };

    public override string ToString() =>
        (Control ? "Ctrl + " : "") + (Alt ? "Alt + " : "") + (Shift ? "Shift + " : "") + KeyName;
}
