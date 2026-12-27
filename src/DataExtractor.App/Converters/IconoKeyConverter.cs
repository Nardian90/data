using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace DataExtractor.App.Converters;

/// <summary>
/// Convierte una clave de icono (string, ej. "Icon.Origen.Saldo") en la
/// geometría de recursos XAML correspondiente. Si no encuentra el recurso,
/// devuelve el icono de tabla genérico.
/// </summary>
public sealed class IconoKeyConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string key || string.IsNullOrEmpty(key))
            return Fallback;

        var app = Application.Current;
        if (app is not null && app.TryFindResource(key) is Geometry g)
            return g;
        return Fallback;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static readonly Geometry Fallback = Geometry.Parse("M3 5h18v14H3Z M3 10h18 M9 10v9 M15 10v9");
}
