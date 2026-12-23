using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;

namespace Klikspoor.Tests;

public sealed class TemplateTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly TemplateStore store;

    public TemplateTests() => store = new TemplateStore(Path.Combine(folder.Path, "templates"));

    public void Dispose() => folder.Dispose();

    [Fact]
    public void SavesAndLoadsATemplateWithItsLogo()
    {
        var template = new ExportTemplate { Name = "Klant", Accent = "#112233", Text = "#445566", Font = "Georgia" };

        store.Save(template, [1, 2, 3]);

        Assert.Equal(template, Assert.Single(store.List()));
        Assert.Equal([1, 2, 3], store.LoadLogo(template.Id)!);
        store.Save(template, null);
        Assert.Null(store.LoadLogo(template.Id));
    }

    [Fact]
    public void ADamagedTemplateDoesNotBlockTheOthers()
    {
        store.Save(new ExportTemplate { Name = "B" }, null);
        store.Save(new ExportTemplate { Name = "a" }, null);
        var damaged = Path.Combine(folder.Path, "templates", Guid.NewGuid().ToString());
        Directory.CreateDirectory(damaged);
        File.WriteAllText(Path.Combine(damaged, "template.json"), "{");

        Assert.Equal(["a", "B"], store.List().Select(t => t.Name));
    }

    [Fact]
    public void ALogoIsReadFromSvgAndPng()
    {
        var svg = Write("logo.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 30 10\"><path d=\"M0 0h30v10z\"/></svg>");
        var png = LogoImage.ReadAsPng(svg);
        var path = Path.Combine(folder.Path, "logo.png");
        File.WriteAllBytes(path, png);

        Assert.Equal((1200, 400), GetSize(png));
        Assert.Equal((1200, 400), GetSize(LogoImage.ReadAsPng(path)));
    }

    [Fact]
    public void AWhiteLogoAndAFileThatIsNoImageAreRefused()
    {
        var white = Write("wit.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 30 10\"><path fill=\"#fff\" d=\"M0 0h30v10z\"/></svg>");

        Assert.Throws<InvalidDataException>(() => LogoImage.ReadAsPng(white));
        Assert.Throws<NotSupportedException>(() => LogoImage.ReadAsPng(Write("tekst.png", "geen afbeelding")));
    }

    [Theory]
    [InlineData("#D3145A", true)]
    [InlineData("d3145a", true)]
    [InlineData("#D31", false)]
    [InlineData("rood", false)]
    [InlineData("+12345", false)]
    public void ReadsAColour(string text, bool isValid) =>
        Assert.Equal(isValid, ColorTools.Parse(text) is not null);

    [Fact]
    public void TextOnALightAccentIsDark()
    {
        Assert.Equal(21, ColorTools.GetContrast(Colors.Black, Colors.White), 3);
        Assert.Equal(Colors.White, TestPalette.Create().OnClick);
        Assert.Equal(Colors.Navy, (TestPalette.Create() with { Click = Colors.Gold }).OnClick);
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(folder.Path, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static (int, int) GetSize(byte[] png)
    {
        var frame = BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        return (frame.PixelWidth, frame.PixelHeight);
    }
}
