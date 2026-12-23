using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klikspoor.Core.Model;

namespace Klikspoor.Core.Rendering;

/// <summary>Replaces an area by the average colour of large blocks, so the original pixels cannot be recovered.</summary>
public static class BlurFilter
{
    private const int MinimumBlock = 16;

    public static IEnumerable<PixelRect> GetAreas(Step step) => step.Annotations
        .Where(a => a.Type == AnnotationType.Blur)
        .Select(a => new PixelRect(a.Position.X, a.Position.Y, a.Size.Width, a.Size.Height));

    /// <summary>Returns a new image with the blur in its pixels, or the same image when there is nothing to blur.</summary>
    public static BitmapSource Apply(BitmapSource image, Step step)
    {
        var areas = GetAreas(step).ToList();
        if (areas.Count == 0)
        {
            return image;
        }

        var stride = image.PixelWidth * 4;
        var pixels = new byte[stride * image.PixelHeight];
        ToBgr32(image).CopyPixels(pixels, stride, 0);
        foreach (var (area, color) in areas.SelectMany(a => GetBlocks(image, a)).ToList())
        {
            for (var y = area.Y; y < area.Bottom; y++)
            {
                for (var x = area.X; x < area.Right; x++)
                {
                    var i = y * stride + x * 4;
                    pixels[i] = color.B;
                    pixels[i + 1] = color.G;
                    pixels[i + 2] = color.R;
                }
            }
        }

        var result = BitmapSource.Create(image.PixelWidth, image.PixelHeight, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    internal static IEnumerable<(PixelRect Area, Color Color)> GetBlocks(BitmapSource image, PixelRect requested)
    {
        var area = requested.Intersect(new PixelRect(0, 0, image.PixelWidth, image.PixelHeight));
        if (area.Width == 0 || area.Height == 0)
        {
            yield break;
        }

        var stride = area.Width * 4;
        var pixels = new byte[stride * area.Height];
        ToBgr32(image).CopyPixels(new Int32Rect(area.X, area.Y, area.Width, area.Height), pixels, stride, 0);

        var size = Math.Max(MinimumBlock, Math.Min(area.Width, area.Height) / 3);
        for (var top = 0; top < area.Height; top += size)
        {
            for (var left = 0; left < area.Width; left += size)
            {
                var block = PixelRect.FromEdges(left, top, Math.Min(left + size, area.Width), Math.Min(top + size, area.Height));
                yield return (new PixelRect(area.X + left, area.Y + top, block.Width, block.Height), Average(pixels, stride, block));
            }
        }
    }

    private static Color Average(byte[] pixels, int stride, PixelRect block)
    {
        long blue = 0, green = 0, red = 0;
        for (var y = block.Y; y < block.Bottom; y++)
        {
            for (var x = block.X; x < block.Right; x++)
            {
                var i = y * stride + x * 4;
                blue += pixels[i];
                green += pixels[i + 1];
                red += pixels[i + 2];
            }
        }

        var count = block.Width * block.Height;
        return Color.FromRgb((byte)(red / count), (byte)(green / count), (byte)(blue / count));
    }

    private static BitmapSource ToBgr32(BitmapSource image) =>
        image.Format == PixelFormats.Bgr32 ? image : new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0);
}
