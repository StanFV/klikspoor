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
}

/// <summary>Finds, moves and resizes everything that can be selected on a step. All values are image pixels.</summary>
public static class StepShapes
{
    public const int MinimumSize = 12;
    private const int MinimumZoom = 80;
    private const double ZoomPart = 0.45;

    public static ClickMarker? GetMarker(Step step, int imageWidth) => step.Marker
        ?? (step.ClickPosition is { } click ? new ClickMarker(click, GetStandardRadius(imageWidth)) : null);

    public static int GetStandardRadius(int imageWidth) => Math.Clamp(imageWidth / 60, 20, 64);

    public static PixelRect GetTextBounds(Annotation text) => new(
        text.Position.X, text.Position.Y, text.Size.Width, text.Size.Height * CountLines(text));

    /// <summary>Returns null when the shape does not exist or is not visible.</summary>
    public static Shape? Get(Step step, ShapeId id, int imageWidth)
    {
        switch (id.Kind)
        {
            case ShapeKind.Annotation when id.Index >= 0 && id.Index < step.Annotations.Count:
                var annotation = step.Annotations[id.Index];
                return new Shape(annotation.Position, annotation.Size);
            case ShapeKind.Marker when GetMarker(step, imageWidth) is { IsVisible: true } marker:
                var size = GetMarkerSize(marker);
                return new Shape(new PixelPoint(marker.Position.X - size.Width / 2, marker.Position.Y - size.Height / 2), size);
            case ShapeKind.Zoom when step.ZoomFrame is { } zoom:
                return new Shape(new PixelPoint(zoom.X, zoom.Y), new PixelSize(zoom.Width, zoom.Height));
            default:
                return null;
        }
    }

    public static void Set(Step step, ShapeId id, Shape shape, int imageWidth)
    {
        switch (id.Kind)
        {
            case ShapeKind.Annotation:
                step.Annotations[id.Index].Position = shape.Position;
                step.Annotations[id.Index].Size = shape.Size;
                break;
            case ShapeKind.Marker:
                var marker = GetMarker(step, imageWidth)! with
                {
                    Position = new PixelPoint(shape.Position.X + shape.Size.Width / 2, shape.Position.Y + shape.Size.Height / 2),
                };
                step.Marker = marker.Shape == MarkerShape.Circle
                    ? marker with { Radius = shape.Size.Width / 2 }
                    : marker with { Size = shape.Size };
                break;
            case ShapeKind.Zoom:
                step.ZoomFrame = shape.Bounds;
                break;
        }
    }

    /// <summary>The visible area, which for text can be more than one line high.</summary>
    public static PixelRect GetBounds(Step step, ShapeId id, Shape shape) =>
        IsText(step, id) ? new PixelRect(shape.Position.X, shape.Position.Y, shape.Size.Width, shape.Size.Height * CountLines(step.Annotations[id.Index])) : shape.Bounds;

    public static Shape Move(Step step, ShapeId id, Shape shape, int dx, int dy, PixelSize image)
    {
        var bounds = GetBounds(step, id, shape);
        if (id.Kind == ShapeKind.Marker)
        {
            // The centre has to stay in the image, but the circle may cross the edge.
            bounds = new PixelRect(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2, 1, 1);
        }

        dx = Math.Clamp(dx, Math.Min(0, -bounds.X), Math.Max(0, image.Width - bounds.Right));
        dy = Math.Clamp(dy, Math.Min(0, -bounds.Y), Math.Max(0, image.Height - bounds.Bottom));
        return shape with { Position = new PixelPoint(shape.Position.X + dx, shape.Position.Y + dy) };
    }

