using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using Klikspoor.Core.Editing;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;

namespace Klikspoor.Export;

/// <summary>The finished picture and texts of a step. Nothing else from the recording goes into an export.</summary>
public sealed record ExportStep(int Number, string Title, string Description, byte[] Png, int Width, int Height)
{
    internal string ImageText => $"Screenshot bij stap {Number}: {Title}";
}

/// <summary>Every export uses this same document, so all of them show exactly the same pictures.</summary>
public sealed record ExportDocument(string Title, string Introduction, IReadOnlyList<ExportStep> Steps, ExportStyle Style, DateTimeOffset ModifiedAt)
{
    // Sharp on paper at the full text width, without very large files.
    private const int MaximumImageWidth = 1920;

    public static ExportDocument Create(
        Guide guide, GuideStore store, ExportStyle style, IProgress<int>? progress = null, CancellationToken cancellation = default)
    {
        var steps = new List<ExportStep>();
        foreach (var step in guide.Steps)
        {
            cancellation.ThrowIfCancellationRequested();
            var original = StepRenderer.LoadImage(store.GetImagePath(guide.Id, step.ImageFileName));
            var image = StepRenderer.Render(original, FitTexts(step, style), style.Palette, MaximumImageWidth);
            steps.Add(new ExportStep(steps.Count + 1, Clean(step.Title), Clean(step.Description), EncodePng(image), image.PixelWidth, image.PixelHeight));
            progress?.Report(steps.Count);
        }

        return new ExportDocument(Clean(guide.Title), Clean(guide.Introduction), steps, style, guide.ModifiedAt);
    }

    /// <summary>A label in the image was measured with the font of the app. Another font needs more or less room.</summary>
    public static Step FitTexts(Step step, ExportStyle style)
    {
        if (style.Font.IsSupplied || step.Annotations.All(a => a.Type != AnnotationType.Text))
        {
            return step;
        }

        var copy = GuideHistory.Copy(step);
        foreach (var annotation in copy.Annotations.Where(a => a.Type == AnnotationType.Text))
        {
            StepRenderer.UpdateTextWidth(annotation, style.Palette.Font);
        }

        return copy;
    }

    internal static IEnumerable<string> SplitLines(string text) =>
        text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    internal static byte[] EncodePng(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    internal static byte[] GetFont(string name)
    {
        using var stream = typeof(ExportDocument).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Het lettertype {name} ontbreekt.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>Removes characters that a Word file does not allow.</summary>
    private static string Clean(string text)
    {
        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (XmlConvert.IsXmlChar(text[i]))
            {
                result.Append(text[i]);
            }
            else if (i + 1 < text.Length && char.IsSurrogatePair(text[i], text[i + 1]))
            {
                result.Append(text[i]).Append(text[++i]);
            }
        }

        return result.ToString().Trim();
    }
}

internal static class Mark
{
    /// <summary>An empty stop for Word, transparent around the circle.</summary>
    public static byte[] CreateStop(ExportStyle style)
    {
        const int scale = 6;
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawEllipse(
                new SolidColorBrush(style.Palette.White), new Pen(new SolidColorBrush(style.Palette.Night), 5 * scale),
                new System.Windows.Point(17 * scale, 17 * scale), 14.5 * scale, 14.5 * scale);
        }

        var bitmap = new RenderTargetBitmap(34 * scale, 34 * scale, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// <summary>One coloured pixel that Word stretches to a piece of line.</summary>
    public static byte[] CreateLine(ExportStyle style)
    {
        var night = style.Palette.Night;
        return ExportDocument.EncodePng(BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr24, null, new[] { night.B, night.G, night.R }, 3));
    }

    public static int CountLines(string title, FontFamily font, double size, double width, bool isBold)
    {
        var text = new FormattedText(
            title, System.Globalization.CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight,
            new Typeface(font, System.Windows.FontStyles.Normal, isBold ? System.Windows.FontWeights.Bold : System.Windows.FontWeights.Normal, System.Windows.FontStretches.Normal),
            size, Brushes.Black, 1);
        var oneLine = text.Height;
        text.MaxTextWidth = width;
        return Math.Max(1, (int)Math.Round(text.Height / oneLine));
    }

    /// <summary>The small logo for the credit line, drawn from the same shapes as in the app.</summary>
    public static byte[] CreatePng(ExportStyle style, int pixels)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(style.CreditPalette.White), null, new System.Windows.Rect(0, 0, pixels, pixels));
            context.PushTransform(new ScaleTransform(pixels / 48.0, pixels / 48.0));
            var night = new Pen(new SolidColorBrush(style.CreditPalette.Night), 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var click = new SolidColorBrush(style.CreditPalette.Click);
            context.DrawGeometry(null, night, Geometry.Parse("M12,6 V42 M12,29 L34,7"));
            context.DrawLine(new Pen(click, 6), new System.Windows.Point(24, 24), new System.Windows.Point(31.7, 31.7));
            context.DrawEllipse(null, new Pen(click, 5), new System.Windows.Point(35.5, 35.5), 5.5, 5.5);
        }

        var bitmap = new RenderTargetBitmap(pixels, pixels, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return ExportDocument.EncodePng(bitmap);
    }
}
