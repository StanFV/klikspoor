using Klikspoor.Core.Model;

namespace Klikspoor.Core.Editing;

public enum ShapeKind
{
    Annotation,
    Marker,
    Zoom,
}

/// <summary>Points to something on a step. An index instead of a reference, so it survives undo.</summary>
public readonly record struct ShapeId(ShapeKind Kind, int Index = 0);

/// <summary>The place of a shape. The size of an arrow may be negative.</summary>
public readonly record struct Shape(PixelPoint Position, PixelSize Size)
{
    public PixelPoint End => new(Position.X + Size.Width, Position.Y + Size.Height);

    public PixelRect Bounds => PixelRect.FromEdges(
        Math.Min(Position.X, End.X), Math.Min(Position.Y, End.Y), Math.Max(Position.X, End.X), Math.Max(Position.Y, End.Y));

    public static Shape FromEdges(int left, int top, int right, int bottom) =>
        new(new PixelPoint(left, top), new PixelSize(right - left, bottom - top));

    public static Shape FromArea(PixelRect area) => new(new PixelPoint(area.X, area.Y), new PixelSize(area.Width, area.Height));
}

/// <summary>Finds, moves and resizes everything that can be selected on a step. All values are image pixels.</summary>
public static class StepShapes
{
    public const int MinimumSize = 12;
    private const int RingRadius = 28;
    private const double NumberPart = 20 / 28.0;
    private const int MinimumZoom = 80;
    private const double ZoomPart = 0.45;

    public static ClickMarker? GetMarker(Step step, PixelSize image)
    {
        if (step.Marker is not null)
        {
            return step.Marker;
        }

        return step.ClickPosition is { } click
            ? CreateMarker(step, click, IsUsefulElement(step, image) ? step.ElementArea : null)
            : null;
    }

    public static ClickMarker CreateMarker(Step step, PixelPoint click, PixelRect? element)
    {
        // Without a known element, the frame still gets a sensible size when the user chooses it.
        int width = Scaled(step, 120), height = Scaled(step, 36);
        return new ClickMarker(
            element is null ? MarkerShape.Ring : MarkerShape.Frame,
            element ?? new PixelRect(click.X - width / 2, click.Y - height / 2, width, height),
            click, Scaled(step, RingRadius));
    }

    /// <summary>The outside of the marker, without its white border.</summary>
    public static PixelRect GetMarkerBounds(Step step, ClickMarker marker)
    {
        if (marker.Shape == MarkerShape.Frame)
        {
            return marker.Area.Inflate(Scaled(step, marker.Space));
        }

        var radius = marker.Shape == MarkerShape.Number ? (int)Math.Round(marker.Radius * NumberPart) : marker.Radius;
        return new PixelRect(marker.Centre.X - radius, marker.Centre.Y - radius, radius * 2, radius * 2);
    }

    public static PixelRect GetTextBounds(Annotation text) => new(
        text.Position.X, text.Position.Y, text.Size.Width, text.Size.Height * CountLines(text));

    /// <summary>Returns null when the shape does not exist or is not visible.</summary>
    public static Shape? Get(Step step, ShapeId id, PixelSize image) => id.Kind switch
    {
        ShapeKind.Annotation when id.Index >= 0 && id.Index < step.Annotations.Count =>
            new Shape(step.Annotations[id.Index].Position, step.Annotations[id.Index].Size),
        ShapeKind.Marker when GetMarker(step, image) is { IsVisible: true } marker => Shape.FromArea(GetMarkerBounds(step, marker)),
        ShapeKind.Zoom when step.ZoomFrame is { } zoom => Shape.FromArea(zoom),
        _ => null,
    };

    public static void Set(Step step, ShapeId id, Shape shape, PixelSize image)
    {
        switch (id.Kind)
        {
            case ShapeKind.Annotation:
                step.Annotations[id.Index].Position = shape.Position;
                step.Annotations[id.Index].Size = shape.Size;
                break;
            case ShapeKind.Marker:
                step.Marker = Place(step, GetMarker(step, image)!, shape.Bounds);
                break;
            case ShapeKind.Zoom:
                step.ZoomFrame = shape.Bounds;
                break;
        }
    }

    /// <summary>The visible area, which for text can be more than one line high.</summary>
    public static PixelRect GetBounds(Step step, ShapeId id, Shape shape) => IsType(step, id, AnnotationType.Text)
        ? new PixelRect(shape.Position.X, shape.Position.Y, shape.Size.Width, shape.Size.Height * CountLines(step.Annotations[id.Index]))
        : shape.Bounds;

