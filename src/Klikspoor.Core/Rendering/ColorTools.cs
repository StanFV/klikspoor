using System.Globalization;
using System.Windows.Media;

namespace Klikspoor.Core.Rendering;

public static class ColorTools
{
    /// <summary>Reads #RRGGBB, also without the hash. Null when it is something else.</summary>
    public static Color? Parse(string text)
    {
        var hex = text.Trim().TrimStart('#');
        return hex.Length == 6 && int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
            ? Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value)
            : null;
    }

    public static string ToText(Color color) => string.Create(CultureInfo.InvariantCulture, $"#{color.R:X2}{color.G:X2}{color.B:X2}");

    /// <summary>The contrast of WCAG, from 1 to 21. Ordinary text needs at least 4.5.</summary>
    public static double GetContrast(Color first, Color second)
    {
        var (a, b) = (GetLuminance(first), GetLuminance(second));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <param name="part">How much of the second colour, from 0 to 1.</param>
    public static Color Mix(Color first, Color second, double part)
    {
        byte Between(byte a, byte b) => (byte)Math.Round(a + (b - a) * part);
        return Color.FromRgb(Between(first.R, second.R), Between(first.G, second.G), Between(first.B, second.B));
    }

    private static double GetLuminance(Color color)
    {
        static double Linear(byte value)
        {
            var part = value / 255.0;
            return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }
}
