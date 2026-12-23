using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using Klikspoor.Core.Storage;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using MediaColor = System.Windows.Media.Color;

namespace Klikspoor.Export;

/// <summary>Draws the pages of the style guide: a line that connects the steps, also from page to page.</summary>
public static class PdfExporter
{
    private static readonly FontResolver Resolver = new();

    static PdfExporter() => GlobalFontSettings.FontResolver ??= Resolver;

    public static void Save(ExportDocument document, string path)
    {
        Resolver.Add(document.Style.Font);
        using var pdf = new PdfDocument();
        pdf.Info.Title = document.Title;
        pdf.Info.Creator = "Klikspoor";
        pdf.Language = "nl-NL";
        using (var writer = new PageWriter(pdf, document))
        {
            writer.WriteAll();
        }

        AddPageNumbers(pdf, document.Style);
        SafeFile.Write(path, stream =>
        {
            // PDFsharp closes the stream it saves to, but the file still has to be flushed.
            using var memory = new MemoryStream();
            pdf.Save(memory, closeStream: false);
            memory.Position = 0;
            memory.CopyTo(stream);
        });
    }

    /// <summary>Only possible afterwards, when the number of pages is known.</summary>
    private static void AddPageNumbers(PdfDocument pdf, ExportStyle style)
    {
        var font = PageWriter.CreateFont(style.Font, 14);
        var brush = PageWriter.CreateBrush(style.Caption);
        for (var i = style.ShowsCover ? 1 : 0; i < pdf.PageCount; i++)
        {
            using var graphics = XGraphics.FromPdfPage(pdf.Pages[i], XGraphicsPdfPageOptions.Append);
            graphics.DrawString(
                string.Create(CultureInfo.InvariantCulture, $"Pagina {i + 1} van {pdf.PageCount}"), font, brush,
                new XRect(PageWriter.Left, PageWriter.FooterTop, PageWriter.Right - PageWriter.Left, PageWriter.FooterHeight), XStringFormats.CenterRight);
        }
    }

    /// <summary>Works in points. The measurements of the style guide are pixels, at 96 to an inch.</summary>
    private sealed class PageWriter : IDisposable
    {
        private const double Pixel = 0.75;
        private const double PageWidth = 794 * Pixel;
        public const double Left = 60 * Pixel;
        public const double Right = PageWidth - Left;
        private const double Top = 48 * Pixel;
        private const double ContentTop = 111 * Pixel;
        private const double ContentBottom = 1041 * Pixel;
        public const double FooterTop = 1058 * Pixel;
        public const double FooterHeight = 30 * Pixel;
        private const double TextLeft = 118 * Pixel;
        private const double TextWidth = Right - TextLeft;
        private const double StopSize = 34 * Pixel;
        private const double StopLine = 5 * Pixel;
        private const double Line = 6 * Pixel;
        private const double LineMiddle = 76.5 * Pixel;
        private const double TitleHeight = 30 * Pixel;
        private const double BodyHeight = 24 * Pixel;
        private const double Space = 10 * Pixel;
        private const double StepSpace = 28 * Pixel;
        private const double MinimumImage = 260 * Pixel;
        private const double MaximumEnlargement = 1.5;

        private readonly PdfDocument pdf;
        private readonly ExportDocument source;
        private readonly XFont stepFont;
        private readonly XFont bodyFont;
        private readonly XFont numberFont;
        private readonly XBrush night;
        private readonly byte[] mark;
        private readonly List<double> stops = [];
        private readonly XGraphics measure = XGraphics.CreateMeasureContext(new XSize(PageWidth, PageWidth), XGraphicsUnit.Point, XPageDirection.Downwards);
        private XGraphics graphics = null!;
        private double y;
        private double? lineStart;
        private bool hasIntroduction;

        public PageWriter(PdfDocument pdf, ExportDocument source)
        {
            this.pdf = pdf;
            this.source = source;
            stepFont = CreateFont(source.Style.Font, 21, isBold: true);
            bodyFont = CreateFont(source.Style.Font, 16);
            numberFont = CreateFont(source.Style.Font, 16, isBold: true);
            night = CreateBrush(source.Style.Palette.Night);
            mark = source.Style.ShowsCredit ? Mark.CreatePng(source.Style, 160) : [];
        }

