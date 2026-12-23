using System.Windows.Media;

namespace Klikspoor.Core.Rendering;

/// <param name="Click">The colour of everything that says: it happens here. An export template can replace it.</param>
public sealed record RenderPalette(Color Click, Color Night, Color White, FontFamily Font)
{
    // Enough for large bold text.
    private const double ReadableContrast = 3;

    /// <summary>Text on the click colour. A template can have a light accent, on which white is hard to read.</summary>
    public Color OnClick =>
        ColorTools.GetContrast(Click, White) >= ReadableContrast || ColorTools.GetContrast(Click, White) >= ColorTools.GetContrast(Click, Night) ? White : Night;
}
