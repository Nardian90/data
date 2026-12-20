using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DataExtractor.App.Controls;

/// <summary>
/// Icono vectorial de la iconografía local (Assets/Icons.xaml): renderiza la
/// geometría con el FOREGROUND heredado, de modo que el glifo sigue el tema y
/// el estado de texto del contenedor sin colores literales. PR #5: sustituye
/// a los emojis; sin recursos externos.
/// </summary>
public class Icon : Control
{
    public static readonly DependencyProperty GeometryProperty =
        DependencyProperty.Register(nameof(Geometry), typeof(Geometry), typeof(Icon),
            new PropertyMetadata(null));

    /// <summary>Geometría del glifo (StaticResource Icon.*).</summary>
    public Geometry? Geometry
    {
        get => (Geometry?)GetValue(GeometryProperty);
        set => SetValue(GeometryProperty, value);
    }

    static Icon()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(Icon),
            new FrameworkPropertyMetadata(typeof(Icon)));
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Geometry is { } g)
        {
            // Escala uniforme del viewBox 24x24 al tamaño del control.
            var s = Math.Min(ActualWidth / 24.0, ActualHeight / 24.0);
            dc.PushTransform(new ScaleTransform(s, s));
            dc.DrawGeometry(null, new Pen(Foreground, 1.75)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
                Thickness = 1.75,
            }, g);
            dc.Pop();
        }
    }

    protected override Size MeasureOverride(Size available)
    {
        var side = Math.Min(available.Width, available.Height);
        if (double.IsInfinity(side) || side <= 0) side = FontSize > 0 ? FontSize : 16;
        return new Size(side, side);
    }
}
