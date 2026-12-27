using System.Windows;
using System.Windows.Controls;
using DataExtractor.Core.Data;

namespace DataExtractor.App.Views;

/// <summary>
/// Módulo Consultas: biblioteca de tarjetas + espacio de trabajo de consulta.
/// Al elegir una tarjeta se muestra el espacio de trabajo completo;
/// al pulsar «Volver a consultas» se regresa a la biblioteca.
/// </summary>
public partial class ConsultasView : UserControl
{
    public ConsultasView()
    {
        InitializeComponent();
    }

    /// <summary>Selección programática de la consulta de vales (acceso directo desde MainWindow).</summary>
    public void SeleccionarConsultaVales()
    {
        // Valores de salida ahora es una tarjeta más de la biblioteca; no se abre automáticamente.
    }

    private void Biblioteca_ConsultaSeleccionada(ConsultaDefinicion definicion)
    {
        Biblioteca.Visibility = Visibility.Collapsed;
        EspacioConsulta.Visibility = Visibility.Visible;
        EspacioConsulta.CargarConsulta(definicion);
    }

    /// <summary>Invocado desde EspacioConsultaView para volver a la biblioteca.</summary>
    internal void VolverABiblioteca()
    {
        EspacioConsulta.Visibility = Visibility.Collapsed;
        Biblioteca.Visibility = Visibility.Visible;
        // Auditoría 009 (D-009-1): tras desacoplar/reacoplar el módulo (navegación
        // entre vistas) con la biblioteca colapsada, WPF dejaba los contenedores de
        // las tarjetas expuestos a UI Automation SIN hijos y con Nombre = ToString
        // del VM, rompiendo lectores de pantalla y automatización por nombre.
        // Regenerar los contenedores al volver reconstruye sus pares; los VM (y la
        // marca EsActiva de la tarjeta abierta) se conservan intactos.
        Biblioteca.RegenerarTarjetas();
    }
}
