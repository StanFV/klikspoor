using System.Windows;
using System.Windows.Media;

namespace Klikspoor.App.Controls;

/// <summary>Fills its area with the part of a screenshot around the click and puts a ring there. The ring has the same size on every card.</summary>
public sealed class GuideThumbnail : FrameworkElement
{
    private const double Radius = 20;

    public static readonly DependencyProperty SourceProperty = Register<ImageSource?>(nameof(Source));
    public static readonly DependencyProperty ClickProperty = Register<Point?>(nameof(Click));
    public static readonly DependencyProperty RingProperty = Register<Brush?>(nameof(Ring));
    public static readonly DependencyProperty RingBorderProperty = Register<Brush?>(nameof(RingBorder));

    public ImageSource? Source { get => (ImageSource?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

    public Point? Click { get => (Point?)GetValue(ClickProperty); set => SetValue(ClickProperty, value); }

    public Brush? Ring { get => (Brush?)GetValue(RingProperty); set => SetValue(RingProperty, value); }

    public Brush? RingBorder { get => (Brush?)GetValue(RingBorderProperty); set => SetValue(RingBorderProperty, value); }

    public GuideThumbnail() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Source is not { } image || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var scale = Math.Max(ActualWidth / image.Width, ActualHeight / image.Height);
        double width = image.Width * scale, height = image.Height * scale;
        var centre = Click ?? new Point(0.5, 0);
        var left = Math.Clamp(centre.X * width - ActualWidth / 2, 0, Math.Max(0, width - ActualWidth));
        var top = Math.Clamp(centre.Y * height - ActualHeight / 2, 0, Math.Max(0, height - ActualHeight));

        drawingContext.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        drawingContext.DrawImage(image, new Rect(-left, -top, width, height));
        drawingContext.Pop();
        if (Click is not null)
        {
            var place = new Point(centre.X * width - left, centre.Y * height - top);
            drawingContext.DrawEllipse(null, new Pen(RingBorder, 10), place, Radius, Radius);
            drawingContext.DrawEllipse(null, new Pen(Ring, 6), place, Radius, Radius);
        }
    }

    private static DependencyProperty Register<T>(string name) => DependencyProperty.Register(
        name, typeof(T), typeof(GuideThumbnail), new FrameworkPropertyMetadata(default(T), FrameworkPropertyMetadataOptions.AffectsRender));
}
