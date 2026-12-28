using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace DataExtractor.App.Converters;

/// <summary>
/// Convierte un valor de desviación numérica en un <see cref="Brush"/> según su
/// signo. WPF-NATIVE-FLUENT-002: los colores salen de los recursos semánticos
/// del tema Fluent NATIVO (SystemFillColor*), la única fuente de verdad de la
/// apariencia — sin literales hex ni paleta propia. Permite leer al instante
/// si la desviación es favorable (positiva) o adversa (negativa).
/// </summary>
public class DesviacionConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null || ReferenceEquals(value, DependencyProperty.UnsetValue))
            return Brushes.Gray;

        double d;
        if (value is double dd) d = dd;
        else if (double.TryParse(value.ToString(), NumberStyles.Any, culture, out d)) { }
        else return Brushes.Gray;

        var app = Application.Current;
        Brush Recurso(string clave) =>
            app?.TryFindResource(clave) is Brush b ? b : Brushes.Gray;

        if (d > 0) return Recurso("SystemFillColorSuccessBrush");
        if (d < 0) return Recurso("SystemFillColorCriticalBrush");
        return Recurso("TextFillColorSecondaryBrush");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
