using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DataExtractor.Core.Data;
using DataExtractor.Platform.Runtime;

namespace DataExtractor.App.Views;

/// <summary>
/// Biblioteca de consultas SQL integradas en DataExtractor (MISIÓN 008 — UX/UI).
/// Cada tarjeta presenta la definición REAL de <see cref="ConsultaDefinicion"/>
/// con jerarquía por niveles (icono+nombre+categoría, origen técnico secundario,
/// descripción, datos, filtros, estado de validación y acción principal).
///
/// La categoría es una taxonomía DESCRIPTIVA de presentación derivada del propio
/// nombre/contenido de cada consulta (no añade ninguna capacidad funcional):
/// Contabilidad, Producción, Inventario, Finanzas, Ventas, Recursos, Compras y
/// Adeudos. Las 8 fuentes mantienen su estado REAL (auditoría 006): definición
/// disponible, validación SQL pendiente.
/// </summary>
public partial class BibliotecaConsultasView : UserControl
{
    /// <summary>Evento lanzado cuando el usuario selecciona una tarjeta de consulta.</summary>
    public event Action<ConsultaDefinicion>? ConsultaSeleccionada;

    private readonly List<ConsultaTarjetaVm> _tarjetas = new();

    public BibliotecaConsultasView()
    {
        InitializeComponent();

        _tarjetas.AddRange(ConsultaRegistro.Consultas.Select(c => new ConsultaTarjetaVm(c)));
        Tarjetas.ItemsSource = _tarjetas;

        // Estado vacío cableado (defensivo: hoy siempre hay 8 fuentes).
        MensajeVacio.Visibility = _tarjetas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        TxtContadorFuentes.Text = $"{_tarjetas.Count} fuentes · SELECT de solo lectura";

        // Estado del entorno (§5: saber en todo momento si es Demo o Real).
        Services.EstadoEntornoUi.Aplicar(ChipEntornoTexto, ChipEntornoPunto);
        AppState.Instance.EstadoCambio += () =>
            Dispatcher.Invoke(() => Services.EstadoEntornoUi.Aplicar(ChipEntornoTexto, ChipEntornoPunto));
    }

    /// <summary>Marca la consulta abierta para dar feedback visual al volver.</summary>
    internal void MarcarConsultaActiva(string? id)
    {
        foreach (var t in _tarjetas)
            t.EsActiva = t.Id == id;
    }

    /// <summary>
    /// Regenera los contenedores de las tarjetas (auditoría 009, D-009-1).
    /// Al desacoplar el módulo del host de contenido (navegación a otra vista)
    /// con la biblioteca colapsada y volver desde el espacio de trabajo, WPF
    /// dejaba los contenedores expuestos a UI Automation como DataItem sin hijos
    /// y con Nombre = ToString() del VM (pares huérfanos). Reasignar el
    /// ItemsSource reconstruye contenedores y pares de automatización; los VM —
    /// y con ello la marca <see cref="ConsultaTarjetaVm.EsActiva"/> — se conservan.
    /// </summary>
    internal void RegenerarTarjetas()
    {
        Tarjetas.ItemsSource = null;
        Tarjetas.ItemsSource = _tarjetas;
    }

    // ───────────── Apertura de tarjeta (ratón, teclado y botón) ─────────────

    private void Tarjeta_Clic(object sender, MouseButtonEventArgs e) => AbrirDesdeElemento(sender as FrameworkElement);

    private void Tarjeta_Teclado(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            AbrirDesdeElemento(sender as FrameworkElement);
            e.Handled = true;
        }
    }

    private void AbrirClic(object sender, RoutedEventArgs e) => AbrirDesdeElemento(sender as FrameworkElement);

    private void AbrirDesdeElemento(FrameworkElement? fe)
    {
        if (fe?.DataContext is ConsultaTarjetaVm { Definicion: { } def })
            Abrir(def);
    }

    private void Abrir(ConsultaDefinicion def)
    {
        MarcarConsultaActiva(def.Id);
        ConsultaSeleccionada?.Invoke(def);
    }
}

/// <summary>
/// Modelo de presentación de una tarjeta de la biblioteca. Envuelve la
/// <see cref="ConsultaDefinicion"/> REAL (sin alterar sus datos: nombre,
/// descripción, origen, columnas y filtros salen del registro) y añade solo
/// campos derivados de presentación (taxonomía descriptiva, textos resumidos
/// y estado de tarjeta activa).
/// </summary>
public sealed class ConsultaTarjetaVm : INotifyPropertyChanged
{
    public ConsultaDefinicion Definicion { get; }

    public string Id => Definicion.Id;
    public string Nombre => Definicion.Nombre;
    public string ObjetoSql => Definicion.ObjetoSql;
    public string Descripcion => Definicion.Descripcion;
    public string Disponibilidad => Definicion.Disponibilidad;
    public string IconoKey => Definicion.IconoKey;

    /// <summary>Nombre UIA del botón de apertura (útil para UIA/smoke).</summary>
    public string NombreAbrir => $"Abrir consulta: {Nombre}";

    /// <summary>Taxonomía descriptiva de presentación (sin valor funcional).</summary>
    public string Categoria { get; }

    /// <summary>Columnas reales resumidas en una línea.</summary>
    public string DatosTexto { get; }

    /// <summary>Indicador real de filtros disponibles.</summary>
    public string FiltrosTexto { get; }

    private bool _esActiva;
    /// <summary>La consulta está abierta en el espacio de trabajo (al volver
    /// de él, la tarjeta se remarca: feedback de contexto).</summary>
    public bool EsActiva
    {
        get => _esActiva;
        internal set { _esActiva = value; OnPropertyChanged(nameof(EsActiva)); }
    }

    public ConsultaTarjetaVm(ConsultaDefinicion definicion)
    {
        Definicion = definicion;
        Categoria = ConsultaTarjetaVm.CategoriaDeId(definicion.Id);
        DatosTexto = string.Join(" · ", definicion.Columnas);
        FiltrosTexto = definicion.CamposFiltrables.Count == 0
            ? "Sin filtros"
            : $"{definicion.CamposFiltrables.Count} filtros disponibles";
    }

    /// <summary>Taxonomía descriptiva por consulta (solo presentación; el id
    /// es el identificador estable del registro real de definiciones).</summary>
    public static string CategoriaDeId(string id) => id switch
    {
        "saldocuentacentro" => "Contabilidad",
        "actaconcproducc" => "Producción",
        "invgastoccosto" => "Inventario",
        "afzas80000" => "Finanzas",
        "ventas" => "Ventas",
        "disponibilidad" => "Recursos",
        "compras" => "Compras",
        "nontodoadeudocuenta" => "Adeudos",
        _ => "Consulta",
    };

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
