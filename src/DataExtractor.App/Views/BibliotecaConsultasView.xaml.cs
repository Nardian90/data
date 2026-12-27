using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using DataExtractor.Core.Data;

namespace DataExtractor.App.Views;

/// <summary>
/// Biblioteca de tarjetas de consultas SQL integradas en DataExtractor.
/// Cada tarjeta representa una fuente de datos disponible. Al hacer clic
/// se notifica al padre para abrir el espacio de trabajo de esa consulta.
/// </summary>
public partial class BibliotecaConsultasView : UserControl
{
    /// <summary>Evento lanzado cuando el usuario selecciona una tarjeta de consulta.</summary>
    public event Action<ConsultaDefinicion>? ConsultaSeleccionada;

    public BibliotecaConsultasView()
    {
        InitializeComponent();

        var consultas = ConsultaRegistro.Consultas;
        Tarjetas.ItemsSource = consultas;
    }

    private void Tarjeta_Clic(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is ConsultaDefinicion def)
        {
            ConsultaSeleccionada?.Invoke(def);
        }
    }
}
