using System.Windows.Media;

namespace Klikspoor.Core.Rendering;

/// <param name="Click">The colour of everything that says: it happens here. An export template can replace it.</param>
public sealed record RenderPalette(Color Click, Color Night, Color White, FontFamily Font);
