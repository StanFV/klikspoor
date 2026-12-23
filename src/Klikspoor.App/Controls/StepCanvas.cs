using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Klikspoor.App.ViewModels;
using Klikspoor.Core.Editing;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;

namespace Klikspoor.App.Controls;

/// <summary>Shows the step with the shared renderer and lets the user select, move and resize the marks.</summary>
public sealed class StepCanvas : FrameworkElement
{
    private const double HandleSize = 12;
    private const double HandleLine = 3;
    private const double HintHeight = 44;
    private const double HitTolerance = 6;
    private const double DragStart = 3;
    private const double Edge = 10;

    // Separate layers, so the large image is not drawn again during a drag.
    private readonly DrawingVisual imageLayer = new();
    private readonly DrawingVisual blurLayer = new();
    private readonly DrawingVisual markLayer = new();
    private readonly DrawingVisual selectionLayer = new();
    private EditorViewModel? editor;
    private Drag? drag;
    private double scale = 1;
    private Vector offset;

    public StepCanvas()
    {
        Focusable = true;
        FocusVisualStyle = null;
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(imageLayer, BitmapScalingMode.HighQuality);
        AddVisualChild(imageLayer);
        AddVisualChild(blurLayer);
        AddVisualChild(markLayer);
        AddVisualChild(selectionLayer);
        DataContextChanged += (_, e) => Connect(e.NewValue as EditorViewModel);
        IsKeyboardFocusedChanged += (_, _) => DrawSelection();
    }

    protected override int VisualChildrenCount => 4;

    protected override Visual GetVisualChild(int index) => index switch
    {
        0 => imageLayer,
        1 => blurLayer,
        2 => markLayer,
        _ => selectionLayer,
    };

    // The layers do not catch clicks beside the image, so an invisible background does.
    protected override void OnRender(DrawingContext drawingContext) =>
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        DrawImage();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        e.Handled = true;
        if (editor is not { Step: { } step, Image: not null })
        {
            return;
        }

        var position = e.GetPosition(this);
        var point = ToImage(position);
        if (editor.Tool is EditorTool.Text or EditorTool.Number)
        {
            editor.AddShape(Clamp(point));
            return;
        }

        var isAdjustingZoom = editor.Tool == EditorTool.Zoom && step.ZoomFrame is not null
            && (FindHandle(step, position) is not null || StepShapes.HitTest(step, point, HitTolerance / scale, editor.ImageSize) is { Kind: ShapeKind.Zoom });
        if (editor.Tool != EditorTool.Select && !isAdjustingZoom)
        {
            drag = new Drag(position, Clamp(point), null, default, null);
            CaptureMouse();
            return;
        }

        var handle = FindHandle(step, position);
        if (handle is null)
        {
            editor.Selection = StepShapes.HitTest(step, point, HitTolerance / scale, editor.ImageSize);
        }

