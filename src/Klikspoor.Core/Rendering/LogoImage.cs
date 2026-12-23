using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Klikspoor.Core.Rendering;

/// <summary>Turns a chosen logo file into a PNG on white, as every page shows it.</summary>
public static class LogoImage
{
    private const int MaximumWidth = 1200;
    private const int MaximumHeight = 600;
    private const byte AlmostWhite = 235;

    /// <exception cref="NotSupportedException">The file is no image, or an SVG that cannot be drawn faithfully.</exception>
    /// <exception cref="InvalidDataException">Nothing of the logo is visible on white.</exception>
    public static byte[] ReadAsPng(string path)
    {
        ImageSource source;
        double width, height;
        if (Path.GetExtension(path).Equals(".svg", StringComparison.OrdinalIgnoreCase))
        {
            using var stream = File.OpenRead(path);
            source = SvgReader.Load(stream);
            (width, height) = (source.Width, source.Height);
        }
        else
        {
            using var stream = File.OpenRead(path);
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            source = frame;
            (width, height) = (frame.PixelWidth, frame.PixelHeight);
        }

        if (!(width > 0) || !(height > 0))
        {
            throw new NotSupportedException("Het logo heeft geen afmetingen.");
        }

        var scale = Math.Min(MaximumWidth / width, MaximumHeight / height);
        // A vector image stays sharp when it grows, a photo does not.
        scale = source is DrawingImage ? scale : Math.Min(1, scale);
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        var area = new Rect(0, 0, Math.Max(1, Math.Round(width * scale)), Math.Max(1, Math.Round(height * scale)));
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Brushes.White, null, area);
            context.DrawImage(source, area);
        }

        var bitmap = new RenderTargetBitmap((int)area.Width, (int)area.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var opaque = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0);
        var pixels = new byte[opaque.PixelWidth * 3 * opaque.PixelHeight];
        opaque.CopyPixels(pixels, opaque.PixelWidth * 3, 0);
        if (pixels.All(p => p >= AlmostWhite))
        {
            throw new InvalidDataException("Het logo is wit.");
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(opaque));
        using var result = new MemoryStream();
        encoder.Save(result);
        return result.ToArray();
    }
}
