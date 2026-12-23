namespace Klikspoor.Core.Model;

/// <summary>All positions are pixels relative to the original screenshot.</summary>
public sealed class Step
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int Order { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string ImageFileName { get; set; } = "";
    public PixelPoint? ClickPosition { get; set; }

    /// <summary>The scaling of the screen during the recording. 1 means 100%. Marks grow with it.</summary>
    public double Scale { get; set; } = 1;
    public ClickButton? Button { get; set; }

    /// <summary>Null means the standard marker: a frame around the known element, or else a ring on the click.</summary>
    public ClickMarker? Marker { get; set; }
    public string? ElementName { get; set; }
    public ElementKind? ElementType { get; set; }

    /// <summary>The place of the clicked element, so a marker can fit around it.</summary>
    public PixelRect? ElementArea { get; set; }
    public string? WindowTitle { get; set; }
    public PixelRect? ZoomFrame { get; set; }
    public List<Annotation> Annotations { get; set; } = [];
}

/// <summary>The mark on the clicked place. Every shape keeps its own place, so changing the shape loses nothing.</summary>
/// <param name="Area">The element inside the frame, without the space around it.</param>
/// <param name="Centre">The middle of the ring or the number.</param>
/// <param name="Radius">The outside of the ring in image pixels. The number is smaller in proportion.</param>
/// <param name="Space">The room between the element and the outside of the frame, in pixels at 100% scaling.</param>
public sealed record ClickMarker(
    MarkerShape Shape, PixelRect Area, PixelPoint Centre, int Radius, int Space = ClickMarker.StandardSpace, bool IsVisible = true)
{
    public const int StandardSpace = 8;
}

public enum MarkerShape
{
    Frame,
    Ring,
    Number,
}

public enum ClickButton
{
    Left,
    Right,
    Middle,
}

public enum ElementKind
{
    Other,
    Button,
    Link,
    Field,
    CheckBox,
    RadioButton,
    ComboBox,
    MenuItem,
    Tab,
    ListItem,
}

public readonly record struct PixelPoint(int X, int Y);

public readonly record struct PixelSize(int Width, int Height);

public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Contains(PixelPoint point) => point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;

    public PixelRect Union(PixelRect other) => FromEdges(
        Math.Min(X, other.X), Math.Min(Y, other.Y), Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));

    /// <summary>Returns an area without size when the two do not overlap.</summary>
    public PixelRect Intersect(PixelRect other)
    {
        var left = Math.Max(X, other.X);
        var top = Math.Max(Y, other.Y);
        return FromEdges(left, top, Math.Max(left, Math.Min(Right, other.Right)), Math.Max(top, Math.Min(Bottom, other.Bottom)));
    }

    public static PixelRect FromEdges(int left, int top, int right, int bottom) => new(left, top, right - left, bottom - top);

    /// <summary>Makes the area larger on every side, or smaller with a negative number.</summary>
    public PixelRect Inflate(int space) => new(X - space, Y - space, Width + 2 * space, Height + 2 * space);

    /// <summary>Converts a position on the virtual desktop, which may be negative, to a position inside this area.</summary>
    public PixelPoint ToRelative(PixelPoint desktopPoint) => new(
        Math.Clamp(desktopPoint.X - X, 0, Width - 1),
        Math.Clamp(desktopPoint.Y - Y, 0, Height - 1));
}
