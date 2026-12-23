using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;

namespace Klikspoor.Export;

/// <summary>The look of an export.</summary>
/// <param name="ImageBorder">The thin line around every screenshot.</param>
/// <param name="Caption">The text at the bottom of a page.</param>
/// <param name="ShowsCredit">Whether the page says that it was made with Klikspoor.</param>
public sealed record ExportStyle(RenderPalette Palette, Color ImageBorder, Color Caption, bool ShowsCredit = true)
{
    internal const string Credit = "Gemaakt met Klikspoor";
    private const double ReadableContrast = 4.5;

    public ExportFont Font { get; init; } = ExportFont.Standard;

    public ExportLogo? Logo { get; init; }

    public bool ShowsCover { get; init; }

    /// <summary>The logo of Klikspoor in the credit keeps its own colours, also in the style of someone else.</summary>
    internal RenderPalette CreditPalette { get; private init; } = Palette;

    /// <summary>Derives the softer colours from the text colour, so a template only needs two.</summary>
    /// <param name="font">Null keeps the supplied font.</param>
    /// <param name="logo">The PNG file.</param>
    public ExportStyle Apply(ExportTemplate template, ExportFont? font, byte[]? logo)
    {
        var text = ColorTools.Parse(template.Text) ?? Palette.Night;
        var caption = ColorTools.Mix(text, Palette.White, 0.25);
        return this with
        {
            Palette = Palette with
            {
                Click = ColorTools.Parse(template.Accent) ?? Palette.Click,
                Night = text,
                Font = font is null or { IsSupplied: true } ? Palette.Font : new FontFamily(font.Name),
            },
            ImageBorder = ColorTools.Mix(text, Palette.White, 0.72),
            Caption = ColorTools.GetContrast(caption, Palette.White) >= ReadableContrast ? caption : text,
            Font = font ?? ExportFont.Standard,
            Logo = logo is null ? null : ExportLogo.Create(logo),
        };
    }
}

public sealed record ExportLogo(byte[] Png, int Width, int Height)
{
    public static ExportLogo Create(byte[] png)
    {
        using var stream = new MemoryStream(png);
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        return new ExportLogo(png, frame.PixelWidth, frame.PixelHeight);
    }

    /// <summary>The largest size within the given one, in the ratio of the logo.</summary>
    internal (double Width, double Height) Fit(double width, double height)
    {
        var scale = Math.Min(width / Width, height / Height);
        return (Width * scale, Height * scale);
    }
}