    public static Shape Move(Step step, ShapeId id, Shape shape, int dx, int dy, PixelSize image)
    {
        var bounds = GetBounds(step, id, shape);
        if (id.Kind == ShapeKind.Marker)
        {
            // The centre has to stay in the image, but the mark may cross the edge.
            bounds = new PixelRect(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2, 1, 1);
        }

        dx = Math.Clamp(dx, Math.Min(0, -bounds.X), Math.Max(0, image.Width - bounds.Right));
        dy = Math.Clamp(dy, Math.Min(0, -bounds.Y), Math.Max(0, image.Height - bounds.Bottom));
        return shape with { Position = new PixelPoint(shape.Position.X + dx, shape.Position.Y + dy) };
    }

    /// <summary>
    /// The points to drag. Areas have their four corners, clockwise from the top left. An arrow has its start and tip.
    /// The other shapes have one at the bottom right.
    /// </summary>
    public static IReadOnlyList<PixelPoint> GetHandles(Step step, ShapeId id, Shape shape, PixelSize image)
    {
        var b = GetBounds(step, id, shape);
        return IsType(step, id, AnnotationType.Arrow) ? [shape.Position, shape.End]
            : IsArea(step, id, image) ? [new(b.X, b.Y), new(b.Right, b.Y), new(b.Right, b.Bottom), new(b.X, b.Bottom)]
            : [new(b.Right, b.Bottom)];
    }

    public static Shape Resize(Step step, ShapeId id, Shape shape, int handle, PixelPoint point, PixelSize image)
    {
        point = new PixelPoint(Math.Clamp(point.X, 0, image.Width), Math.Clamp(point.Y, 0, image.Height));
        if (IsType(step, id, AnnotationType.Arrow))
        {
            return handle == 0
                ? Shape.FromEdges(point.X, point.Y, shape.End.X, shape.End.Y)
                : Shape.FromEdges(shape.Position.X, shape.Position.Y, point.X, point.Y);
        }

        if (IsType(step, id, AnnotationType.Text))
        {
            // The width follows from the text.
            var line = (point.Y - shape.Position.Y) / CountLines(step.Annotations[id.Index]);
            return shape with { Size = shape.Size with { Height = Math.Clamp(line, MinimumSize, image.Height / 4) } };
        }

        if (!IsArea(step, id, image))
        {
            if (id.Kind == ShapeKind.Marker)
            {
                int x = shape.Position.X + shape.Size.Width / 2, y = shape.Position.Y + shape.Size.Height / 2;
                var radius = Math.Clamp(Math.Max(Math.Abs(point.X - x), Math.Abs(point.Y - y)), MinimumSize, image.Width / 4);
                return new Shape(new PixelPoint(x - radius, y - radius), new PixelSize(radius * 2, radius * 2));
            }

            var size = Math.Clamp(Math.Max(point.X - shape.Position.X, point.Y - shape.Position.Y), MinimumSize, image.Width / 4);
            return shape with { Size = new PixelSize(size, size) };
        }

        var minimum = id.Kind switch
        {
            ShapeKind.Zoom => MinimumZoom,
            // Leaves something of the element when the space around it is large.
            ShapeKind.Marker => 2 * Scaled(step, GetMarker(step, image)!.Space) + MinimumSize,
            _ => MinimumSize,
        };
        var b = shape.Bounds;
        int left = b.X, top = b.Y, right = b.Right, bottom = b.Bottom;
        if (handle is 0 or 3)
        {
            left = Math.Min(point.X, right - minimum);
        }
        else
        {
            right = Math.Max(point.X, left + minimum);
        }

        if (handle is 0 or 1)
        {
            top = Math.Min(point.Y, bottom - minimum);
        }
        else
        {
            bottom = Math.Max(point.Y, top + minimum);
        }

        return id.Kind == ShapeKind.Marker
            ? Shape.FromEdges(left, top, right, bottom)
            : Shape.FromEdges(Math.Max(0, left), Math.Max(0, top), Math.Min(image.Width, right), Math.Min(image.Height, bottom));
    }