        if (editor.Selection is { } id && StepShapes.Get(step, id, editor.ImageSize) is { } shape)
        {
            drag = new Drag(position, point, id, shape, handle);
            CaptureMouse();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var position = e.GetPosition(this);
        if (editor is not { Step: { } step, Image: not null })
        {
            Cursor = null;
            return;
        }

        if (drag is null)
        {
            Cursor = FindHandle(step, position) is not null ? Cursors.Hand
                : editor.Tool != EditorTool.Select ? Cursors.Cross
                : StepShapes.HitTest(step, ToImage(position), HitTolerance / scale, editor.ImageSize) is not null ? Cursors.SizeAll
                : null;
            return;
        }

        if (!drag.HasMoved && (position - drag.StartPosition).Length < DragStart)
        {
            return;
        }

        var isFirst = !drag.HasMoved;
        drag.HasMoved = true;
        var point = ToImage(position);
        if (drag.Id is null)
        {
            // A new area or arrow: from here on this is the same as dragging its last corner or its tip.
            var isArrow = editor.Tool == EditorTool.Arrow;
            editor.AddShape(drag.StartPoint);
            drag.Id = editor.Selection;
            drag.IsNewArea = !isArrow;
            drag.Handle = 1;
            drag.Shape = StepShapes.Get(step, drag.Id!.Value, editor.ImageSize)!.Value;
            isFirst = false;
        }

        var id = drag.Id.Value;
        Shape shape;
        if (drag.IsNewArea)
        {
            var end = Clamp(point);
            shape = new Shape(drag.StartPoint, new PixelSize(end.X - drag.StartPoint.X, end.Y - drag.StartPoint.Y));
            var bounds = shape.Bounds;
            shape = Shape.FromEdges(bounds.X, bounds.Y, bounds.Right, bounds.Bottom);
        }
        else
        {
            shape = drag.Handle is { } handle
                ? StepShapes.Resize(step, id, drag.Shape, handle, point, editor.ImageSize)
                : StepShapes.Move(step, id, drag.Shape, point.X - drag.StartPoint.X, point.Y - drag.StartPoint.Y, editor.ImageSize);
        }

        editor.SetShape(id, shape, isFirst);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        var finished = drag;
        drag = null;
        if (finished is { IsNewArea: true, Id: { } id } && editor is { Step: { } step }
            && StepShapes.Get(step, id, editor.ImageSize) is { } shape)
        {
            // Gives a very small new area its minimum size.
            editor.SetShape(id, StepShapes.Resize(step, id, shape, 2, shape.End, editor.ImageSize), isFirstChange: false);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (editor is null || drag is not null)
        {
            return;
        }

        var distance = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Delete when editor.HasSelection:
                editor.DeleteSelectionCommand.Execute(null);
                break;
            case Key.Escape:
                editor.Tool = EditorTool.Select;
                editor.Selection = null;
                break;
            case Key.Left when editor.HasSelection:
                editor.MoveSelection(-distance, 0);
                break;
            case Key.Right when editor.HasSelection:
                editor.MoveSelection(distance, 0);
                break;
            case Key.Up when editor.HasSelection:
                editor.MoveSelection(0, -distance);
                break;
            case Key.Down when editor.HasSelection:
                editor.MoveSelection(0, distance);
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    private void Connect(EditorViewModel? newEditor)
    {
        if (editor is not null)
        {
            editor.RedrawRequested -= DrawMarks;
            editor.PropertyChanged -= OnEditorChanged;
        }

        editor = newEditor;
        if (editor is not null)
        {
            editor.RedrawRequested += DrawMarks;
            editor.PropertyChanged += OnEditorChanged;
        }

        DrawImage();
    }

    private void OnEditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.Image))
        {
            DrawImage();
        }
        else if (e.PropertyName == nameof(EditorViewModel.Hint))
        {
            DrawSelection();
        }
    }

    private void DrawImage()
    {
        using (var context = imageLayer.RenderOpen())
        {
            if (editor?.Image is { } image && ActualWidth > 2 * Edge && ActualHeight > 2 * Edge + HintHeight)
            {
                // A small screenshot is not enlarged, because that would only make it blurry.
                scale = Math.Min(1, Math.Min((ActualWidth - 2 * Edge) / image.PixelWidth, (ActualHeight - 2 * Edge - HintHeight) / image.PixelHeight));
                offset = new Vector((ActualWidth - image.PixelWidth * scale) / 2, Edge);
                var area = new Rect(offset.X, offset.Y, image.PixelWidth * scale, image.PixelHeight * scale);
                context.DrawImage(image, area);
                context.DrawRectangle(null, new Pen((Brush)FindResource("LijnBeeldBrush"), 1), Rect.Inflate(area, 0.5, 0.5));
            }
        }

        DrawMarks();
    }

    private void DrawMarks()
    {
        using (var blur = blurLayer.RenderOpen())
        using (var marks = markLayer.RenderOpen())
        {
            if (editor is { Step: { } step, Image: { } image })
            {
                var transform = new MatrixTransform(scale, 0, 0, scale, offset.X, offset.Y);
                blur.PushTransform(transform);
                StepRenderer.DrawBlurPreview(blur, image, step);
                marks.PushTransform(transform);
                marks.PushClip(new RectangleGeometry(new Rect(0, 0, image.PixelWidth, image.PixelHeight)));
                StepRenderer.DrawMarks(marks, step, editor.Palette, editor.ImageSize);
            }
        }

        DrawSelection();
    }

    private void DrawSelection()
    {
        using var context = selectionLayer.RenderOpen();
        if (editor is not { Step: { } step, Image: { } image })
        {
            return;
        }

        var night = (Brush)FindResource("NachtBrush");
        var zoomBrush = (Brush)FindResource("ZoomBrush");
        var white = (Brush)FindResource("WitBrush");
        DrawHint(context, image.PixelHeight * scale + offset.Y);
        if (step.ZoomFrame is { } zoom)
        {
            var area = ToScreen(zoom);
            context.DrawRectangle(null, new Pen(white, 2), Rect.Inflate(area, 1, 1));
            context.DrawRectangle(null, new Pen(zoomBrush, HandleLine), Rect.Inflate(area, -HandleLine / 2, -HandleLine / 2));
            DrawZoomLabel(context, area, (double)image.PixelWidth / zoom.Width);
            // The zoom always shows its handles, as it is only visible in the editor.
            DrawHandles(context, StepShapes.GetHandles(step, new ShapeId(ShapeKind.Zoom), Shape.FromArea(zoom), editor.ImageSize), zoomBrush);
        }

        if (editor.Selection is { Kind: not ShapeKind.Zoom } id && StepShapes.Get(step, id, editor.ImageSize) is { } shape)
        {
            DrawHandles(context, StepShapes.GetHandles(step, id, shape, editor.ImageSize), night);
        }

        if (IsKeyboardFocused)
        {
            context.DrawRectangle(null, new Pen(zoomBrush, 3), new Rect(1.5, 1.5, Math.Max(0, ActualWidth - 3), Math.Max(0, ActualHeight - 3)));
        }
    }

    private void DrawHandles(DrawingContext context, IReadOnlyList<PixelPoint> handles, Brush brush)
    {
        foreach (var handle in handles)
        {
            var centre = ToScreen(handle);
            context.DrawRectangle((Brush)FindResource("WitBrush"), new Pen(brush, HandleLine), new Rect(
                centre.X - (HandleSize - HandleLine) / 2, centre.Y - (HandleSize - HandleLine) / 2, HandleSize - HandleLine, HandleSize - HandleLine));
        }
    }

    private void DrawZoomLabel(DrawingContext context, Rect area, double factor)
    {
        const double height = 28;
        var text = CreateText($"Zoom {factor * 100:F0}%", "WitBrush", FontWeights.SemiBold, 14);
        // Inside the frame when there is no room above it.
        var top = area.Top - height >= 0 ? area.Top - height : area.Top;
        var label = new Rect(area.Left, top, text.Width + 20, height);
        context.DrawRectangle((Brush)FindResource("ZoomBrush"), null, label);
        context.DrawText(text, new Point(label.X + 10, label.Y + (height - text.Height) / 2));
    }

    private void DrawHint(DrawingContext context, double imageBottom)
    {
        var text = CreateText(editor!.Hint, "SchemerBrush", FontWeights.Normal, 15);
        text.MaxTextWidth = Math.Max(1, ActualWidth - 2 * Edge);
        text.TextAlignment = TextAlignment.Center;
        context.DrawText(text, new Point(Edge, imageBottom + 18));
    }

    private FormattedText CreateText(string text, string brush, FontWeight weight, double size) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface((FontFamily)FindResource("KlikspoorFont"), FontStyles.Normal, weight, FontStretches.Normal),
        size, (Brush)FindResource(brush), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private int? FindHandle(Step step, Point position)
    {
        if (editor?.Selection is not { } id || StepShapes.Get(step, id, editor.ImageSize) is not { } shape)
        {
            return null;
        }

        var handles = StepShapes.GetHandles(step, id, shape, editor.ImageSize);
        for (var i = 0; i < handles.Count; i++)
        {
            var distance = position - ToScreen(handles[i]);
            if (Math.Max(Math.Abs(distance.X), Math.Abs(distance.Y)) <= HandleSize / 2 + 3)
            {
                return i;
            }
        }

        return null;
    }

    private PixelPoint ToImage(Point position) => new(
        (int)Math.Floor((position.X - offset.X) / scale), (int)Math.Floor((position.Y - offset.Y) / scale));

    private PixelPoint Clamp(PixelPoint point) => new(
        Math.Clamp(point.X, 0, editor!.ImageSize.Width), Math.Clamp(point.Y, 0, editor.ImageSize.Height));

    private Point ToScreen(PixelPoint point) => new(point.X * scale + offset.X, point.Y * scale + offset.Y);

    private Rect ToScreen(PixelRect area) => new(ToScreen(new PixelPoint(area.X, area.Y)), ToScreen(new PixelPoint(area.Right, area.Bottom)));

    private sealed class Drag(Point startPosition, PixelPoint startPoint, ShapeId? id, Shape shape, int? handle)
    {
        public Point StartPosition { get; } = startPosition;

        public PixelPoint StartPoint { get; } = startPoint;

        public ShapeId? Id { get; set; } = id;

        public Shape Shape { get; set; } = shape;

        public int? Handle { get; set; } = handle;

        public bool IsNewArea { get; set; }

        public bool HasMoved { get; set; }
    }
}
