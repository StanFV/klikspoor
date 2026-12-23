using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace Klikspoor.Export;

/// <summary>A font for exports. The PDF needs the font files themselves.</summary>
/// <param name="IsSupplied">Only the supplied font may travel in a web page. Others go by name.</param>
public sealed record ExportFont(string Name, byte[] Regular, byte[] Bold, bool IsSupplied)
{
    public const string StandardName = "Atkinson Hyperlegible Next";

    public static ExportFont Standard { get; } = new(
        StandardName, ExportDocument.GetFont("AtkinsonHyperlegibleNext-Regular"), ExportDocument.GetFont("AtkinsonHyperlegibleNext-Bold"), IsSupplied: true);

    /// <summary>Fonts on this computer with a regular and a bold file that a PDF may contain.</summary>
    public static IReadOnlyList<string> ListInstalled() => Fonts.SystemFontFamilies
        .Where(f => FindFiles(f) is not null).Select(GetName)
        .Where(n => n != StandardName).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>Null when the font is not on this computer or cannot be read.</summary>
    public static ExportFont? Find(string name)
    {
        if (name == StandardName)
        {
            return Standard;
        }

        try
        {
            return FindFiles(new FontFamily(name)) is var (regular, bold)
                ? new ExportFont(name, File.ReadAllBytes(regular), File.ReadAllBytes(bold), IsSupplied: false)
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string GetName(FontFamily family) =>
        family.FamilyNames.TryGetValue(XmlLanguage.GetLanguage("en-us"), out var name) ? name : family.Source;

    private static (string Regular, string Bold)? FindFiles(FontFamily family) =>
        FindFile(family, FontWeights.Normal) is { } regular && FindFile(family, FontWeights.Bold) is { } bold && regular != bold ? (regular, bold) : null;

    private static string? FindFile(FontFamily family, FontWeight weight)
    {
        try
        {
            var typeface = new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal);
            // Without this check, WPF quietly gives the file of another font or draws the bold itself.
            return typeface.TryGetGlyphTypeface(out var glyphs)
                && glyphs.StyleSimulations == StyleSimulations.None
                && glyphs.Weight == weight && glyphs.Style == FontStyles.Normal
                && glyphs.FamilyNames.Values.Contains(GetName(family))
                && !glyphs.Symbol
                && glyphs.FontUri is { IsFile: true } uri
                && Path.GetExtension(uri.LocalPath).Equals(".ttf", StringComparison.OrdinalIgnoreCase)
                && MayBeEmbedded(glyphs.EmbeddingRights)
                    ? uri.LocalPath
                    : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException)
        {
            return null;
        }
    }

    // A PDF only contains the characters that it uses, so the font also has to allow that.
    private static bool MayBeEmbedded(FontEmbeddingRight right) => right
        is FontEmbeddingRight.Installable or FontEmbeddingRight.Editable or FontEmbeddingRight.PreviewAndPrint;
}
