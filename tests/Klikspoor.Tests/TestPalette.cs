using System.Windows.Media;
using Klikspoor.Core.Rendering;

namespace Klikspoor.Tests;

internal static class TestPalette
{
    public static RenderPalette Create() => new(Colors.Red, Colors.Blue, Colors.Navy, Colors.White, new FontFamily("Verdana"));
}
