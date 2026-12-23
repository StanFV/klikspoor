using System.Windows.Media;
using Klikspoor.Core.Model;

namespace Klikspoor.Core.Rendering;

public sealed record RenderPalette(Color Accent, Color Blue, Color DeepBlue, Color White, FontFamily Font)
{
    /// <summary>The colour of a mark and a readable colour for the text on it.</summary>
    public (Color Mark, Color Text) Get(string name) => name switch
    {
        MarkColors.Blue => (Blue, White),
        MarkColors.White => (White, Blue),
        _ => (Accent, DeepBlue),
    };
}
