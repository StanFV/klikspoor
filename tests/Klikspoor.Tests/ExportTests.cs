using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Klikspoor.Core.Model;
using Klikspoor.Core.Storage;
using Klikspoor.Export;
using PdfSharp.Pdf.IO;
using Color = System.Windows.Media.Color;

namespace Klikspoor.Tests;

public sealed class ExportTests : IDisposable
{
    private static readonly ExportStyle Look = new(TestPalette.Create(), Colors.Silver, Colors.Gray);

    private readonly TemporaryFolder folder = new();
    private readonly GuideStore store;
    private readonly Guide guide = new() { Title = "Factuur <goedkeuren> & \"betalen\"", Introduction = "Eerste regel\nTweede regel" };

    public ExportTests()
    {
        store = new GuideStore(Path.Combine(folder.Path, "guides"));
        for (var i = 1; i <= 3; i++)
        {
            AddStep($"Klik op \"Knop {i}\"", 800, 500);
        }
    }

    public void Dispose() => folder.Dispose();

    [Fact]
    public void EveryExportContainsTheSamePictures()
    {
        var document = Create();
        var expected = document.Steps.Select(s => Convert.ToBase64String(s.Png)).ToList();

        var html = HtmlExporter.CreatePage(document);
        Assert.Equal(expected, FindHtmlImages(html));
        Assert.Equal(expected, FindHtmlImages(HtmlExporter.CreateFragment(document)));

        var word = PathTo("a.docx");
        WordExporter.Save(document, word);
        using (var package = WordprocessingDocument.Open(word, false))
        {
            var main = package.MainDocumentPart!;
            // The stops on the line are images too, but have no place in the text.
            Assert.Equal(expected, main.Document!.Descendants<DocumentFormat.OpenXml.Drawing.Wordprocessing.Inline>()
                .SelectMany(i => i.Descendants<DocumentFormat.OpenXml.Drawing.Blip>()).Select(b => Convert.ToBase64String(ReadAll(main.GetPartById(b.Embed!).GetStream()))));
        }

        var images = PngExporter.Save(document, folder.Path);
        Assert.Equal(expected, Directory.GetFiles(images).Order().Select(f => Convert.ToBase64String(File.ReadAllBytes(f))));
    }

    [Fact]
    public void BlurredContentIsInNoExport()
    {
        // The secret stripes are the only pure white in the image. After the blur, no white pixel may be left.
        var document = Create();

        Assert.All(document.Steps, s => Assert.True(CountWhite(s.Png) == 0));
        var original = store.GetImagePath(guide.Id, guide.Steps[0].ImageFileName);
        Assert.True(CountWhite(File.ReadAllBytes(original)) > 0);

        var pdf = PathTo("a.pdf");
        PdfExporter.Save(document, pdf);
        Assert.Equal(0, CountWhiteInPdf(pdf));
    }