    /// <summary>Finds the topmost shape. The edge of a frame goes before what lies inside it.</summary>
    public static ShapeId? HitTest(Step step, PixelPoint point, double tolerance, PixelSize image)
    {
        var ids = Enumerable.Range(0, step.Annotations.Count).Reverse().Select(i => new ShapeId(ShapeKind.Annotation, i))
            .Append(new ShapeId(ShapeKind.Marker)).Append(new ShapeId(ShapeKind.Zoom)).ToList();
        foreach (var id in ids)
        {
            if (Get(step, id, image) is not { } shape)
            {
                continue;
            }

            var isHit = IsType(step, id, AnnotationType.Arrow)
                ? DistanceToLine(point, shape) <= tolerance
                : IsNear(GetBounds(step, id, shape), point, tolerance) && (!IsHollow(step, id) || IsNearEdge(shape.Bounds, point, tolerance));
            if (isHit)
            {
                return id;
            }
        }

        return ids.Cast<ShapeId?>().FirstOrDefault(id => id!.Value.Kind == ShapeKind.Annotation && IsHollow(step, id.Value)
            && Get(step, id.Value, image)!.Value.Bounds.Contains(point));
    }

    /// <summary>A frame around the click with the shape of the image, kept inside the image.</summary>
    public static PixelRect CreateZoomAround(PixelPoint centre, PixelSize image)
    {
        var width = Math.Min(image.Width, Math.Max(MinimumZoom, (int)(image.Width * ZoomPart)));
        var height = Math.Min(image.Height, Math.Max(MinimumZoom, (int)(image.Height * ZoomPart)));
        return new PixelRect(
            Math.Clamp(centre.X - width / 2, 0, image.Width - width), Math.Clamp(centre.Y - height / 2, 0, image.Height - height), width, height);
    }

    internal static int Scaled(Step step, double pixels) => (int)Math.Round(pixels * step.Scale);

    /// <summary>A frame around something very large says nothing about where to click.</summary>
    private static bool IsUsefulElement(Step step, PixelSize image) =>
        step.ElementArea is { } element && step.ClickPosition is { } click && element.Contains(click)
        && element.Width <= image.Width * 0.6 && element.Height <= image.Height * 0.4;

    private static ClickMarker Place(Step step, ClickMarker marker, PixelRect bounds)
    {
        var before = GetMarkerBounds(step, marker);
        var centre = new PixelPoint(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        int dx = centre.X - before.X - before.Width / 2, dy = centre.Y - before.Y - before.Height / 2;
        return marker.Shape switch
        {
            // The other shapes move along, so they stay on the same place.
            MarkerShape.Frame => marker with
            {
                Area = bounds.Inflate(-Scaled(step, marker.Space)),
                Centre = new PixelPoint(marker.Centre.X + dx, marker.Centre.Y + dy),
            },
            _ => marker with
            {
                Centre = centre,
                Radius = bounds.Width == before.Width ? marker.Radius
                    : marker.Shape == MarkerShape.Number ? (int)Math.Round(bounds.Width / 2 / NumberPart) : bounds.Width / 2,
                Area = marker.Area with { X = marker.Area.X + dx, Y = marker.Area.Y + dy },
            },
        };
    }

    private static int CountLines(Annotation text) => text.Text.Count(c => c == '\n') + 1;

    private static bool IsHollow(Step step, ShapeId id) => id.Kind == ShapeKind.Zoom || IsType(step, id, AnnotationType.Frame);

    private static bool IsArea(Step step, ShapeId id, PixelSize image) => IsHollow(step, id) || IsType(step, id, AnnotationType.Blur)
        || (id.Kind == ShapeKind.Marker && GetMarker(step, image)?.Shape == MarkerShape.Frame);

    private static bool IsType(Step step, ShapeId id, AnnotationType type) =>
        id.Kind == ShapeKind.Annotation && step.Annotations[id.Index].Type == type;

    private static bool IsNear(PixelRect area, PixelPoint p, double tolerance) =>
        p.X >= area.X - tolerance && p.X <= area.Right + tolerance && p.Y >= area.Y - tolerance && p.Y <= area.Bottom + tolerance;

    private static bool IsNearEdge(PixelRect area, PixelPoint p, double tolerance) => Math.Min(
        Math.Min(Math.Abs(p.X - area.X), Math.Abs(p.X - area.Right)), Math.Min(Math.Abs(p.Y - area.Y), Math.Abs(p.Y - area.Bottom))) <= tolerance;

    private static double DistanceToLine(PixelPoint p, Shape line)
    {
        double dx = line.Size.Width, dy = line.Size.Height;
        var length = dx * dx + dy * dy;
        var part = length == 0 ? 0 : Math.Clamp(((p.X - line.Position.X) * dx + (p.Y - line.Position.Y) * dy) / length, 0, 1);
        return Math.Sqrt(Math.Pow(p.X - line.Position.X - part * dx, 2) + Math.Pow(p.Y - line.Position.Y - part * dy, 2));
    }
}
