using Klikspoor.Core.Model;
using Klikspoor.Core.Text;

namespace Klikspoor.Tests;

public class StepTextTests
{
    [Theory]
    [InlineData(ClickButton.Left, "Opslaan", ElementKind.Button, false, "Klik op \"Opslaan\"")]
    [InlineData(ClickButton.Left, "E-mailadres", ElementKind.Field, false, "Klik in het veld \"E-mailadres\"")]
    [InlineData(ClickButton.Left, "Akkoord", ElementKind.CheckBox, false, "Klik op het selectievakje \"Akkoord\"")]
    [InlineData(ClickButton.Left, "Land", ElementKind.ComboBox, false, "Klik op de keuzelijst \"Land\"")]
    [InlineData(ClickButton.Left, "Start", ElementKind.Tab, false, "Klik op het tabblad \"Start\"")]
    [InlineData(ClickButton.Left, "Rapport", ElementKind.ListItem, true, "Dubbelklik op \"Rapport\"")]
    [InlineData(ClickButton.Right, "Rapport", ElementKind.ListItem, false, "Klik met de rechtermuisknop op \"Rapport\"")]
    [InlineData(ClickButton.Middle, "Nieuws", ElementKind.Link, false, "Klik met de middelste muisknop op \"Nieuws\"")]
    [InlineData(ClickButton.Left, null, null, false, "Klik op de gemarkeerde plek")]
    [InlineData(ClickButton.Left, "\uE74E", ElementKind.Button, false, "Klik op de gemarkeerde plek")]
    public void DescribesTheClick(ClickButton button, string? name, ElementKind? kind, bool isDouble, string expected) =>
        Assert.Equal(expected, StepText.ForClick(button, name, kind, isDouble));

    [Theory]
    [InlineData("  Nieuw \r\n bericht ", "Nieuw bericht")]
    [InlineData("\uE710 Toevoegen", "Toevoegen")]
    [InlineData("Map \"A\"", "Map 'A'")]
    [InlineData("---", null)]
    public void CleansTheName(string name, string? expected) => Assert.Equal(expected, StepText.CleanName(name));

    [Fact]
    public void ShortensALongNameAtAWord()
    {
        var name = StepText.CleanName("Lees hier alles over de nieuwe voorwaarden, tarieven en levertijden van dit jaar");

        Assert.Equal("Lees hier alles over de nieuwe voorwaarden, tarieven en...", name);
    }
}