        public static XFont CreateFont(ExportFont font, double pixels, bool isBold = false) =>
            new(font.Name, pixels * Pixel, isBold ? XFontStyleEx.Bold : XFontStyleEx.Regular);

        public static XBrush CreateBrush(MediaColor color) => new XSolidBrush(ToColor(color));

        public void Dispose()
        {
            graphics?.Dispose();
            measure.Dispose();
        }

        public void WriteAll()
        {
            if (source.Style.ShowsCover)
            {
                WriteCover();
                AddPage(isFirst: false);
                y = ContentTop;
                if (hasIntroduction)
                {
                    WriteIntroduction();
                }
            }
            else
            {
                WriteHeading();
            }

            foreach (var step in source.Steps)
            {
                WriteStep(step, isLast: step == source.Steps[^1]);
            }
        }

        private void WriteCover()
        {
            var cover = new Cover(source);
            var page = pdf.AddPage();
            page.Size = PageSize.A4;
            graphics = XGraphics.FromPdfPage(page);
            if (source.Style.Logo is { } logo)
            {
                var (width, height) = logo.Fit(Cover.LogoWidth * Pixel, Cover.LogoHeight * Pixel);
                DrawLogo(logo, Left, Cover.LogoTop * Pixel + (Cover.LogoHeight * Pixel - height) / 2, width, height);
            }

            graphics.DrawRectangle(night, 0, cover.Top * Pixel, page.Width.Point, (Cover.Bottom - cover.Top) * Pixel);
            var titleFont = CreateFont(source.Style.Font, cover.TitleSize, isBold: true);
            var lines = Wrap(source.Title, titleFont, Cover.TextWidth * Pixel);
            var lineHeight = cover.TitleSize * 1.15 * Pixel;
            y = (Cover.Bottom - Cover.Padding) * Pixel - lines.Count * lineHeight;
            foreach (var line in lines)
            {
                DrawLine(line, titleFont, Left, lineHeight, CreateBrush(source.Style.Palette.White));
            }

            y = (Cover.Bottom + Cover.Padding) * Pixel;
            var introFont = CreateFont(source.Style.Font, 18);
            foreach (var paragraph in cover.HoldsIntroduction ? ExportDocument.SplitLines(source.Introduction) : [])
            {
                foreach (var line in Wrap(paragraph, introFont, Cover.TextWidth * Pixel))
                {
                    DrawLine(line, introFont, Left, 27 * Pixel);
                }

                y += 6 * Pixel;
            }

            y = FooterTop - 2 * BodyHeight;
            DrawLine(cover.StepsText, CreateFont(source.Style.Font, 16, isBold: true), Left, BodyHeight);
            DrawLine(cover.DateText, bodyFont, Left, BodyHeight, CreateBrush(source.Style.Caption));
            graphics.Dispose();
            hasIntroduction = !cover.HoldsIntroduction;
        }

        private void DrawLogo(ExportLogo logo, double left, double top, double width, double height)
        {
            using var stream = new MemoryStream(logo.Png);
            using var image = XImage.FromStream(stream);
            graphics.DrawImage(image, left, top, width, height);
        }

        private void WriteHeading()
        {
            AddPage(isFirst: true);
            var titleFont = CreateFont(source.Style.Font, 36, isBold: true);
            y = Top;
            if (source.Style.Logo is { } logo)
            {
                var (width, height) = logo.Fit(240 * Pixel, 48 * Pixel);
                DrawLogo(logo, Left, y, width, height);
                y += height + 24 * Pixel;
            }

            foreach (var line in Wrap(source.Title, titleFont, Right - Left))
            {
                DrawLine(line, titleFont, Left, 44 * Pixel);
            }

            y += Space;
            WriteIntroduction();
        }

