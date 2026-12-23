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
    public string Text { get; set; } = "";
}

public enum AnnotationType
{
    Arrow,
    Frame,
    Text,
    Number,
    Blur,
}
