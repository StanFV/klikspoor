using System.Windows;
using System.Windows.Media;

namespace Klikspoor.App.Controls;

/// <summary>
/// The route beside the title of the start screen. A smaller window pushes it together,
/// and a stop that no longer fits disappears. The slanted part always stays at 45 degrees.
/// </summary>
public sealed class HeroRoute : FrameworkElement
{
    private const double FullWidth = 760;
    private const double MinimumWidth = 350;
    private const double Level = 146;
    private const double RingRadius = 48;
    private const double GlowRadius = 72;

    public static readonly DependencyProperty LineProperty = Register(nameof(Line));
    public static readonly DependencyProperty StopProperty = Register(nameof(Stop));
    public static readonly DependencyProperty BackProperty = Register(nameof(Back));

    public Brush? Line { get => (Brush?)GetValue(LineProperty); set => SetValue(LineProperty, value); }

    public Brush? Stop { get => (Brush?)GetValue(StopProperty); set => SetValue(StopProperty, value); }

    public Brush? Back { get => (Brush?)GetValue(BackProperty); set => SetValue(BackProperty, value); }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var width = Math.Min(ActualWidth, FullWidth);
        if (width < MinimumWidth)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(-12, 0, ActualWidth + 12, ActualHeight)));
        var level = Math.Min(Level, ActualHeight - GlowRadius - 10);
        // The line leaves the header at the bottom, so it starts a little below it.
        var bottom = ActualHeight + 20;
        var corner = ActualWidth - width + ActualHeight - level;
        var ring = ActualWidth - Math.Max(100, 200 * width / FullWidth);

        var route = new StreamGeometry();
        using (var figure = route.Open())
        {
            figure.BeginFigure(new Point(corner - (bottom - level), bottom), isFilled: false, isClosed: false);
            figure.LineTo(new Point(corner - 14, level + 14), true, true);
            figure.QuadraticBezierTo(new Point(corner, level), new Point(corner + 20, level), true, true);
            figure.LineTo(new Point(ActualWidth, level), true, true);
        }

        drawingContext.DrawGeometry(null, new Pen(Line, 12), route);
        foreach (var x in new[] { ring - 294, ring - 164 }.Where(x => x > corner + 60))
        {
            drawingContext.DrawEllipse(Back, new Pen(Stop, 9), new Point(x, level), 22, 22);
        }

        var middle = new Point(ring, level);
        drawingContext.PushOpacity(0.45);
        drawingContext.DrawEllipse(null, new Pen(Line, 4), middle, GlowRadius, GlowRadius);
        drawingContext.Pop();
        drawingContext.DrawEllipse(Back, new Pen(Line, 12), middle, RingRadius, RingRadius);
        drawingContext.PushTransform(new TranslateTransform(ring, level));
        drawingContext.DrawGeometry(Stop, null, Pointer);
        drawingContext.Pop();
        drawingContext.Pop();
    }

    private static readonly Geometry Pointer = Geometry.Parse("M-9,-16 V29 L2,19 L11,38 L20,34 L11,15 L27,14 Z");

    private static DependencyProperty Register(string name) => DependencyProperty.Register(
        name, typeof(Brush), typeof(HeroRoute), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
}