        private void WriteIntroduction()
        {
            foreach (var paragraph in ExportDocument.SplitLines(source.Introduction))
            {
                WriteText(Wrap(paragraph, bodyFont, Right - Left), Left);
                y += 6 * Pixel;
            }

            y += StepSpace;
        }

        private void WriteStep(ExportStep step, bool isLast)
        {
            var title = Wrap(step.Title, stepFont, TextWidth);
            var paragraphs = ExportDocument.SplitLines(step.Description).Select(p => Wrap(p, bodyFont, TextWidth)).ToList();
            var textHeight = Math.Max(StopSize, title.Count * TitleHeight) + Space
                + paragraphs.Sum(p => p.Count * BodyHeight) + (paragraphs.Count > 0 ? Space : 0);
            var page = ContentBottom - ContentTop;
            var full = GetImageSize(step, page);

            // A step stays on one page. The image only gets smaller when a whole page is not enough.
            var fitsOnPage = page - textHeight >= Math.Min(full.Height, MinimumImage);
            var image = fitsOnPage ? GetImageSize(step, page - textHeight) : full;
            if (y + (fitsOnPage ? textHeight + image.Height : StopSize + 3 * BodyHeight) > ContentBottom + 0.5)
            {
                NextPage();
            }

            var stopTop = y;
            lineStart ??= stopTop + StopSize / 2;
            if (isLast)
            {
                // The line ends at the last stop.
                FinishLine(stopTop + StopSize / 2);
                lineStart = null;
            }

            DrawStop(step.Number, stopTop);
            stops.Add(stopTop);
            pdf.Outlines.Add($"{step.Number}. {step.Title}", pdf.Pages[^1]);

            // The first line of the title stands level with the number.
            y = stopTop + (StopSize - TitleHeight) / 2;
            foreach (var line in title)
            {
                DrawLine(line, stepFont, TextLeft, TitleHeight);
            }

            y = Math.Max(y, stopTop + StopSize) + Space;
            foreach (var paragraph in paragraphs)
            {
                WriteText(paragraph, TextLeft);
            }

            y += paragraphs.Count > 0 ? Space : 0;
            if (y + image.Height > ContentBottom + 0.5)
            {
                NextPage();
            }

            DrawImage(step, image);
            y += image.Height + StepSpace;
        }

        private void WriteText(IEnumerable<string> lines, double left)
        {
            foreach (var line in lines)
            {
                if (y + BodyHeight > ContentBottom)
                {
                    NextPage();
                }

                DrawLine(line, bodyFont, left, BodyHeight);
            }
        }

        private void DrawLine(string text, XFont font, double left, double height, XBrush? brush = null)
        {
            graphics.DrawString(text, font, brush ?? night, new XRect(left, y, Right - left, height), XStringFormats.CenterLeft);
            y += height;
        }

        private void DrawImage(ExportStep step, XSize size)
        {
            using var stream = new MemoryStream(step.Png);
            using var image = XImage.FromStream(stream);
            graphics.DrawImage(image, TextLeft, y, size.Width, size.Height);
            graphics.DrawRectangle(new XPen(ToColor(source.Style.ImageBorder), Pixel), TextLeft + Pixel / 2, y + Pixel / 2, size.Width - Pixel, size.Height - Pixel);
        }

        private void DrawStop(int number, double top)
        {
            var inside = StopLine / 2;
            graphics.DrawEllipse(
                new XPen(ToColor(source.Style.Palette.Night), StopLine), CreateBrush(source.Style.Palette.White),
                Left + inside, top + inside, StopSize - StopLine, StopSize - StopLine);
            graphics.DrawString(number.ToString(CultureInfo.InvariantCulture), number > 99 ? CreateFont(source.Style.Font, 11, isBold: true) : numberFont, night,
                new XRect(Left, top, StopSize, StopSize), XStringFormats.Center);
        }

        /// <summary>Images fill the text width. Only a very small one stays smaller, as it would become blurry.</summary>
        private static XSize GetImageSize(ExportStep step, double maximumHeight)
        {
            var width = Math.Min(TextWidth, step.Width * Pixel * MaximumEnlargement);
            var height = width * step.Height / step.Width;
            return height <= maximumHeight ? new XSize(width, height) : new XSize(width * maximumHeight / height, maximumHeight);
        }

