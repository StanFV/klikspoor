namespace Klikspoor.Core.Model;

/// <summary>
/// Position and Size are the top left corner and the area. For an arrow they are the start and the
/// distance to the tip, which may be negative. For text the height is the height of one line.
/// </summary>
public sealed class Annotation
{
    public AnnotationType Type { get; set; }
    public PixelPoint Position { get; set; }
    public PixelSize Size { get; set; }

    /// <summary>A name from <see cref="MarkColors"/>.</summary>
    public string Color { get; set; } = "";

    public string Text { get; set; } = "";
}

/// <summary>Names instead of colour codes, so an export template can use its own accent colour.</summary>
public static class MarkColors
{
    public const string Accent = "accent";
    public const string Blue = "blue";
    public const string White = "white";
}

public enum AnnotationType
{
    Arrow,
    Frame,
    Text,
    Number,
    Blur,
}
