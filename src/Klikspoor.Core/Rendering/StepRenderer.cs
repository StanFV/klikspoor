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
    private const double FontPart = 0.58;
    private const double PaddingPart = 0.4;

    // Sizes of the style guide at 100% scaling.
    private const double FrameLine = 5;
    private const double Corner = 8;
    private const double Border = 3;
    private const double ArrowLine = 6;
    private const double RingLine = 6 / 28.0;
    private const double RingBorder = 3 / 28.0;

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
            DrawMarks(context, step, palette, new PixelSize(image.PixelWidth, image.PixelHeight));
        }

        var result = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    /// <summary>
    /// A small picture for a list: the full width of the screenshot, cut around the click, with a ring that stays clear at this size.
    /// </summary>
    public static BitmapSource RenderThumbnail(BitmapSource image, Step step, RenderPalette palette, PixelSize size, double ring)
    {
        var scale = Math.Max((double)size.Width / image.PixelWidth, (double)size.Height / image.PixelHeight);
        var marker = StepShapes.GetMarker(step, new PixelSize(image.PixelWidth, image.PixelHeight));
        var centre = marker is null ? new Point(image.PixelWidth / 2.0, 0) : new Point(marker.Centre.X, marker.Centre.Y);
        var left = Math.Clamp(centre.X * scale - size.Width / 2.0, 0, image.PixelWidth * scale - size.Width);
        var top = Math.Clamp(centre.Y * scale - size.Height / 2.0, 0, image.PixelHeight * scale - size.Height);

        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var context = visual.RenderOpen())
        {
            context.DrawImage(BlurFilter.Apply(image, step), new Rect(-left, -top, image.PixelWidth * scale, image.PixelHeight * scale));
            if (marker is { IsVisible: true })
            {
                var place = new Point(centre.X * scale - left, centre.Y * scale - top);
                var line = ring * 0.25;
                context.DrawEllipse(CreateBrush(palette.White), CreatePen(palette.Click, line), place, (ring - line) / 2, (ring - line) / 2);
            }
        }

        var result = new RenderTargetBitmap(size.Width, size.Height, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    /// <summary>The whole screenshot without marks, but always with its blur. Never enlarges.</summary>
    public static BitmapSource RenderPlain(BitmapSource image, Step step, int maxHeight)
    {
        var height = Math.Min(maxHeight, image.PixelHeight);
        var width = Math.Max(1, (int)Math.Round((double)image.PixelWidth * height / image.PixelHeight));
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var context = visual.RenderOpen())
        {
            context.DrawImage(BlurFilter.Apply(image, step), new Rect(0, 0, width, height));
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
    public static void DrawMarks(DrawingContext context, Step step, RenderPalette palette, PixelSize image)
    {
        if (StepShapes.GetMarker(step, image) is { IsVisible: true } marker)
        {
            DrawMarker(context, step, marker, palette);
        }

        foreach (var annotation in step.Annotations)
        {
            var start = new Point(annotation.Position.X, annotation.Position.Y);
            var area = new PixelRect(annotation.Position.X, annotation.Position.Y, annotation.Size.Width, annotation.Size.Height);
            switch (annotation.Type)
            {
                case AnnotationType.Arrow:
                    DrawArrow(context, start, start + new Vector(annotation.Size.Width, annotation.Size.Height), palette, step.Scale);
                    break;
                case AnnotationType.Frame:
                    DrawFrame(context, area, palette, step.Scale);
                    break;
                case AnnotationType.Number:
                    DrawNumber(context, area, annotation.Text, palette);
                    break;
                case AnnotationType.Text:
                    DrawLabel(context, annotation, palette, step.Scale);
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

    private static void DrawMarker(DrawingContext context, Step step, ClickMarker marker, RenderPalette palette)
    {
        var bounds = StepShapes.GetMarkerBounds(step, marker);
        switch (marker.Shape)
        {
            case MarkerShape.Frame:
                DrawFrame(context, bounds, palette, step.Scale);
                break;
            case MarkerShape.Number:
                DrawNumber(context, bounds, step.Order.ToString(CultureInfo.InvariantCulture), palette);
                break;
            default:
                // Pixel centre, so the ring lands on the clicked pixel itself.
                var centre = new Point(marker.Centre.X + 0.5, marker.Centre.Y + 0.5);
                var line = marker.Radius * RingLine;
                var middle = marker.Radius - line / 2;
                context.DrawEllipse(null, CreatePen(palette.White, line + 2 * marker.Radius * RingBorder), centre, middle, middle);
                context.DrawEllipse(null, CreatePen(palette.Click, line), centre, middle, middle);
                break;
        }
    }

    /// <summary>The line lies inside the area and the white border around it.</summary>
    private static void DrawFrame(DrawingContext context, PixelRect area, RenderPalette palette, double scale)
    {
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var line = Math.Min(FrameLine * scale, Math.Min(area.Width, area.Height) / 2.0);
        var border = Border * scale;
        var corner = Corner * scale;
        var outside = new Rect(area.X, area.Y, area.Width, area.Height);
        var white = Rect.Inflate(outside, border / 2, border / 2);
        var click = Rect.Inflate(outside, -line / 2, -line / 2);
        context.DrawRoundedRectangle(null, CreatePen(palette.White, border), white, corner + border / 2, corner + border / 2);
        context.DrawRoundedRectangle(null, CreatePen(palette.Click, line), click, Math.Max(0, corner - line / 2), Math.Max(0, corner - line / 2));
    }

    private static void DrawNumber(DrawingContext context, PixelRect area, string text, RenderPalette palette)
    {
        var radius = area.Width / 2.0;
        var centre = new Point(area.X + radius, area.Y + radius);
        var border = radius * Border / 20;
        context.DrawEllipse(CreateBrush(palette.White), null, centre, radius + border, radius + border);
        context.DrawEllipse(CreateBrush(palette.Click), null, centre, radius, radius);
        // Two or more digits still have to fit.
        var number = CreateText(text, area.Width * (text.Length > 2 ? 0.4 : 0.55), palette.OnClick, palette.Font);
        context.DrawText(number, centre - new Vector(number.Width / 2, number.Height / 2));
    }

    private static void DrawLabel(DrawingContext context, Annotation annotation, RenderPalette palette, double scale)
    {
        var bounds = StepShapes.GetTextBounds(annotation);
        var area = new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        var corner = Math.Min(Corner * scale, annotation.Size.Height / 4.0);
        var border = Border * scale;
        context.DrawRoundedRectangle(CreateBrush(palette.White), null, Rect.Inflate(area, border, border), corner + border, corner + border);
        context.DrawRoundedRectangle(CreateBrush(palette.Night), null, area, corner, corner);
        var label = CreateText(annotation.Text, annotation.Size.Height * FontPart, palette.White, palette.Font);
        context.DrawText(label, new Point(area.X + annotation.Size.Height * PaddingPart, area.Y + (area.Height - label.Height) / 2));
    }

    private static void DrawArrow(DrawingContext context, Point start, Point tip, RenderPalette palette, double scale)
    {
        var direction = tip - start;
        if (direction.Length < 1)
        {
            return;
        }

        var line = ArrowLine * scale;
        var side = Math.Min(3.5 * line, direction.Length * 0.6);
        direction.Normalize();
        // The sides of the head make an angle of 45 degrees with the line.
        var across = new Vector(-direction.Y, direction.X);
        var left = tip + (across - direction) / Math.Sqrt(2) * side;
        var right = tip + (-across - direction) / Math.Sqrt(2) * side;

        var geometry = new StreamGeometry();
        using (var figure = geometry.Open())
        {
            figure.BeginFigure(start, isFilled: false, isClosed: false);
            figure.LineTo(tip, true, true);
            figure.BeginFigure(left, isFilled: false, isClosed: false);
            figure.LineTo(tip, true, true);
            figure.LineTo(right, true, true);
        }

        geometry.Freeze();
        context.DrawGeometry(null, CreatePen(palette.White, line + 2 * Border * scale), geometry);
        context.DrawGeometry(null, CreatePen(palette.Click, line), geometry);
    }

    private static FormattedText CreateText(string text, double size, Color color, FontFamily font) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), size, CreateBrush(color), 1);

    private static SolidColorBrush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(Color color, double thickness)
    {
        var pen = new Pen(CreateBrush(color), thickness)
        {
            LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round,
        };
        pen.Freeze();
        return pen;
    }
}
