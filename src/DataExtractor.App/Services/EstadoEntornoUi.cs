using System.Windows.Controls;
using System.Windows.Shapes;
using DataExtractor.Platform.Runtime;

namespace DataExtractor.App.Services;

/// <summary>
/// Chip de estado del entorno compartido por las vistas del módulo Consultas
/// (MISIÓN 008, §5): el usuario debe saber en TODO momento si trabaja en DEMO
/// (datos sintéticos, sin SQL), con una conexión SQL real o sin conexión.
/// Un único helper evita duplicar la semántica entre biblioteca y espacio de
/// trabajo — y garantiza que el modo Demo nunca se mezcle con una conexión real.
/// </summary>
internal static class EstadoEntornoUi
{
    /// <summary>Aplica el estado real del entorno a un chip (texto + punto de color).</summary>
    public static void Aplicar(TextBlock texto, Ellipse punto)
    {
        var st = AppState.Instance;
        string valor;
        string colorKey;
        if (st.Modo == ModoApp.Demo)
        {
            valor = "Modo DEMO — datos sintéticos";
            colorKey = "SystemFillColorCautionBrush";
        }
        else if (st.ConsultaEjecutor is not null)
        {
            valor = "Conexión SQL activa";
            colorKey = "SystemFillColorSuccessBrush";
        }
        else
        {
            valor = "Sin conexión SQL";
            colorKey = "SystemFillColorNeutralBrush";
        }
        texto.Text = valor;
        punto.Fill = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(colorKey);
    }
}