    /// <summary>
    /// The points to drag. Areas have eight, clockwise from the top left corner. An arrow has its start and tip.
    /// The other shapes have one at the bottom right.
    /// </summary>
    public static IReadOnlyList<PixelPoint> GetHandles(Step step, ShapeId id, Shape shape)
    {
        var b = GetBounds(step, id, shape);
        if (IsArrow(step, id))
        {
            return [shape.Position, shape.End];
        }

        if (!IsArea(step, id))
        {
            return [new PixelPoint(b.Right, b.Bottom)];
        }

        int middleX = b.X + b.Width / 2, middleY = b.Y + b.Height / 2;
        return
        [
            new(b.X, b.Y), new(middleX, b.Y), new(b.Right, b.Y), new(b.Right, middleY),
            new(b.Right, b.Bottom), new(middleX, b.Bottom), new(b.X, b.Bottom), new(b.X, middleY),
        ];
    }

    public static Shape Resize(Step step, ShapeId id, Shape shape, int handle, PixelPoint point, PixelSize image)
    {
        point = new PixelPoint(Math.Clamp(point.X, 0, image.Width), Math.Clamp(point.Y, 0, image.Height));
        if (IsArrow(step, id))
        {
            return handle == 0
                ? Shape.FromEdges(point.X, point.Y, shape.End.X, shape.End.Y)
                : Shape.FromEdges(shape.Position.X, shape.Position.Y, point.X, point.Y);
        }

        if (IsCircle(step, id))
        {
            int centreX = shape.Position.X + shape.Size.Width / 2, centreY = shape.Position.Y + shape.Size.Height / 2;
            var radius = Math.Clamp(Math.Max(Math.Abs(point.X - centreX), Math.Abs(point.Y - centreY)), MinimumSize, image.Width / 4);
            return new Shape(new PixelPoint(centreX - radius, centreY - radius), new PixelSize(radius * 2, radius * 2));
        }

        if (IsText(step, id))
        {
            // The width follows from the text.
            var line = (point.Y - shape.Position.Y) / CountLines(step.Annotations[id.Index]);
            return shape with { Size = shape.Size with { Height = Math.Clamp(line, MinimumSize, image.Height / 4) } };
        }

        if (!IsArea(step, id))
        {
            var size = Math.Clamp(Math.Max(point.X - shape.Position.X, point.Y - shape.Position.Y), MinimumSize, image.Width / 4);
            return shape with { Size = new PixelSize(size, size) };
        }

        var minimum = id.Kind == ShapeKind.Zoom ? MinimumZoom : MinimumSize;
        var b = shape.Bounds;
        int left = b.X, top = b.Y, right = b.Right, bottom = b.Bottom;
        if (handle is 0 or 6 or 7)
        {
            left = Math.Max(0, Math.Min(point.X, right - minimum));
        }

        if (handle is 2 or 3 or 4)
        {
            right = Math.Min(image.Width, Math.Max(point.X, left + minimum));
        }

        if (handle is 0 or 1 or 2)
        {
            top = Math.Max(0, Math.Min(point.Y, bottom - minimum));
        }

        if (handle is 4 or 5 or 6)
        {
            bottom = Math.Min(image.Height, Math.Max(point.Y, top + minimum));
        }

        return Shape.FromEdges(left, top, right, bottom);
    }

    /// <summary>Finds the topmost shape. The edge of a frame goes before what lies inside it.</summary>
    public static ShapeId? HitTest(Step step, PixelPoint point, double tolerance, int imageWidth)
    {
        var ids = Enumerable.Range(0, step.Annotations.Count).Reverse().Select(i => new ShapeId(ShapeKind.Annotation, i))
            .Append(new ShapeId(ShapeKind.Marker)).Append(new ShapeId(ShapeKind.Zoom)).ToList();
        foreach (var id in ids)
        {
            if (Get(step, id, imageWidth) is not { } shape)
            {
                continue;
            }

            var isHit = IsArrow(step, id)
                ? DistanceToLine(point, shape) <= tolerance
                : IsNear(GetBounds(step, id, shape), point, tolerance) && (!IsHollow(step, id) || IsNearEdge(shape.Bounds, point, tolerance));
            if (isHit)
            {
                return id;
            }
        }

        return ids.Cast<ShapeId?>().FirstOrDefault(id => id!.Value.Kind == ShapeKind.Annotation && IsHollow(step, id.Value)
            && Get(step, id.Value, imageWidth)!.Value.Bounds.Contains(point));
    }

