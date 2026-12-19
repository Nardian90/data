using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace DataExtractor.App.Converters;

/// <summary>
/// Convierte un valor de desviación numérica en un <see cref="Brush"/> según su signo:
/// positivo → <see cref="Brush.Success"/>, negativo → <see cref="Brush.Danger"/>,
/// cero → <see cref="Brush.TextSecondary"/>. Permite leer al instante si la
/// desviación es favorable o adversa.
/// </summary>
public class DesviacionConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null || value == DependencyProperty.UnsetValue)
            return Brushes.Gray;

        double d;
        if (value is double dd) d = dd;
        else if (double.TryParse(value.ToString(), NumberStyles.Any, culture, out d)) { }
        else return Brushes.Gray;

        if (d > 0) return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3FBF8A"));   // Brush.Success
        if (d < 0) return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F87171"));   // Brush.Danger
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#98A2B0"));              // Brush.TextSecondary
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