        private void NextPage()
        {
            FinishLine(ContentBottom);
            AddPage(isFirst: false);
            y = ContentTop;
            if (lineStart is not null)
            {
                lineStart = ContentTop;
            }
        }

        /// <summary>Draws the line on this page. It is drawn after the stops, so it leaves them out.</summary>
        private void FinishLine(double end)
        {
            if (lineStart is not { } start || end <= start)
            {
                return;
            }

            var from = start;
            foreach (var stop in stops.Where(s => s + StopSize > start && s < end).Append(end).Order())
            {
                if (stop > from)
                {
                    graphics.DrawRectangle(night, LineMiddle - Line / 2, from, Line, stop - from + (stop == end ? 0 : 1));
                }

                from = stop + StopSize - 1;
            }
        }

        private void AddPage(bool isFirst)
        {
            graphics?.Dispose();
            stops.Clear();
            var page = pdf.AddPage();
            page.Size = PageSize.A4;
            graphics = XGraphics.FromPdfPage(page);
            if (!isFirst)
            {
                var font = CreateFont(source.Style.Font, 18, isBold: true);
                var room = Right - Left;
                if (source.Style.Logo is { } logo)
                {
                    var (width, height) = logo.Fit(160 * Pixel, 32 * Pixel);
                    DrawLogo(logo, Right - width, Top + (27 * Pixel - height) / 2, width, height);
                    room -= width + 24 * Pixel;
                }

                var title = Wrap(source.Title, font, room);
                graphics.DrawString(title.Count > 1 ? title[0] + "..." : title[0], font, night, new XRect(Left, Top, Right - Left, 27 * Pixel), XStringFormats.CenterLeft);
            }

            if (source.Style.ShowsCredit)
            {
                using var stream = new MemoryStream(mark);
                using var image = XImage.FromStream(stream);
                var size = 20 * Pixel;
                graphics.DrawImage(image, Left, FooterTop + (FooterHeight - size) / 2, size, size);
                graphics.DrawString(ExportStyle.Credit, CreateFont(source.Style.Font, 14), CreateBrush(source.Style.Caption),
                    new XRect(Left + 28 * Pixel, FooterTop, 300, FooterHeight), XStringFormats.CenterLeft);
            }
        }

        private List<string> Wrap(string text, XFont font, double width)
        {
            var lines = new List<string>();
            var line = "";
            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(w => SplitWord(w, font, width)))
            {
                var longer = line.Length == 0 ? word : $"{line} {word}";
                if (line.Length > 0 && measure.MeasureString(longer, font).Width > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                {
                    line = longer;
                }
            }

            lines.Add(line);
            return lines;
        }

        /// <summary>A web address can be wider than the page.</summary>
        private IEnumerable<string> SplitWord(string word, XFont font, double width)
        {
            while (measure.MeasureString(word, font).Width > width)
            {
                var length = word.Length;
                while (length > 1 && measure.MeasureString(word[..length], font).Width > width)
                {
                    length--;
                }

                if (char.IsHighSurrogate(word[length - 1]) && length > 1)
                {
                    length--;
                }

                yield return word[..length];
                word = word[length..];
            }

            yield return word;
        }

        private static XColor ToColor(MediaColor color) => XColor.FromArgb(color.R, color.G, color.B);
    }

    /// <summary>Gives PDFsharp the font files, so the PDF looks the same on every computer.</summary>
    private sealed class FontResolver : IFontResolver
    {
        private const string BoldEnd = "#bold";
        private readonly ConcurrentDictionary<string, ExportFont> fonts = new();

        public void Add(ExportFont font) => fonts[font.Name] = font;

        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) => new(isBold ? familyName + BoldEnd : familyName);

        public byte[] GetFont(string faceName) =>
            faceName.EndsWith(BoldEnd) ? fonts[faceName[..^BoldEnd.Length]].Bold : fonts[faceName].Regular;
    }
}
