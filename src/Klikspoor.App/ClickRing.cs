using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Klikspoor.Capture;
using Klikspoor.Core.Model;

namespace Klikspoor.App;

/// <summary>Confirms a captured click on its own place. Lets clicks through and is never on a screenshot.</summary>
internal sealed class ClickRing : Window
{
    private const double Radius = 28;
    private const double Line = 6;
    private const double Border = 3;
    private const double StartScale = 24 / 56.0;
    private static readonly TimeSpan GrowTime = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds(220);

    private readonly ScaleTransform size = new(1, 1);
    private readonly nint handle;

    public ClickRing()
    {
        Title = "Klikspoor klikring";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        IsHitTestVisible = false;
        Focusable = false;
        Width = Height = 2 * (Radius + Line);
        Content = CreateRing();
        ((UIElement)Content).Opacity = 0;

        handle = new WindowInteropHelper(this).EnsureHandle();
        OwnWindows.LetClicksThrough(handle);
        IsHiddenFromCapture = OwnWindows.SetHiddenFromCapture(handle, true);
        if (IsHiddenFromCapture)
        {
            Show();
        }
    }

    /// <summary>Without this, the ring is not used at all.</summary>
    public bool IsHiddenFromCapture { get; }

    public void ShowAt(PixelPoint click)
    {
        // The second pass has the right size when the first one reached a screen with another scaling.
        for (var i = 0; i < 2; i++)
        {
            var area = OwnWindows.GetArea(handle);
            OwnWindows.MoveTo(handle, new PixelPoint(click.X - area.Width / 2, click.Y - area.Height / 2));
        }

        var ring = (UIElement)Content;
        var moves = SystemParameters.ClientAreaAnimation;
        var grow = moves ? new DoubleAnimation(StartScale, 1, GrowTime) { EasingFunction = new QuadraticEase() } : null;
        size.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        size.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        ring.BeginAnimation(OpacityProperty, new DoubleAnimationUsingKeyFrames
        {
            KeyFrames =
            {
                new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)),
                new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(GrowTime)),
                moves
                    ? new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(GrowTime + FadeTime))
                    : new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(GrowTime + FadeTime)),
            },
        });
    }

    private UIElement CreateRing()
    {
        var circle = new EllipseGeometry(new Point(), Radius - Line / 2, Radius - Line / 2);
        var white = new GeometryDrawing(null, new Pen((Brush)FindResource("WitBrush"), Line + 2 * Border), circle);
        var click = new GeometryDrawing(null, new Pen((Brush)FindResource("KlikBrush"), Line), circle);
        return new System.Windows.Controls.Image
        {
            Source = new DrawingImage(new DrawingGroup { Children = { white, click } }),
            Stretch = Stretch.None,
            RenderTransform = size,
            RenderTransformOrigin = new Point(0.5, 0.5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }
}