    public static PixelSize GetMarkerSize(ClickMarker marker) =>
        marker.Shape == MarkerShape.Circle ? new PixelSize(marker.Radius * 2, marker.Radius * 2) : marker.Size;

    /// <summary>Puts a pill or rectangle around the clicked element when its place is known.</summary>
    public static void SetMarkerShape(Step step, MarkerShape shape, PixelSize image)
    {
        if (GetMarker(step, image.Width) is not { } marker || marker.Shape == shape)
        {
            return;
        }

        var around = GetAreaAroundElement(step, image);
        var centre = around is { } a ? new PixelPoint(a.X + a.Width / 2, a.Y + a.Height / 2) : (PixelPoint?)null;
        if (shape == MarkerShape.Circle)
        {
            // Back to the click itself, unless the user has moved the marker.
            var position = marker.Position == centre && step.ClickPosition is { } click ? click : marker.Position;
            step.Marker = marker with { Shape = shape, Position = position };
        }
        else if (marker.Shape != MarkerShape.Circle)
        {
            step.Marker = marker with { Shape = shape };
        }
        else if (around is { } area && marker.Position == step.ClickPosition)
        {
            step.Marker = marker with { Shape = shape, Position = centre!.Value, Size = new PixelSize(area.Width, area.Height) };
        }
        else
        {
            var size = marker.Size.Width > 0 ? marker.Size : new PixelSize(marker.Radius * 5, marker.Radius * 2);
            step.Marker = marker with { Shape = shape, Size = size };
        }
    }

    /// <summary>Returns null for an element that is unknown or so large that a line around it says nothing.</summary>
    private static PixelRect? GetAreaAroundElement(Step step, PixelSize image)
    {
        if (step.ElementArea is not { } element || step.ClickPosition is not { } click || !element.Contains(click)
            || element.Width > image.Width * 0.6 || element.Height > image.Height * 0.4)
        {
            return null;
        }

        var space = Math.Max(4, image.Width / 240);
        return PixelRect.FromEdges(element.X - space, element.Y - space, element.Right + space, element.Bottom + space)
            .Intersect(new PixelRect(0, 0, image.Width, image.Height));
    }

    /// <summary>A frame around the click with the shape of the image, kept inside the image.</summary>
    public static PixelRect CreateZoomAround(PixelPoint centre, PixelSize image)
    {
        var width = Math.Min(image.Width, Math.Max(MinimumZoom, (int)(image.Width * ZoomPart)));
        var height = Math.Min(image.Height, Math.Max(MinimumZoom, (int)(image.Height * ZoomPart)));
        return new PixelRect(
            Math.Clamp(centre.X - width / 2, 0, image.Width - width), Math.Clamp(centre.Y - height / 2, 0, image.Height - height), width, height);
    }

    private static int CountLines(Annotation text) => text.Text.Count(c => c == '\n') + 1;

    private static bool IsArrow(Step step, ShapeId id) => IsType(step, id, AnnotationType.Arrow);

    private static bool IsText(Step step, ShapeId id) => IsType(step, id, AnnotationType.Text);

    private static bool IsHollow(Step step, ShapeId id) => id.Kind == ShapeKind.Zoom || IsType(step, id, AnnotationType.Frame);

    private static bool IsArea(Step step, ShapeId id) => IsHollow(step, id) || IsType(step, id, AnnotationType.Blur)
        || (id.Kind == ShapeKind.Marker && !IsCircle(step, id));

    private static bool IsCircle(Step step, ShapeId id) =>
        id.Kind == ShapeKind.Marker && step.Marker?.Shape is (null or MarkerShape.Circle);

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
