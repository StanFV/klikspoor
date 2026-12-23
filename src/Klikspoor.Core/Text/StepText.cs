using System.Globalization;
using System.Text;
using Klikspoor.Core.Model;

namespace Klikspoor.Core.Text;

/// <summary>Writes the Dutch title of a step.</summary>
public static class StepText
{
    public const string Screenshot = "Bekijk het scherm";

    private const int MaximumNameLength = 60;

    public static string ForClick(ClickButton button, string? elementName, ElementKind? kind, bool isDoubleClick = false)
    {
        var name = CleanName(elementName);
        var target = name is null
            ? "op de gemarkeerde plek"
            : kind switch
            {
                ElementKind.Field => $"in het veld \"{name}\"",
                ElementKind.CheckBox => $"op het selectievakje \"{name}\"",
                ElementKind.ComboBox => $"op de keuzelijst \"{name}\"",
                ElementKind.Tab => $"op het tabblad \"{name}\"",
                _ => $"op \"{name}\"",
            };
        var action = (button, isDoubleClick) switch
        {
            (ClickButton.Left, false) => "Klik",
            (ClickButton.Left, true) => "Dubbelklik",
            (ClickButton.Right, _) => "Klik met de rechtermuisknop",
            _ => "Klik met de middelste muisknop",
        };
        return $"{action} {target}";
    }

    /// <summary>Returns null when nothing readable is left, for example for a button that only has an icon.</summary>
    public static string? CleanName(string? name)
    {
        if (name is null)
        {
            return null;
        }

        var text = new StringBuilder();
        foreach (var character in name)
        {
            if (char.IsWhiteSpace(character))
            {
                if (text.Length > 0 && text[^1] != ' ')
                {
                    text.Append(' ');
                }
            }
            else if (char.GetUnicodeCategory(character) is not
                (UnicodeCategory.PrivateUse or UnicodeCategory.Control or UnicodeCategory.Format))
            {
                text.Append(character == '"' ? '\'' : character);
            }
        }

        var clean = text.ToString().Trim();
        if (!clean.Any(char.IsLetterOrDigit))
        {
            return null;
        }

        if (clean.Length <= MaximumNameLength)
        {
            return clean;
        }

        var end = clean.LastIndexOf(' ', MaximumNameLength);
        if (end < MaximumNameLength / 2)
        {
            end = char.IsHighSurrogate(clean[MaximumNameLength - 1]) ? MaximumNameLength - 1 : MaximumNameLength;
        }

        return clean[..end].TrimEnd(' ', ',', '.', ':', ';') + "...";
    }
}
