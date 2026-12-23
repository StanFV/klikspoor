using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klikspoor.Core.Editing;
using Klikspoor.Core.Model;

namespace Klikspoor.Core.Rendering;

/// <summary>Draws a step on top of its untouched screenshot. The editor and all exports share this renderer.</summary>
public static class StepRenderer
{
    private const double SeamOverlap = 3;
    private const double RingLine = 6 / 28.0;
    private const double RingBorder = 3 / 28.0;
    private const double FontPart = 0.62;
    private const double PaddingPart = 0.35;

    /// <summary>Reads the whole image into memory, so the file is free again.</summary>
    public static BitmapSource LoadImage(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgr32, null, 0);
        var stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        var image = BitmapSource.Create(converted.PixelWidth, converted.PixelHeight, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        image.Freeze();
        return image;
    }

    /// <summary>Gives the finished image: blurred, marked and cut to the zoom frame.</summary>
    public static BitmapSource Render(BitmapSource image, Step step, RenderPalette palette, int maxWidth)
    {
        var all = new PixelRect(0, 0, image.PixelWidth, image.PixelHeight);
        var frame = step.ZoomFrame?.Intersect(all) is { Width: > 0, Height: > 0 } zoom ? zoom : all;
        var scale = Math.Min(1, (double)maxWidth / frame.Width);
        var width = Math.Max(1, (int)Math.Round(frame.Width * scale));
        var height = Math.Max(1, (int)Math.Round(frame.Height * scale));

        // The blur goes into the pixels before scaling, so no original pixel can mix in along the edges.
        var safeImage = BlurFilter.Apply(image, step);
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new MatrixTransform(scale, 0, 0, scale, -frame.X * scale, -frame.Y * scale));
            context.DrawImage(safeImage, new Rect(0, 0, image.PixelWidth, image.PixelHeight));
            DrawMarks(context, step, palette, image.PixelWidth);
        }

        var result = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    /// <summary>Shows the blur without changing the image. Only for the editor, where the areas still move.</summary>
    public static void DrawBlurPreview(DrawingContext context, BitmapSource image, Step step)
    {
        foreach (var (area, color) in BlurFilter.GetAreas(step).SelectMany(a => BlurFilter.GetBlocks(image, a)))
        {
            // The overlap closes the seams, where the image would otherwise shine through.
            context.DrawRectangle(CreateBrush(color), null, new Rect(area.X, area.Y, area.Width + SeamOverlap, area.Height + SeamOverlap));
        }
    }

    /// <summary>Draws the click marker and the annotations in image pixels.</summary>
    public static void DrawMarks(DrawingContext context, Step step, RenderPalette palette, int imageWidth)
    {
        var line = GetLineThickness(imageWidth);
        if (StepShapes.GetMarker(step, imageWidth) is { IsVisible: true } marker)
        {
            DrawMarker(context, marker, palette, line);
        }

        foreach (var annotation in step.Annotations)
        {
            var (mark, text) = palette.Get(annotation.Color);
            var start = new Point(annotation.Position.X, annotation.Position.Y);
            switch (annotation.Type)
            {
                case AnnotationType.Arrow:
                    DrawArrow(context, start, start + new Vector(annotation.Size.Width, annotation.Size.Height), CreateBrush(mark), line);
                    break;
                case AnnotationType.Frame:
                    context.DrawRectangle(null, CreatePen(mark, line), new Rect(start, new Size(annotation.Size.Width, annotation.Size.Height)));
                    break;
                case AnnotationType.Number:
                    var radius = annotation.Size.Width / 2.0;
                    var centre = start + new Vector(radius, radius);
                    context.DrawEllipse(CreateBrush(mark), null, centre, radius, radius);
                    var number = CreateText(annotation.Text, annotation.Size.Width * 0.55, text, palette.Font);
                    context.DrawText(number, centre - new Vector(number.Width / 2, number.Height / 2));
                    break;
                case AnnotationType.Text:
                    var label = CreateText(annotation.Text, annotation.Size.Height * FontPart, text, palette.Font);
                    var bounds = StepShapes.GetTextBounds(annotation);
                    context.DrawRectangle(CreateBrush(mark), null, new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height));
                    context.DrawText(label, start + new Vector(annotation.Size.Height * PaddingPart, (bounds.Height - label.Height) / 2));
                    break;
            }
        }
    }

    /// <summary>Text decides its own width. Call this after every change of the text or its height.</summary>
    public static void UpdateTextWidth(Annotation annotation, FontFamily font)
    {
        var height = annotation.Size.Height;
        var text = CreateText(annotation.Text, height * FontPart, default, font);
        var width = (int)Math.Ceiling(text.WidthIncludingTrailingWhitespace + 2 * height * PaddingPart);
        annotation.Size = new PixelSize(Math.Max(width, height), height);
    }

    public static double GetLineThickness(int imageWidth) => Math.Clamp(imageWidth / 280.0, 3, 14);

    private static void DrawMarker(DrawingContext context, ClickMarker marker, RenderPalette palette, double line)
    {
        if (marker.Shape != MarkerShape.Circle)
        {
            var area = new Rect(
                marker.Position.X - marker.Size.Width / 2, marker.Position.Y - marker.Size.Height / 2, marker.Size.Width, marker.Size.Height);
            var corner = marker.Shape == MarkerShape.Pill ? Math.Min(area.Width, area.Height) / 2 : 0;
            context.DrawRoundedRectangle(null, CreatePen(palette.Get(marker.Color).Mark, line), area, corner, corner);
            return;
        }

        // Pixel centre, so the marker lands on the clicked pixel itself.
        var centre = new Point(marker.Position.X + 0.5, marker.Position.Y + 0.5);
        var thickness = marker.Radius * RingLine;
        var middle = marker.Radius - thickness / 2;
        // The white border keeps the ring visible on every background.
        context.DrawEllipse(null, CreatePen(palette.White, thickness + 2 * marker.Radius * RingBorder), centre, middle, middle);
        context.DrawEllipse(null, CreatePen(palette.Get(marker.Color).Mark, thickness), centre, middle, middle);
    }

    private static void DrawArrow(DrawingContext context, Point start, Point tip, Brush brush, double line)
    {
        var direction = tip - start;
        if (direction.Length < 1)
        {
            return;
        }

        var length = direction.Length;
        direction.Normalize();
        var side = new Vector(-direction.Y, direction.X);
        var head = Math.Min(line * 4.5, length);
        var neck = tip - direction * head;
        var pen = new Pen(brush, line);
        pen.Freeze();
        context.DrawLine(pen, start, neck);

        var geometry = new StreamGeometry();
        using (var figure = geometry.Open())
        {
            figure.BeginFigure(tip, isFilled: true, isClosed: true);
            figure.LineTo(neck + side * head * 0.45, true, false);
            figure.LineTo(neck - side * head * 0.45, true, false);
        }

        geometry.Freeze();
        context.DrawGeometry(brush, null, geometry);
    }

    private static FormattedText CreateText(string text, double size, Color color, FontFamily font) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(font, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal), size, CreateBrush(color), 1);

    private static SolidColorBrush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(Color color, double thickness)
    {
        var pen = new Pen(CreateBrush(color), thickness);
        pen.Freeze();
        return pen;
    }
}