    [Fact]
    public void NamesOfWindowsAndElementsStayOut()
    {
        var document = Create();
        PdfExporter.Save(document, PathTo("a.pdf"));
        WordExporter.Save(document, PathTo("a.docx"));
        var content = HtmlExporter.CreatePage(document) + Encoding.Latin1.GetString(File.ReadAllBytes(PathTo("a.pdf")));
        using (var zip = ZipFile.OpenRead(PathTo("a.docx")))
        {
            content += string.Concat(zip.Entries.Select(e => Encoding.UTF8.GetString(ReadAll(e.Open()))));
        }

        Assert.DoesNotContain("GeheimVenster", content);
        Assert.DoesNotContain("GeheimElement", content);
        Assert.DoesNotContain(Environment.UserName, content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheWordFileIsValidAndItsTextIsEditable()
    {
        var path = PathTo("a.docx");
        guide.Steps[0].Description = "Regel 1\nRegel 2 \u0001";
        WordExporter.Save(Create(), path);

        using var word = WordprocessingDocument.Open(path, false);
        Assert.Empty(new OpenXmlValidator().Validate(word).Select(e => $"{e.Path?.XPath}: {e.Description}"));
        var texts = word.MainDocumentPart!.Document!.Descendants<Text>().Select(t => t.Text).ToList();
        Assert.Contains("Klik op \"Knop 2\"", texts);
        Assert.Contains("Regel 2", texts);
    }

    [Theory]
    [InlineData(1440, 900, 6, 3)]
    [InlineData(1920, 1080, 6, 3)]
    [InlineData(800, 1200, 4, 4)]
    public void AStepStaysOnOnePageAndOrdinaryStepsShareAPage(int width, int height, int steps, int pages)
    {
        guide.Introduction = "";
        guide.Title = "Kort";
        guide.Steps.Clear();
        for (var i = 0; i < steps; i++)
        {
            AddStep("Klik", width, height);
        }

        PdfExporter.Save(Create(), PathTo("a.pdf"));

        // The large title takes room on the first page, so that one can hold a step less.
        using var pdf = PdfReader.Open(PathTo("a.pdf"), PdfDocumentOpenMode.Import);
        Assert.InRange(pdf.PageCount, pages, pages + 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCreditCanBeTurnedOff(bool isShown)
    {
        var document = ExportDocument.Create(guide, store, Look with { ShowsCredit = isShown });
        WordExporter.Save(document, PathTo("a.docx"));
        using var word = WordprocessingDocument.Open(PathTo("a.docx"), false);

        Assert.Equal(isShown, HtmlExporter.CreatePage(document).Contains("Gemaakt met Klikspoor"));
        Assert.All(word.MainDocumentPart!.FooterParts, f => Assert.Equal(isShown, f.Footer!.InnerText.Contains("Gemaakt met Klikspoor")));
    }

    [Fact]
    public void AVeryLongTextStillGivesAPdf()
    {
        guide.Steps[0].Title = new string('w', 300);
        guide.Steps[0].Description = string.Join('\n', Enumerable.Repeat(new string('x', 200) + " woorden met spaties erin", 60));

        PdfExporter.Save(Create(), PathTo("a.pdf"));

        using var pdf = PdfReader.Open(PathTo("a.pdf"), PdfDocumentOpenMode.Import);
        Assert.True(pdf.PageCount > 3);
    }

    [Fact]
    public void TheHtmlIsEscapedAndLoadsNothing()
    {
        var html = HtmlExporter.CreatePage(Create());

        Assert.Contains("<h1>Factuur &lt;goedkeuren&gt; &amp; &quot;betalen&quot;</h1>", html);
        Assert.DoesNotContain("http://", html);
        Assert.DoesNotContain("https://", html);
        Assert.DoesNotContain("<script", html);
    }

    [Fact]
    public void TheClipboardPositionsPointToTheFragment()
    {
        guide.Title = "Één titel";
        var data = HtmlExporter.CreateClipboardData(Create());
        var text = Encoding.UTF8.GetString(data);
        int Position(string name) => int.Parse(Regex.Match(text, name + @":(\d+)").Groups[1].Value);

        Assert.Equal(HtmlExporter.CreateFragment(Create()), Encoding.UTF8.GetString(data[Position("StartFragment")..Position("EndFragment")]));
        Assert.StartsWith("<html>", Encoding.UTF8.GetString(data[Position("StartHTML")..]));
        Assert.Equal(data.Length, Position("EndHTML"));
    }

    [Fact]
    public void ImagesNeverOverwriteAnEarlierExport()
    {
        var document = Create();

        var first = PngExporter.Save(document, folder.Path);
        var second = PngExporter.Save(document, folder.Path);

        Assert.NotEqual(first, second);
        Assert.Equal(["Stap 01.png", "Stap 02.png", "Stap 03.png"], Directory.GetFiles(second).Select(Path.GetFileName).Order());
    }

    [Theory]
    [InlineData("Factuur: 1/2?", "Factuur- 1-2")]
    [InlineData("  ...", "Handleiding")]
    [InlineData("con", "Handleiding")]
    [InlineData("nul.txt", "Handleiding")]
    public void MakesASafeFileName(string title, string expected) => Assert.Equal(expected, FileNames.FromTitle(title));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCoverAddsOnePageWithoutANumber(bool hasLogo)
    {
        var look = hasLogo ? Look.Apply(OwnTemplate, null, CreateLogo()) : Look;
        PdfExporter.Save(ExportDocument.Create(guide, store, look with { ShowsCover = false }), PathTo("a.pdf"));
        var document = ExportDocument.Create(guide, store, look with { ShowsCover = true });
        PdfExporter.Save(document, PathTo("b.pdf"));
        using var without = PdfReader.Open(PathTo("a.pdf"), PdfDocumentOpenMode.Import);
        using var with = PdfReader.Open(PathTo("b.pdf"), PdfDocumentOpenMode.Import);
        // The cover takes the title and introduction from the first page, so the steps can need a page less.
        Assert.InRange(with.PageCount, without.PageCount, without.PageCount + 1);

        WordExporter.Save(document, PathTo("b.docx"));
        using var word = WordprocessingDocument.Open(PathTo("b.docx"), false);
        Assert.Empty(new OpenXmlValidator().Validate(word).Select(e => $"{e.Path?.XPath}: {e.Description}"));
        var sections = word.MainDocumentPart!.Document!.Descendants<SectionProperties>().ToList();
        Assert.Equal(2, sections.Count);
        Assert.Empty(sections[0].Elements<FooterReference>());
        Assert.NotEmpty(sections[1].Elements<FooterReference>());
        Assert.Equal(hasLogo, word.MainDocumentPart.HeaderParts.Single().ImageParts.Any());

        var html = HtmlExporter.CreatePage(document);
        Assert.Contains("<section class=\"cover\">", html);
        Assert.Single(Regex.Matches(html, "Tweede regel"));
        Assert.Contains("3 stappen", html);
    }

    [Fact]
    public void AVeryLongIntroductionMovesToTheFirstPageWithSteps()
    {
        guide.Introduction = string.Join('\n', Enumerable.Repeat("Een regel met genoeg woorden om de hele breedte van de bladzijde te vullen en nog wat meer", 30));
        var document = ExportDocument.Create(guide, store, Look with { ShowsCover = true });

        PdfExporter.Save(document, PathTo("a.pdf"));
        WordExporter.Save(document, PathTo("a.docx"));

        using var word = WordprocessingDocument.Open(PathTo("a.docx"), false);
        var section = word.MainDocumentPart!.Document!.Descendants<SectionProperties>().First();
        Assert.All(word.MainDocumentPart.Document.Descendants<Text>().Where(t => t.Text.StartsWith("Een regel")), t => Assert.True(t.IsAfter(section)));
    }

    [Fact]
    public void ATemplateChangesTheAccentTheColoursAndTheFont()
    {
        var font = ExportFont.Find("Arial")!;
        Assert.Contains("Arial", ExportFont.ListInstalled());
        Assert.Null(ExportFont.Find("Dit lettertype bestaat niet"));
        guide.Steps[0].ClickPosition = new PixelPoint(600, 350);
        var look = Look.Apply(OwnTemplate, font, CreateLogo()) with { ShowsCover = true };
        var document = ExportDocument.Create(guide, store, look);
        PdfExporter.Save(document, PathTo("a.pdf"));
        WordExporter.Save(document, PathTo("a.docx"));
        var html = HtmlExporter.CreatePage(document);

        Assert.Contains("#0B5D3B", html);
        Assert.Contains($"'{font.Name}'", html);
        Assert.DoesNotContain("@font-face", html);
        Assert.Contains(font.Name.Replace(" ", ""), Encoding.Latin1.GetString(File.ReadAllBytes(PathTo("a.pdf"))).Replace("#20", ""));
        using var word = WordprocessingDocument.Open(PathTo("a.docx"), false);
        Assert.Contains(font.Name, word.MainDocumentPart!.StyleDefinitionsPart!.Styles!.OuterXml);
        Assert.Contains(Color.FromRgb(0x00, 0x66, 0xFF), ReadColors(document.Steps[0].Png));
        Assert.DoesNotContain(Colors.Red, ReadColors(document.Steps[0].Png));
    }

    private static readonly ExportTemplate OwnTemplate = new() { Name = "Eigen", Accent = "#0066FF", Text = "#0B5D3B" };

    private static byte[] CreateLogo()
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(4, 2, 96, 96, PixelFormats.Bgr24, null, new byte[24], 12)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static HashSet<Color> ReadColors(byte[] png)
    {
        var image = new FormatConvertedBitmap(BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgr24, null, 0);
        var stride = image.PixelWidth * 3;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        return Enumerable.Range(0, pixels.Length / 3).Select(i => Color.FromRgb(pixels[i * 3 + 2], pixels[i * 3 + 1], pixels[i * 3])).ToHashSet();
    }

    private ExportDocument Create() => ExportDocument.Create(guide, store, Look);

    private string PathTo(string name) => Path.Combine(folder.Path, name);

    private void AddStep(string title, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)(100 + guide.Steps.Count * 10));
        for (var y = 100; y < 140; y++)
        {
            for (var x = 100; x < 300; x += 4)
            {
                Array.Fill(pixels, (byte)255, (y * width + x) * 4, 4);
            }
        }

        var step = new Step
        {
            Title = title,
            WindowTitle = "GeheimVenster",
            ElementName = "GeheimElement",
            Annotations = { new Annotation { Type = AnnotationType.Blur, Position = new PixelPoint(100, 100), Size = new PixelSize(200, 40) } },
        };
        step.ImageFileName = $"{step.Id}.png";
        store.SaveImage(guide.Id, step.ImageFileName, stream =>
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4)));
            encoder.Save(stream);
        });
        guide.Steps.Add(step);
    }

    private static List<string> FindHtmlImages(string html) =>
        Regex.Matches(html, "data:image/png;base64,([^\"]+)").Select(m => m.Groups[1].Value).ToList();

    private static int CountWhite(byte[] png)
    {
        var image = new FormatConvertedBitmap(BitmapFrame.Create(new MemoryStream(png)), PixelFormats.Bgr24, null, 0);
        var stride = image.PixelWidth * 3;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        return CountWhitePixels(pixels);
    }

    private static int CountWhiteInPdf(string path)
    {
        using var pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
        var count = 0;
        var found = 0;
        foreach (var page in pdf.Pages)
        {
            var objects = page.Elements.GetDictionary("/Resources")?.Elements.GetDictionary("/XObject");
            foreach (var key in objects?.Elements.Keys.ToList() ?? [])
            {
                // The logo at the bottom is an image too.
                if (objects!.Elements.GetDictionary(key) is { Stream: { } stream } image && image.Elements.GetName("/Subtype") == "/Image"
                    && image.Elements.GetInteger("/Width") == 800)
                {
                    found++;
                    count += CountWhitePixels(stream.UnfilteredValue);
                }
            }
        }

        Assert.Equal(3, found);
        return count;
    }

    private static int CountWhitePixels(byte[] pixels)
    {
        var count = 0;
        for (var i = 0; i + 2 < pixels.Length; i += 3)
        {
            if (pixels[i] == 255 && pixels[i + 1] == 255 && pixels[i + 2] == 255)
            {
                count++;
            }
        }

        return count;
    }

    private static byte[] ReadAll(Stream stream)
    {
        using (stream)
        {
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
    }
}
