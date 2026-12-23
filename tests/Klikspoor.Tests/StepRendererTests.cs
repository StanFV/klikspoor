using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;

namespace Klikspoor.Tests;

public class StepRendererTests
{
    [Fact]
    public void CutsTheImageToTheZoomFrameAndKeepsTheMarkerInPlace()
    {
        var step = new Step
        {
            ZoomFrame = new PixelRect(100, 50, 200, 100),
            ClickPosition = new PixelPoint(150, 100),
        };

        var result = StepRenderer.Render(CreateImage(), step, TestPalette.Create(), 1000);

        Assert.Equal((200, 100), (result.PixelWidth, result.PixelHeight));
        // The ring is 56 pixels across with a line of 6 and a white border of 3. The clicked place stays visible.
        Assert.Equal(Colors.Red, GetPixel(result, 50 + 25, 50));
        Assert.Equal(Colors.White, GetPixel(result, 50 + 29, 50));
        Assert.Equal(Colors.Gray, GetPixel(result, 50, 50));
        Assert.Equal(Colors.Gray, GetPixel(result, 190, 10));
    }

    [Fact]
    public void TheRingGrowsWithTheScalingOfTheScreen()
    {
        var step = new Step { ClickPosition = new PixelPoint(200, 100), Scale = 2 };

        Assert.Equal(Colors.Red, GetPixel(StepRenderer.Render(CreateImage(), step, TestPalette.Create(), 1000), 200 + 50, 100));
    }

    [Fact]
    public void AHiddenMarkerIsNotDrawn()
    {
        var step = new Step
        {
            ClickPosition = new PixelPoint(150, 100),
            Marker = new ClickMarker(new PixelPoint(150, 100), 20, IsVisible: false),
        };

        Assert.Equal(Colors.Gray, GetPixel(StepRenderer.Render(CreateImage(), step, TestPalette.Create(), 1000), 150, 100));
    }

    [Theory]
    [InlineData(AnnotationType.Arrow, 50, 40, 100, 0, 80, 40)]
    [InlineData(AnnotationType.Frame, 50, 40, 100, 60, 50, 70)]
    [InlineData(AnnotationType.Number, 50, 40, 40, 40, 55, 60)]
    [InlineData(AnnotationType.Text, 50, 40, 80, 30, 52, 42)]
    public void DrawsEveryAnnotationInItsColour(AnnotationType type, int x, int y, int width, int height, int testX, int testY)
    {
        var step = new Step
        {
            Annotations =
            {
                new Annotation { Type = type, Position = new PixelPoint(x, y), Size = new PixelSize(width, height), Color = MarkColors.Blue, Text = "1" },
            },
        };

        Assert.Equal(Colors.Blue, GetPixel(StepRenderer.Render(CreateImage(), step, TestPalette.Create(), 1000), testX, testY));
    }

    [Fact]
    public void APermanentBlurChangesThePixelsThemselves()
    {
        var pixels = new byte[400 * 200 * 4];
        Array.Fill(pixels, (byte)255, (20 * 400 + 20) * 4, 40);
        var image = BitmapSource.Create(400, 200, 96, 96, PixelFormats.Bgr32, null, pixels, 1600);
        var step = new Step
        {
            Annotations = { new Annotation { Type = AnnotationType.Blur, Position = new PixelPoint(16, 16), Size = new PixelSize(32, 32) } },
        };

        var result = BlurFilter.Apply(image, step);

        Assert.InRange(GetPixel(result, 22, 20).R, 1, 60);
        Assert.Equal(255, GetPixel(image, 22, 20).R);
    }

    private static BitmapSource CreateImage()
    {
        var pixels = new byte[400 * 200 * 4];
        Array.Fill(pixels, (byte)128);
        return BitmapSource.Create(400, 200, 96, 96, PixelFormats.Bgr32, null, pixels, 1600);
    }

    private static Color GetPixel(BitmapSource image, int x, int y)
    {
        var pixel = new byte[4];
        new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0).CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }
}
