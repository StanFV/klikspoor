using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Klikspoor.App.Controls;

/// <summary>The last three steps as stops on a line. A new stop slides in from the right.</summary>
public sealed class StopLine : FrameworkElement
{
    private const int Shown = 3;
    private const double First = 14;
    private const double Distance = 53;
    private const double Middle = 20;
    private const double Line = 5;
    private const double DashStart = 7;

    public static readonly DependencyProperty CountProperty = DependencyProperty.Register(
        nameof(Count), typeof(int), typeof(StopLine),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((StopLine)d).OnCountChanged((int)e.OldValue, (int)e.NewValue)));

    public static readonly DependencyProperty LineBrushProperty = Register(nameof(LineBrush));
    public static readonly DependencyProperty CurrentBrushProperty = Register(nameof(CurrentBrush));
    public static readonly DependencyProperty FillProperty = Register(nameof(Fill));

    private static readonly DependencyProperty ShiftProperty = DependencyProperty.Register(
        "Shift", typeof(double), typeof(StopLine), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public StopLine()
    {
        Width = 170;
        Height = 40;
        ClipToBounds = true;
    }

    public int Count
    {
        get => (int)GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }

    public Brush? LineBrush
    {
        get => (Brush?)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public Brush? CurrentBrush
    {
        get => (Brush?)GetValue(CurrentBrushProperty);
        set => SetValue(CurrentBrushProperty, value);
    }

    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var shift = (double)GetValue(ShiftProperty);
        var stops = Math.Min(Count, Shown);
        // The current stop is larger, so on its own it needs a little more room on the left.
        var first = stops == 1 ? First + 4 : First;
        var last = first + Distance * Math.Max(0, stops - 1) + shift;
        var line = new Pen(LineBrush, Line);
        var dashes = new Pen(LineBrush, Line) { DashStyle = new DashStyle([DashStart / Line, DashStart / Line], 0), DashCap = PenLineCap.Flat };

        // With more steps than fit, the line comes in from the left.
        var start = Count > Shown ? 0 : first + (Count == 1 ? shift : 0);
        if (stops > 0)
        {
            drawingContext.DrawLine(line, new Point(start, Middle), new Point(last, Middle));
        }

        drawingContext.DrawLine(dashes, new Point(stops > 0 ? last : First, Middle), new Point(Width, Middle));

        // During the slide, the stop that leaves is still partly visible.
        var from = shift > 0 && Count > Shown ? -1 : 0;
        for (var i = from; i < stops; i++)
        {
            var centre = new Point(first + Distance * i + shift, Middle);
            if (i == stops - 1)
            {
                drawingContext.DrawEllipse(Fill, new Pen(CurrentBrush, 7), centre, 13, 13);
            }
            else
            {
                drawingContext.DrawEllipse(Fill, line, centre, 8, 8);
            }
        }
    }

    private void OnCountChanged(int before, int after)
    {
        var slides = after > before && after > 1 && SystemParameters.ClientAreaAnimation;
        BeginAnimation(ShiftProperty, slides
            ? new DoubleAnimation(after > Shown ? Distance : Distance / 2, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new QuadraticEase() }
            : null);
    }

    private static DependencyProperty Register(string name) => DependencyProperty.Register(
        name, typeof(Brush), typeof(StopLine), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
}
