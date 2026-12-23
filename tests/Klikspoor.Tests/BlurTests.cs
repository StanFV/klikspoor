using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;

namespace Klikspoor.Tests;

public sealed class BlurTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Theory]
    [InlineData(200)]
    [InlineData(130)]
    public void NoOriginalPixelSurvivesInTheRenderedImage(int maxWidth)
    {
        // A grey image with sharp black and white stripes in the secret area.
        var pixels = new byte[200 * 100 * 4];
        Array.Fill(pixels, (byte)128);
        for (var y = 20; y < 60; y++)
        {
            for (var x = 40; x < 120; x++)
            {
                Array.Fill(pixels, x % 2 == 0 ? (byte)0 : (byte)255, (y * 200 + x) * 4, 4);
            }
        }

        var path = Path.Combine(folder.Path, "a.png");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(200, 100, 96, 96, PixelFormats.Bgr32, null, pixels, 800)));
        using (var stream = File.Create(path))
        {
            encoder.Save(stream);
        }

        var original = File.ReadAllBytes(path);
        var step = new Step
        {
            Annotations = { new Annotation { Type = AnnotationType.Blur, Position = new PixelPoint(40, 20), Size = new PixelSize(80, 40) } },
        };

        var result = StepRenderer.Render(StepRenderer.LoadImage(path), step, TestPalette.Create(), maxWidth);

        var rendered = new byte[result.PixelWidth * result.PixelHeight * 4];
        result.CopyPixels(Int32Rect.Empty, rendered, result.PixelWidth * 4, 0);
        Assert.All(rendered.Where((_, i) => i % 4 == 0), value => Assert.InRange(value, 120, 135));
        Assert.Equal(original, File.ReadAllBytes(path));
    }
}
