using System.IO;
using System.Text.RegularExpressions;

namespace Klikspoor.Tests;

public class ThemeTests
{
    private static readonly string AppFolder = Path.Combine(Repository.Root, "src", "Klikspoor.App");
    private static readonly string ThemeFile = Path.Combine(AppFolder, "Theme", "Klikspoor.xaml");

    [Fact]
    public void ContainsEveryColourOfTheStyleGuide()
    {
        var guide = File.ReadAllText(Path.Combine(Repository.Root, "klikspoor-design", "HUISSTIJL.md"));
        var theme = File.ReadAllText(ThemeFile);
        var colours = Regex.Matches(guide, @"^\| [^|]+ \| `(#[0-9A-F]{6})` \|", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(15, colours.Count);
        Assert.All(colours, colour => Assert.Contains(colour, theme));
    }

    [Fact]
    public void ColourCodesOnlyAppearInTheTheme()
    {
        var offenders = Directory.EnumerateFiles(AppFolder, "*.xaml", SearchOption.AllDirectories)
            .Where(f => f != ThemeFile && Regex.IsMatch(File.ReadAllText(f), "\"#[0-9A-Fa-f]{3,8}\""));

        Assert.Empty(offenders);
    }
}
