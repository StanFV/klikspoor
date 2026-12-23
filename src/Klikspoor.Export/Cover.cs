using Klikspoor.Core.Text;

namespace Klikspoor.Export;

/// <summary>What the cover shows. The measurements are the pixels of the style guide, on a page of 794 x 1123.</summary>
internal sealed class Cover
{
    /// <summary>The dark area holds the title. Above it is room for the logo.</summary>
    public const double LogoTop = 60;
    public const double LogoHeight = 72;
    public const double LogoWidth = 300;
    public const double TopWithLogo = 192;
    public const double Bottom = 640;
    public const double Padding = 48;
    public const double TextWidth = 674;
    private const double RoomForIntroduction = 300;
    private const double IntroductionSize = 18;
    private const int MaximumTitleLines = 5;

    private readonly ExportDocument source;

    public Cover(ExportDocument source)
    {
        this.source = source;
        var font = source.Style.Palette.Font;
        TitleSize = new[] { 48.0, 36 }.FirstOrDefault(s => Mark.CountLines(source.Title, font, s, TextWidth, isBold: true) <= MaximumTitleLines, 26);
        var lines = ExportDocument.SplitLines(source.Introduction).Sum(l => Mark.CountLines(l, font, IntroductionSize, TextWidth, isBold: false) + 0.4);
        HoldsIntroduction = lines * IntroductionSize * 1.5 <= RoomForIntroduction;
    }

    public double Top => source.Style.Logo is null ? 0 : TopWithLogo;

    public double TitleSize { get; }

    /// <summary>A very long introduction goes to the first page with steps.</summary>
    public bool HoldsIntroduction { get; }

    public string StepsText => source.Steps.Count == 1 ? "1 stap" : $"{source.Steps.Count} stappen";

    public string DateText => $"Bijgewerkt op {Core.Text.DateText.Full(source.ModifiedAt)}";
}
