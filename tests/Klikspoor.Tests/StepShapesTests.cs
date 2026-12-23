using Klikspoor.Core.Editing;
using Klikspoor.Core.Model;

namespace Klikspoor.Tests;

public class StepShapesTests
{
    private static readonly PixelSize Image = new(1000, 500);
    private static readonly ShapeId First = new(ShapeKind.Annotation);
    private static readonly ShapeId Marker = new(ShapeKind.Marker);

    [Fact]
    public void AKnownElementGetsAFrameAroundIt()
    {
        var step = new Step { ClickPosition = new PixelPoint(110, 105), ElementArea = new PixelRect(100, 100, 80, 20), Scale = 1.5 };

        Assert.Equal(MarkerShape.Frame, StepShapes.GetMarker(step, Image)!.Shape);
        Assert.Equal(new PixelRect(88, 88, 104, 44), StepShapes.Get(step, Marker, Image)!.Value.Bounds);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, 0, 900, 100)]
    [InlineData(0, 0, 100, 300)]
    [InlineData(700, 400, 80, 20)]
    public void WithoutAUsefulElementARingMarksTheClick(int x, int y, int width, int height)
    {
        var step = new Step { ClickPosition = new PixelPoint(50, 90), ElementArea = width == 0 ? null : new PixelRect(x, y, width, height), Scale = 2 };

        var marker = StepShapes.GetMarker(step, Image)!;

        Assert.Equal((MarkerShape.Ring, new PixelPoint(50, 90), 56), (marker.Shape, marker.Centre, marker.Radius));
    }

    [Fact]
    public void ChangingTheShapeAndBackLosesNothing()
    {
        var step = new Step { ClickPosition = new PixelPoint(110, 105), ElementArea = new PixelRect(100, 100, 80, 20) };
        var marker = StepShapes.GetMarker(step, Image)!;
        step.Marker = marker with { Shape = MarkerShape.Number };
        Assert.Equal(new PixelRect(90, 85, 40, 40), StepShapes.Get(step, Marker, Image)!.Value.Bounds);

        var number = StepShapes.Get(step, Marker, Image)!.Value;
        StepShapes.Set(step, Marker, StepShapes.Move(step, Marker, number, 30, 10, Image), Image);

        Assert.Equal(marker.Radius, step.Marker!.Radius);
        Assert.Equal(new PixelPoint(140, 115), step.Marker.Centre);
        Assert.Equal(new PixelRect(130, 110, 80, 20), step.Marker.Area);
        Assert.Equal(new PixelPoint(110, 105), step.ClickPosition);
    }

    [Fact]
    public void TheSpaceChangesTheFrameAndNotTheElement()
    {
        var step = new Step { ClickPosition = new PixelPoint(110, 105), ElementArea = new PixelRect(100, 100, 80, 20) };
        step.Marker = StepShapes.GetMarker(step, Image)! with { Space = 20 };

        Assert.Equal(new PixelRect(80, 80, 120, 60), StepShapes.Get(step, Marker, Image)!.Value.Bounds);
        Assert.Equal(new PixelRect(100, 100, 80, 20), step.Marker.Area);
    }

    [Fact]
    public void AFrameNeverGetsSmallerThanItsSpace()
    {
        var step = new Step { ClickPosition = new PixelPoint(110, 105), ElementArea = new PixelRect(100, 100, 80, 20) };
        var shape = StepShapes.Get(step, Marker, Image)!.Value;

        StepShapes.Set(step, Marker, StepShapes.Resize(step, Marker, shape, 2, new PixelPoint(0, 0), Image), Image);

        Assert.Equal((12, 12), (step.Marker!.Area.Width, step.Marker.Area.Height));
    }

    [Fact]
    public void AMovedShapeStaysInsideTheImage()
    {
        var step = With(AnnotationType.Frame, 900, 10, 50, 40);
        var shape = StepShapes.Get(step, First, Image)!.Value;

        Assert.Equal(new PixelPoint(950, 0), StepShapes.Move(step, First, shape, 300, -300, Image).Position);
    }

    [Fact]
    public void AnArrowThatPointsBackMovesAndResizes()
    {
        var step = With(AnnotationType.Arrow, 100, 100, -60, -40);
        var shape = StepShapes.Get(step, First, Image)!.Value;

        Assert.Equal(new PixelPoint(60, 40), StepShapes.Move(step, First, shape, -500, -500, Image).Position);
        Assert.Equal(new Shape(new PixelPoint(200, 90), new PixelSize(-160, -30)),
            StepShapes.Resize(step, First, shape, 0, new PixelPoint(200, 90), Image));
    }

    [Theory]
    [InlineData(0, 50, 60, 50, 60, 200, 200)]
    [InlineData(1, 400, 0, 100, 0, 400, 200)]
    [InlineData(2, 5000, 5000, 100, 100, 1000, 500)]
    [InlineData(2, 0, 0, 100, 100, 112, 112)]
    [InlineData(3, 50, 300, 50, 100, 200, 300)]
    public void AnAreaResizesFromEveryCorner(int handle, int x, int y, int left, int top, int right, int bottom)
    {
        var step = With(AnnotationType.Blur, 100, 100, 100, 100);
        var shape = StepShapes.Get(step, First, Image)!.Value;

        Assert.Equal(PixelRect.FromEdges(left, top, right, bottom),
            StepShapes.Resize(step, First, shape, handle, new PixelPoint(x, y), Image).Bounds);
    }

    [Fact]
    public void FindsTheTopmostShapeAndLooksThroughAFrame()
    {
        var step = With(AnnotationType.Frame, 100, 100, 300, 300);
        step.ClickPosition = new PixelPoint(250, 250);

        Assert.Equal(Marker, StepShapes.HitTest(step, new PixelPoint(250, 250), 4, Image));
        Assert.Equal(First, StepShapes.HitTest(step, new PixelPoint(102, 200), 4, Image));
        Assert.Equal(First, StepShapes.HitTest(step, new PixelPoint(120, 380), 4, Image));
        Assert.Null(StepShapes.HitTest(step, new PixelPoint(500, 450), 4, Image));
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
