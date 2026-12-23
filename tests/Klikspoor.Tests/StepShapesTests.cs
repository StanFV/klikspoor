using Klikspoor.Core.Editing;
using Klikspoor.Core.Model;

namespace Klikspoor.Tests;

public class StepShapesTests
{
    private static readonly PixelSize Image = new(1000, 500);
    private static readonly ShapeId First = new(ShapeKind.Annotation);
    private static readonly ShapeId Marker = new(ShapeKind.Marker);

    [Fact]
    public void AMovedShapeStaysInsideTheImage()
    {
        var step = With(AnnotationType.Frame, 900, 10, 50, 40);
        var shape = StepShapes.Get(step, First, Image.Width)!.Value;

        Assert.Equal(new PixelPoint(950, 0), StepShapes.Move(step, First, shape, 300, -300, Image).Position);
    }

    [Fact]
    public void AnArrowThatPointsBackMovesAndResizes()
    {
        var step = With(AnnotationType.Arrow, 100, 100, -60, -40);
        var shape = StepShapes.Get(step, First, Image.Width)!.Value;

        Assert.Equal(new PixelPoint(60, 40), StepShapes.Move(step, First, shape, -500, -500, Image).Position);
        Assert.Equal(new Shape(new PixelPoint(200, 90), new PixelSize(-160, -30)),
            StepShapes.Resize(step, First, shape, 0, new PixelPoint(200, 90), Image));
    }

    [Theory]
    [InlineData(0, 50, 60, 50, 60, 200, 200)]
    [InlineData(3, 400, 0, 100, 100, 400, 200)]
    [InlineData(4, 5000, 5000, 100, 100, 1000, 500)]
    [InlineData(4, 0, 0, 100, 100, 112, 112)]
    public void AnAreaResizesFromEveryHandle(int handle, int x, int y, int left, int top, int right, int bottom)
    {
        var step = With(AnnotationType.Blur, 100, 100, 100, 100);
        var shape = StepShapes.Get(step, First, Image.Width)!.Value;

        Assert.Equal(PixelRect.FromEdges(left, top, right, bottom),
            StepShapes.Resize(step, First, shape, handle, new PixelPoint(x, y), Image).Bounds);
    }

    [Fact]
    public void MovingTheMarkerKeepsTheRecordedClick()
    {
        var step = new Step { ClickPosition = new PixelPoint(300, 200) };
        var shape = StepShapes.Get(step, Marker, Image.Width)!.Value;

        StepShapes.Set(step, Marker, StepShapes.Move(step, Marker, shape, -500, 10, Image), Image.Width);

        Assert.Equal(new PixelPoint(0, 210), step.Marker!.Position);
        Assert.Equal(new PixelPoint(300, 200), step.ClickPosition);
    }

    [Fact]
    public void FindsTheTopmostShapeAndLooksThroughAFrame()
    {
        var step = With(AnnotationType.Frame, 100, 100, 300, 300);
        step.ClickPosition = new PixelPoint(250, 250);

        Assert.Equal(Marker, StepShapes.HitTest(step, new PixelPoint(250, 250), 4, Image.Width));
        Assert.Equal(First, StepShapes.HitTest(step, new PixelPoint(102, 200), 4, Image.Width));
        Assert.Equal(First, StepShapes.HitTest(step, new PixelPoint(120, 380), 4, Image.Width));
        Assert.Null(StepShapes.HitTest(step, new PixelPoint(500, 450), 4, Image.Width));
    }

    [Theory]
    [InlineData(500, 250, 275, 138)]
    [InlineData(0, 499, 0, 275)]
    [InlineData(999, 0, 550, 0)]
    public void ZoomOnClickStaysInsideTheImage(int x, int y, int left, int top) =>
        Assert.Equal(new PixelRect(left, top, 450, 225), StepShapes.CreateZoomAround(new PixelPoint(x, y), Image));

    private static Step With(AnnotationType type, int x, int y, int width, int height) => new()
    {
        Annotations = { new Annotation { Type = type, Position = new PixelPoint(x, y), Size = new PixelSize(width, height) } },
    };
}

public class MarkerShapeTests
{
    private static readonly PixelSize Image = new(960, 600);
    private static readonly ShapeId Marker = new(ShapeKind.Marker);

    [Fact]
    public void APillFitsAroundTheClickedElementAndTheCircleReturnsToTheClick()
    {
        var step = new Step { ClickPosition = new PixelPoint(110, 105), ElementArea = new PixelRect(100, 100, 80, 20) };

        StepShapes.SetMarkerShape(step, MarkerShape.Pill, Image);
        Assert.Equal(new PixelRect(96, 96, 88, 28), StepShapes.Get(step, Marker, Image.Width)!.Value.Bounds);
        StepShapes.SetMarkerShape(step, MarkerShape.Rectangle, Image);
        Assert.Equal(new PixelRect(96, 96, 88, 28), StepShapes.Get(step, Marker, Image.Width)!.Value.Bounds);
        StepShapes.SetMarkerShape(step, MarkerShape.Circle, Image);
        Assert.Equal(new PixelPoint(110, 105), step.Marker!.Position);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(900)]
    public void WithoutAUsefulElementThePillStaysOnTheClick(int? elementWidth)
    {
        var step = new Step
        {
            ClickPosition = new PixelPoint(400, 300),
            ElementArea = elementWidth is { } width ? new PixelRect(0, 0, width, 500) : null,
        };

        StepShapes.SetMarkerShape(step, MarkerShape.Pill, Image);

        Assert.Equal(new PixelPoint(400, 300), step.Marker!.Position);
        Assert.Equal(new PixelSize(140, 56), step.Marker.Size);
    }

    [Fact]
    public void APillHasASeparateWidthAndHeight()
    {
        var step = new Step { ClickPosition = new PixelPoint(400, 300) };
        StepShapes.SetMarkerShape(step, MarkerShape.Pill, Image);
        var shape = StepShapes.Get(step, Marker, Image.Width)!.Value;

        StepShapes.Set(step, Marker, StepShapes.Resize(step, Marker, shape, 3, new PixelPoint(550, 0), Image), Image.Width);

        Assert.Equal(PixelRect.FromEdges(330, 272, 550, 328), StepShapes.Get(step, Marker, Image.Width)!.Value.Bounds);
        Assert.Equal(8, StepShapes.GetHandles(step, Marker, shape).Count);
    }
}
