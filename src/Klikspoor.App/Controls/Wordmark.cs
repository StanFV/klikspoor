using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Klikspoor.App.Controls;

/// <summary>The word "klikspoor" with the tighter letter spacing of the logo, which WPF text does not offer.</summary>
public sealed class Wordmark : FrameworkElement
{
    private const string Word = "klikspoor";
    private const double Tracking = -0.027;

    public static readonly DependencyProperty FontSizeProperty =
        TextElement.FontSizeProperty.AddOwner(typeof(Wordmark), new FrameworkPropertyMetadata(
            15.0, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner(typeof(Wordmark), new FrameworkPropertyMetadata(
            Brushes.Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(Layout(null), CreateLetter('k').Height);

    protected override void OnRender(DrawingContext drawingContext) => Layout(drawingContext);

    private double Layout(DrawingContext? context)
    {
        var x = 0.0;
        foreach (var character in Word)
        {
            var letter = CreateLetter(character);
            context?.DrawText(letter, new Point(x, 0));
            x += letter.WidthIncludingTrailingWhitespace + FontSize * Tracking;
        }

        return x - FontSize * Tracking;
    }

    private FormattedText CreateLetter(char character) => new(
        character.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
        FontSize, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
