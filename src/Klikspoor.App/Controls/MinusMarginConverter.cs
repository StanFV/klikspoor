using System.Globalization;
using System.Windows.Data;

namespace Klikspoor.App.Controls;

/// <summary>Makes content at least as high as its view, so buttons can stand at the bottom.</summary>
public sealed class MinusMarginConverter : IValueConverter
{
    public double Margin { get; set; }

    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture) => Math.Max(0, (double)value - Margin);

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
