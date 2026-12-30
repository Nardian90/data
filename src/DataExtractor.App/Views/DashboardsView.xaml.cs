using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using DataExtractor.Core.Analytics;
using DataExtractor.Core.Contabilidad;
using DataExtractor.Core.Dashboards;
using DataExtractor.Platform.Runtime;
using DataExtractor.App.Controls;

namespace DataExtractor.App.Views;

/// <summary>
/// MISIÓN 012 — módulo Dashboards. MADURADO en la MISIÓN 013:
///  · Galería de plantillas (siempre navegable; sin SQL muestra el estado honesto,
///    no datos ficticios) con duplicar/crear/importar/eliminar.
///  · Visor con FILTROS GLOBALES REALES (P1): ejercicio, período, centro de costo
///    (multi-selección con búsqueda incremental, debounce y cancelación) y moneda
///    — con chips de filtros activos, limpieza individual/global, aplicación por
///    pasos («Aplicar»/«Descartar cambios») e indicación de modificados.
///  · Cada widget declara si hereda los filtros globales o usa centros de costo
///    específicos (P2); nunca ignora un filtro en silencio: se indica en su cabecera.
///  · Exportación contextual desde cada widget (P3) con el contrato RFC 4180
///    (ADR-005): serie, matriz, desglose y saldo según el tipo.
///  · Umbrales visuales configurables por widget (P2) aplicados a KPI y gráfico
///    (presentación neutra: no atribuye significado contable).
///  · Recarga coordinada: una consulta por definición y filtros, cancelable.
/// </summary>
public partial class DashboardsView : UserControl
{
    private readonly IDashboardTemplateStore _store = new JsonDashboardTemplateStore();
    private readonly Dictionary<string, ProveedorCache> _cache = new();
    private CancellationTokenSource? _cts;

    private WrapPanel? _galeriaPanel;
    private TextBlock? _galeriaEstado;
    private Grid? _vista;
    private PlantillaDashboard? _plantillaActiva;
    private ComboBox? _cbEjercicio;
    private ComboBox? _cbPeriodo;
    private ComboBox? _cbMoneda;
    private FiltroMultiSeleccionControl? _filtroCentros;
    private WrapPanel? _chipsFiltros;
    private TextBlock? _txtActualizado;
    private Button? _btnAplicar;
    private Button? _btnDescartar;
    private Grid? _gridWidgets;
    private readonly Dictionary<string, FrameworkElement> _hosts = new();
    private readonly Dictionary<string, (object Datos, string Tipo)> _datosWidget = new();
    private DashboardEditorView? _editor;
    private DetalleWidgetView? _detalle;
    private DetalleComponenteView? _detalleComponente;
    private readonly DataExtractor.Core.Contabilidad.CatalogoComponentes _catalogoComponentes = new();
    private readonly DataExtractor.Core.Contabilidad.EvaluadorComponentes _evaluadorComponentes = new();
    /// <summary>Modelo contable por conjunto de filtros efectivos (MISIÓN 015: un widget de componente con
    /// «filtros propios» evalúa sobre SU modelo; antes todos usaban el modelo de los filtros globales).</summary>
    private readonly Dictionary<string, DataExtractor.Core.Contabilidad.DatosContables> _modelosComponentes = new(StringComparer.OrdinalIgnoreCase);
    private List<DataExtractor.Core.Contabilidad.ComponenteAnalitico>? _componentesRefrescar;
    private DataExtractor.Core.Contabilidad.MotorContableSql? _motorContableSql;

    // ── filtros: estado aplicado vs pendiente (P1: aplicar por pasos, cancelar cambios) ──
    private readonly FiltrosDashboard _filtrosAplicados = new();

    private sealed class FiltrosDashboard
    {
        public int Ejercicio;
        public int Periodo = 12;
        public List<string> Centros = new();
        public string? Moneda;
        public FiltrosAnaliticos Analiticos => new() { CentrosCosto = Centros.Count == 0 ? null : Centros, Moneda = Moneda };
        public string Resumen() =>
            (Centros.Count > 0 ? $"centros: {Centros.Count}" : "")
            + (Moneda is { Length: > 0 } ? (Centros.Count > 0 ? " · " : "") + "moneda: " + Moneda : "");
    }

    private sealed class ProveedorCache
    {
        public ResultadoSerie? Serie;
        public ResultadoMatriz? Matriz;
        public ResultadoSaldoAcumulado? Saldo;
        public List<FilaDesglose>? Desglose;
    }

    private ProveedorAnaliticoSql? Proveedor
    {
        get
        {
            if (AppState.Instance.CadenaConexionActiva is not { Length: > 0 } cs) return null;
            var p = new ProveedorAnaliticoSql(cs);
            // MISIÓN 015.1: el proveedor SQL aplica la regla 5.1 con el inicio histórico EFECTIVO de la entidad
            // (el configurado; si no, el que detecten los datos dentro del propio proveedor).
            p.InicioHistoricoConfigurado = _configContable.InicioHistorico(ClaveEntidad);
            return p;
        }
    }

    /// <summary>Configuración contable de la entidad (inicio histórico, estado de cierre por período y cierre anual). Sin credenciales.</summary>
    private readonly DataExtractor.Core.Services.ConfiguracionContableStore _configContable = new();
    private ComboBox? _cbEstadoPeriodo;
    private ComboBox? _cbCierreAnual;
    private bool _fijandoEstadoPeriodo;
    private string ClaveEntidad => AppState.Instance.PerfilActivo is { } perfil
        ? DataExtractor.Core.Services.ConfiguracionContableStore.ClaveDe(perfil) : "";

    /// <summary>Estado de cierre del PERÍODO consultado (ejercicio, mes) — MISIÓN 015.1 §6.1: explícito y persistente por
    /// entidad, ejercicio y mes; si el mes no tiene estado propio se aplica el declarado para el ejercicio; por defecto
    /// «sin definir». Nunca se deduce de los datos ni de la fecha del ordenador.</summary>
    private DataExtractor.Core.Contabilidad.EstadoPeriodo EstadoPeriodoSeleccionado =>
        _configContable.EstadoDelPeriodo(ClaveEntidad, EjercicioSeleccionado, PeriodoSeleccionado);

    /// <summary>Estado del CIERRE ANUAL del ejercicio consultado (controles con frecuencia anual): el declarado
    /// explícitamente o, en su defecto, el del ejercicio entero; nunca el del mes de diciembre.</summary>
    private DataExtractor.Core.Contabilidad.EstadoPeriodo EstadoAnualSeleccionado =>
        _configContable.EstadoAnual(ClaveEntidad, EjercicioSeleccionado);

    /// <summary>Alinea los selectores con el estado guardado del ejercicio/período consultado (sin disparar la persistencia).</summary>
    private void SincronizarSelectorEstadoPeriodo()
    {
        _fijandoEstadoPeriodo = true;
        try
        {
            if (_cbEstadoPeriodo is not null) _cbEstadoPeriodo.SelectedIndex = (int)EstadoPeriodoSeleccionado;
            if (_cbCierreAnual is not null) _cbCierreAnual.SelectedIndex = (int)EstadoAnualSeleccionado;
        }
        finally { _fijandoEstadoPeriodo = false; }
    }

    /// <summary>Etiqueta breve del estado de un control, coherente con el estado del período.</summary>
    private static string EtiquetaEstado(DataExtractor.Core.Contabilidad.EstadoCuadre e) => e.Etiqueta();

    public DashboardsView()
    {
        InitializeComponent();
        CargarGaleria();
    }

    // ═════════════════ GALERÍA ═════════════════

    private void CargarGaleria()
    {
        Raiz.Children.Clear();
        _hosts.Clear();
        _datosWidget.Clear();

        var dock = new DockPanel();
        var cab = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(cab, Dock.Top);
        cab.Children.Add(new TextBlock { Text = "Dashboards", FontSize = 22, FontWeight = FontWeights.SemiBold });
        cab.Children.Add(new TextBlock
        {
            Text = "Plantillas de paneles analíticos reutilizables sobre la base Versat conectada. Las plantillas del sistema están protegidas: duplíquelas para personalizarlas.",
            FontSize = 11.5,
            Opacity = 0.75,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });
        _galeriaEstado = new TextBlock { FontSize = 11.5, Margin = new Thickness(0, 8, 0, 0), Opacity = 0.8, TextWrapping = TextWrapping.Wrap };
        cab.Children.Add(_galeriaEstado);
        var filaBotonesGaleria = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var btnCatalogoGaleria = new Button { Content = "Catálogo de componentes", Padding = new Thickness(10, 4, 10, 4), FontSize = 11, ToolTip = "KPI y Cuadres configurables (misión 014)" };
        btnCatalogoGaleria.SetValue(AutomationProperties.NameProperty, "Abrir catálogo de componentes");
        btnCatalogoGaleria.Click += (_, _) => AbrirCatalogoComponentes();
        filaBotonesGaleria.Children.Add(btnCatalogoGaleria);
        cab.Children.Add(filaBotonesGaleria);
        dock.Children.Add(cab);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _galeriaPanel = new WrapPanel();
        scroll.Content = _galeriaPanel;
        dock.Children.Add(scroll);
        Raiz.Children.Add(dock);

        // MISIÓN 013 P5: la galería permanece navegable sin conexión — el estado
        // honesto se muestra al abrir (visor/editor reales), no deshabilitando el módulo.
        if (Proveedor is null)
        {
            _galeriaEstado.Text = "Sin conexión SQL activa: los dashboards se abren en modo sin datos (no se muestran cifras ficticias). Configure la conexión en el módulo Conexiones.";
            _galeriaEstado.Foreground = TryFindResource("SystemFillColorCautionBrush") as Brush ?? Brushes.DarkGoldenrod;
        }
        else
        {
            _galeriaEstado.Text = "Catálogo de plantillas disponible para el servidor conectado.";
        }

        _galeriaPanel.Children.Add(CrearTarjeta(null));
        foreach (var p in _store.Listar())
            _galeriaPanel.Children.Add(CrearTarjeta(p));
    }

    private Border CrearTarjeta(PlantillaDashboard? p)
    {
        var esNueva = p is null;
        var border = new Border
        {
            Width = 320, MinHeight = 190, Margin = new Thickness(0, 0, 14, 14),
            Padding = new Thickness(14),
            CornerRadius = new CornerRadius(8),
            Background = TryFindResource("ControlFillColorDefaultBrush") as Brush,
            BorderBrush = TryFindResource("ControlElevationBorderBrush") as Brush,
            BorderThickness = new Thickness(1),
            Tag = p,
        };
        var sp = new StackPanel();
        border.Child = sp;

        var encabezado = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        var insignia = new Border
        {
            Width = 30, Height = 30, CornerRadius = new CornerRadius(6),
            Background = TryFindResource("AccentFillColorTertiaryBrush") as Brush,
            Child = new Icon
            {
                Geometry = (Geometry)TryFindResource("Icon.Nav.Dashboards"), Width = 16, Height = 16,
                Foreground = TryFindResource("AccentTextFillColorPrimaryBrush") as Brush,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            },
        };
        encabezado.Children.Add(insignia);
        var sp2 = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        sp2.Children.Add(new TextBlock { Text = esNueva ? "Nueva plantilla" : p!.Nombre, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var chip = esNueva ? "crear" : p!.EsSistema ? "Sistema" : p.DerivadaDe is { Length: > 0 } ? "Personalizada (copia)" : "Personalizada";
        sp2.Children.Add(new TextBlock { Text = (esNueva ? "" : p!.Categoria + " · ") + chip, FontSize = 10, Opacity = 0.9 });
        encabezado.Children.Add(sp2);
        sp.Children.Add(encabezado);

        if (esNueva)
        {
            sp.Children.Add(new TextBlock
            {
                Text = "Crear una plantilla desde cero con el catálogo de widgets y definiciones analíticas registradas.",
                FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8), MinHeight = 46,
            });
            var btn = new Button { Content = "Crear plantilla vacía", Padding = new Thickness(10, 5, 10, 5), HorizontalAlignment = HorizontalAlignment.Left };
            btn.Click += (_, _) => CrearNueva();
            sp.Children.Add(btn);
        }
        else
        {
            sp.Children.Add(new TextBlock
            {
                Text = p!.Descripcion, FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 6), MaxHeight = 52, TextTrimming = TextTrimming.CharacterEllipsis,
            });
            sp.Children.Add(new TextBlock
            {
                Text = $"{p.Widgets.Count} widgets · ejercicio inicial {p.EjercicioPorDefecto}"
                     + (p.UltimaModificacion is { Length: > 0 } ? $" · modificada {DateTimeOffset.Parse(p.UltimaModificacion).LocalDateTime:dd/MM/yy HH:mm}" : ""),
                FontSize = 10.5, Opacity = 0.65, Margin = new Thickness(0, 0, 0, 8),
            });
            var botones = new WrapPanel();
            var btnAbrir = new Button { Content = "Abrir", Padding = new Thickness(12, 5, 12, 5), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 8, 0) };
            btnAbrir.SetValue(AutomationProperties.NameProperty, $"Abrir dashboard {p.Nombre}");
            btnAbrir.Click += (_, _) => AbrirPlantilla(p);
            botones.Children.Add(btnAbrir);
            var btnDup = new Button { Content = "Duplicar", Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 8, 0) };
            btnDup.Click += (_, _) => Duplicar(p);
            botones.Children.Add(btnDup);
            var btnImp = new Button { Content = "Importar…", Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 8, 0) };
            btnImp.Click += (_, _) => Importar();
            botones.Children.Add(btnImp);
            if (!p.EsSistema)
            {
                var btnDel = new Button { Content = "Eliminar", Padding = new Thickness(10, 5, 10, 5) };
                btnDel.Click += (_, _) => Eliminar(p);
                botones.Children.Add(btnDel);
            }
            sp.Children.Add(botones);
        }
        return border;
    }

    private void Notificar(string msg, string tipo = "info") =>
        ((MainWindow)Application.Current.MainWindow).Notificar(msg, tipo);

    private void Duplicar(PlantillaDashboard p)
    {
        try
        {
            var copia = p.Clonar(Guid.NewGuid().ToString("N"), p.Nombre + " (copia)", "Personal");
            _store.Guardar(copia);
            Notificar($"Plantilla duplicada: «{copia.Nombre}» (la original permanece intacta)");
            CargarGaleria();
        }
        catch (Exception ex) { Notificar("No se pudo duplicar: " + ex.Message, "error"); }
    }

    private void CrearNueva()
    {
        try { CrearNuevaCore(); }
        catch (Exception ex) { Notificar("No se pudo crear la plantilla: " + ex.Message, "error"); }
    }

    private void CrearNuevaCore()
    {
        var nueva = new PlantillaDashboard
        {
            Id = Guid.NewGuid().ToString("N"),
            Nombre = "Plantilla sin nombre",
            Descripcion = "Plantilla creada desde cero.",
            Categoria = "Personal",
            EsSistema = false,
            EjercicioPorDefecto = DateTime.Now.Year,
        };
        _store.Guardar(nueva);
        Notificar("Plantilla vacía creada: ábrala y entre en el modo de edición para añadir widgets.");
        CargarGaleria();
    }

    private void Eliminar(PlantillaDashboard p)
    {
        // MISIÓN 015: confirmación antes de una acción destructiva; el archivo se conserva renombrado (.eliminado-…).
        if (MessageBox.Show($"¿Eliminar la plantilla «{p.Nombre}» ({p.Widgets.Count} widgets)?\nEl archivo se conserva en la carpeta de plantillas como .eliminado-…",
                "Eliminar plantilla", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            if (_store.Eliminar(p.Id)) { Notificar($"Plantilla «{p.Nombre}» eliminada (archivo conservado como .eliminado-…)."); CargarGaleria(); }
            else Notificar("No se pudo eliminar la plantilla.", "error");
        }
        catch (Exception ex) { Notificar("No se pudo eliminar: " + ex.Message, "error"); }
    }

    private void Importar()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Plantilla DataExtractor (*.json)|*.json", Title = "Importar plantilla de dashboard" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (p, error) = _store.Importar(System.IO.File.ReadAllText(dlg.FileName));
            if (p is null) { Notificar("Importación rechazada: " + error, "error"); return; }
            _store.Guardar(p);
            Notificar($"Plantilla importada: «{p.Nombre}» ({p.Widgets.Count} widgets).");
            CargarGaleria();
        }
        catch (Exception ex) { Notificar("Error al importar: " + ex.Message, "error"); }
    }

    // ═════════════════ VISOR DEL DASHBOARD ═════════════════

    private async void AbrirPlantilla(PlantillaDashboard p)
    {
        _plantillaActiva = p;
        _cache.Clear();
        Raiz.Children.Clear();
        _hosts.Clear();
        _datosWidget.Clear();

        var vista = new Grid();
        _vista = vista;
        vista.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        vista.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        vista.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        vista.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Raiz.Children.Add(vista);

        // ── fila 0: cabecera (misión 012 §17) ──
        var cab = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        vista.Children.Add(cab);
        Grid.SetRow(cab, 0);

        var btnVolver = new Button { Content = "← Volver a la galería", Padding = new Thickness(10, 6, 10, 6), VerticalAlignment = VerticalAlignment.Center };
        btnVolver.Click += (_, _) => { CancelarConsultas(); CargarGaleria(); };
        DockPanel.SetDock(btnVolver, Dock.Left);
        cab.Children.Add(btnVolver);

        var identidad = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        identidad.Children.Add(new TextBlock { Text = p.Nombre, FontSize = 18, FontWeight = FontWeights.SemiBold });
        identidad.Children.Add(new TextBlock
        {
            Text = (p.EsSistema ? "Plantilla del sistema" : "Plantilla personalizada" + (p.DerivadaDe is { Length: > 0 } ? " (derivada)" : ""))
                 + " · " + p.Categoria + " · " + p.Widgets.Count + " widgets",
            FontSize = 10.5, Opacity = 0.7,
        });
        cab.Children.Add(identidad);

        var acciones = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(acciones, Dock.Right);
        cab.Children.Add(acciones);
        var btnActualizar = new Button { Content = "Actualizar", Padding = new Thickness(12, 6, 12, 6), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 8, 0) };
        btnActualizar.Click += (_, _) => _ = RefrescarAsync();
        acciones.Children.Add(btnActualizar);
        var btnComponentes = new Button { Content = "Catálogo de componentes", Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 8, 0), ToolTip = "KPI y Cuadres configurables (misión 014)" };
        btnComponentes.SetValue(AutomationProperties.NameProperty, "Abrir catálogo de componentes");
        btnComponentes.Click += (_, _) => AbrirCatalogoComponentes();
        acciones.Children.Add(btnComponentes);
        var btnEditar = new Button { Content = "Editar", Padding = new Thickness(12, 6, 12, 6) };
        btnEditar.Click += (_, _) => EntrarEnEdicion();
        acciones.Children.Add(btnEditar);

        // ── fila 1: barra de FILTROS GLOBALES (MISIÓN 013 P1) ──
        var barraFiltros = new Border
        {
            Margin = new Thickness(0, 4, 0, 4), Padding = new Thickness(8, 6, 8, 6), CornerRadius = new CornerRadius(6),
            Background = TryFindResource("ControlFillColorSecondaryBrush") as Brush,
            BorderBrush = TryFindResource("ControlElevationBorderBrush") as Brush,
            BorderThickness = new Thickness(1),
        };
        vista.Children.Add(barraFiltros);
        Grid.SetRow(barraFiltros, 1);

        var spFiltros = new StackPanel();
        barraFiltros.Child = spFiltros;

        var filaFiltros = new StackPanel { Orientation = Orientation.Horizontal };
        spFiltros.Children.Add(filaFiltros);
        filaFiltros.Children.Add(new TextBlock { Text = "Filtros globales", FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });

        _cbEjercicio = new ComboBox { Width = 95, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        _cbEjercicio.SetValue(AutomationProperties.NameProperty, "Filtro global: ejercicio");
        filaFiltros.Children.Add(new TextBlock { Text = "Ejercicio", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8 });
        filaFiltros.Children.Add(_cbEjercicio);

        _cbPeriodo = new ComboBox { Width = 112, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        _cbPeriodo.SetValue(AutomationProperties.NameProperty, "Filtro global: período");
        for (int m = 1; m <= 12; m++) _cbPeriodo.Items.Add(ProveedorAnaliticoSql.NombreMes(m));
        _cbPeriodo.SelectedIndex = Math.Clamp(p.PeriodoPorDefecto, 1, 12) - 1;
        filaFiltros.Children.Add(new TextBlock { Text = "Período", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8, Margin = new Thickness(10, 0, 4, 0) });
        filaFiltros.Children.Add(_cbPeriodo);

        // MISIÓN 015.1 §6.1: estado de cierre del PERÍODO consultado (explícito, persistente por entidad, ejercicio y mes).
        // Un saldo ≠ 0 en un período ABIERTO es una desviación provisional, no un incumplimiento definitivo.
        // Fila propia bajo los filtros globales: en pantallas estrechas (1024 px) los controles deben seguir visibles.
        var filaEstado = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        spFiltros.Children.Add(filaEstado);
        var estadosPeriodo = new[] { DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado };
        _cbEstadoPeriodo = new ComboBox { Width = 104, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        _cbEstadoPeriodo.SetValue(AutomationProperties.NameProperty, "Estado del período contable");
        _cbEstadoPeriodo.SetValue(AutomationProperties.AutomationIdProperty, "cmb-estado-periodo");
        foreach (var e in estadosPeriodo) _cbEstadoPeriodo.Items.Add(e.Etiqueta());
        _cbEstadoPeriodo.SelectedIndex = 0;
        _cbEstadoPeriodo.ToolTip = "Condición de cierre del ejercicio y el mes consultados (p. ej. noviembre de 2026). «Sin definir»: los controles no emiten dictamen definitivo. No cambia ningún importe.";
        filaEstado.Children.Add(new TextBlock { Text = "Estado del período", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8, Margin = new Thickness(10, 0, 4, 0) });
        filaEstado.Children.Add(_cbEstadoPeriodo);
        _cbEstadoPeriodo.SelectionChanged += async (_, _) => await CambiarEstadoPeriodoAsync();

        // Cierre ANUAL explícito del ejercicio: para los controles con frecuencia anual. Nunca se deduce de diciembre.
        _cbCierreAnual = new ComboBox { Width = 104, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        _cbCierreAnual.SetValue(AutomationProperties.NameProperty, "Cierre anual del ejercicio");
        _cbCierreAnual.SetValue(AutomationProperties.AutomationIdProperty, "cmb-cierre-anual");
        foreach (var e in estadosPeriodo) _cbCierreAnual.Items.Add(e.Etiqueta());
        _cbCierreAnual.SelectedIndex = 0;
        _cbCierreAnual.ToolTip = "Condición del cierre anual del ejercicio consultado (controles de frecuencia anual). «Sin definir»: sin dictamen definitivo.";
        filaEstado.Children.Add(new TextBlock { Text = "Cierre anual", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8, Margin = new Thickness(10, 0, 4, 0) });
        filaEstado.Children.Add(_cbCierreAnual);
        _cbCierreAnual.SelectionChanged += async (_, _) => await CambiarCierreAnualAsync();

        // Aplica el estado del período consultado a TODO el ejercicio (los doce meses): «enero…diciembre cerrados».
        var btnTodoEjercicio = new Button { Content = "Todo el ejercicio", FontSize = 11, Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        btnTodoEjercicio.SetValue(AutomationProperties.NameProperty, "Aplicar el estado del período a todo el ejercicio");
        btnTodoEjercicio.SetValue(AutomationProperties.AutomationIdProperty, "btn-estado-todo-ejercicio");
        btnTodoEjercicio.ToolTip = "Declara el mismo estado para los doce meses del ejercicio consultado (no altera el cierre anual declarado).";
        btnTodoEjercicio.Click += async (_, _) => await AplicarEstadoTodoElEjercicioAsync();
        filaEstado.Children.Add(btnTodoEjercicio);

        _filtroCentros = new FiltroMultiSeleccionControl
        {
            Etiqueta = "Centro de costo",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };
        _filtroCentros.SetValue(AutomationProperties.NameProperty, "Filtro global: centro de costo");
        filaFiltros.Children.Add(_filtroCentros);

        _cbMoneda = new ComboBox { Width = 90, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        _cbMoneda.SetValue(AutomationProperties.NameProperty, "Filtro global: moneda");
        filaFiltros.Children.Add(new TextBlock { Text = "Moneda", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8, Margin = new Thickness(10, 0, 4, 0) });
        filaFiltros.Children.Add(_cbMoneda);

        _btnAplicar = new Button { Content = "Aplicar filtros", Padding = new Thickness(10, 4, 10, 4), FontWeight = FontWeights.SemiBold, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsEnabled = false };
        _btnAplicar.SetValue(AutomationProperties.NameProperty, "Aplicar filtros del dashboard");
        _btnAplicar.Click += (_, _) => _ = AplicarFiltrosAsync();
        filaFiltros.Children.Add(_btnAplicar);
        _btnDescartar = new Button { Content = "Descartar cambios", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        _btnDescartar.SetValue(AutomationProperties.NameProperty, "Descartar cambios de filtros sin aplicar");
        _btnDescartar.Click += (_, _) => DescartarCambiosFiltros();
        filaFiltros.Children.Add(_btnDescartar);

        // chips de filtros activos con limpieza individual (misión §4.2)
        var filaChips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
        spFiltros.Children.Add(filaChips);
        filaChips.Children.Add(new TextBlock { Text = "Activos:", FontSize = 10.5, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _chipsFiltros = new WrapPanel();
        filaChips.Children.Add(_chipsFiltros);

        // ── fila 2: barra de estado ──
        var barra = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        _txtActualizado = new TextBlock { FontSize = 10.5, Opacity = 0.7, TextWrapping = TextWrapping.Wrap };
        barra.Children.Add(_txtActualizado);
        vista.Children.Add(barra);
        Grid.SetRow(barra, 2);

        // ── fila 3: cuadrícula de widgets (composición de la plantilla) ──
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 4, 0) };
        _gridWidgets = new Grid();
        for (int c = 0; c < 12; c++) _gridWidgets.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 72 });
        scroll.Content = _gridWidgets;
        vista.Children.Add(scroll);
        Grid.SetRow(scroll, 3);

        ConstruirWidgets();

        // catálogos desde SQL (misión §10 — nunca hardcodeado)
        var prov = Proveedor;
        if (prov != null)
        {
            try
            {
                var ejercicios = await prov.CatalogoEjerciciosAsync(CancellationToken.None);
                foreach (var e in ejercicios) _cbEjercicio.Items.Add(e);
                var idx = ejercicios.IndexOf(p.EjercicioPorDefecto);
                _cbEjercicio.SelectedIndex = idx >= 0 ? idx : 0;

                var monedas = await prov.CatalogoDistintoAsync("dbo.AsaldoCtacentro", "Moneda", 20, CancellationToken.None);
                foreach (var m2 in monedas) _cbMoneda.Items.Add(m2);
                if (monedas.Count == 1)
                {
                    // una sola moneda en la fuente: se muestra deshabilitada con su valor (no filtro decorativo activo)
                    _cbMoneda.SelectedIndex = 0;
                    _cbMoneda.IsEnabled = false;
                    _cbMoneda.ToolTip = "La fuente solo contiene esta moneda (filtro sin efecto en la práctica).";
                }

                _filtroCentros.CargarCatalogo = async ct =>
                {
                    var pagina = await prov.BuscarCentrosCostoAsync("", 500, ct);
                    return pagina.Valores;
                };
                _filtroCentros.Buscar = async (q, limite, ct) =>
                {
                    var pagina = await prov.BuscarCentrosCostoAsync(q, limite, ct);
                    return (pagina.Valores, pagina.TotalCoincidencias);
                };
            }
            catch (Exception ex) { Notificar("No se pudo cargar un catálogo de filtros: " + ex.Message, "error"); }
        }

        // cambios de filtros → estado «modificado» (aplicación explícita, misión §4.2)
        _cbEjercicio.SelectionChanged += (_, _) => MarcarFiltrosModificados();
        _cbPeriodo.SelectionChanged += (_, _) => MarcarFiltrosModificados();
        _cbMoneda.SelectionChanged += (_, _) => MarcarFiltrosModificados();
        _filtroCentros.SeleccionCambio += MarcarFiltrosModificados;

        _filtrosAplicados.Ejercicio = _cbEjercicio.SelectedItem is int e2 ? e2 : p.EjercicioPorDefecto;
        _filtrosAplicados.Periodo = _cbPeriodo.SelectedIndex + 1;
        _filtrosAplicados.Centros = new List<string>();
        _filtrosAplicados.Moneda = _cbMoneda.SelectedItem as string;
        ActualizarChips();

        await RefrescarAsync();
    }

    private void MarcarFiltrosModificados()
    {
        if (_vista is null || _btnAplicar is null) return;
        _btnAplicar.IsEnabled = true;
        _btnDescartar!.Visibility = Visibility.Visible;
        _txtActualizado!.Text = "Filtros modificados — aún sin aplicar.";
    }

    private void DescartarCambiosFiltros()
    {
        if (_vista is null) return;
        // restaura los controles al último estado aplicado (misión §4.2 «cancelar cambios»)
        if (_cbEjercicio!.Items.Contains(_filtrosAplicados.Ejercicio)) _cbEjercicio.SelectedItem = _filtrosAplicados.Ejercicio;
        _cbPeriodo!.SelectedIndex = Math.Clamp(_filtrosAplicados.Periodo, 1, 12) - 1;
        if (_filtrosAplicados.Moneda is { Length: > 0 } && _cbMoneda!.Items.Contains(_filtrosAplicados.Moneda))
            _cbMoneda.SelectedItem = _filtrosAplicados.Moneda;
        _filtroCentros!.FijarSeleccion(_filtrosAplicados.Centros);
        _btnAplicar!.IsEnabled = false;
        _btnDescartar!.Visibility = Visibility.Collapsed;
        _txtActualizado!.Text = "Cambios de filtros descartados.";
    }

    private async Task AplicarFiltrosAsync()
    {
        _filtrosAplicados.Ejercicio = _cbEjercicio?.SelectedItem is int e ? e : _filtrosAplicados.Ejercicio;
        _filtrosAplicados.Periodo = _cbPeriodo?.SelectedIndex + 1 ?? _filtrosAplicados.Periodo;
        _filtrosAplicados.Centros = _filtroCentros?.Seleccion.ToList() ?? new List<string>();
        _filtrosAplicados.Moneda = _cbMoneda?.IsEnabled == true ? _cbMoneda.SelectedItem as string : null;
        _btnAplicar!.IsEnabled = false;
        _btnDescartar!.Visibility = Visibility.Collapsed;
        ActualizarChips();
        await RefrescarAsync();
    }

    private void ActualizarChips()
    {
        if (_chipsFiltros is null) return;
        _chipsFiltros.Children.Clear();
        void Chip(string texto, Action? alQuitar = null)
        {
            var b = new Button
            {
                Content = texto + (alQuitar != null ? "  ✕" : ""),
                FontSize = 10,
                Padding = new Thickness(7, 1, 7, 1),
                Margin = new Thickness(0, 0, 6, 3),
                Background = TryFindResource("AccentFillColorTertiaryBrush") as Brush,
                BorderThickness = new Thickness(0),
            };
            if (alQuitar != null) b.Click += (_, _) => alQuitar();
            _chipsFiltros.Children.Add(b);
        }
        Chip($"ejercicio {_filtrosAplicados.Ejercicio}");
        Chip($"período {ProveedorAnaliticoSql.NombreMes(_filtrosAplicados.Periodo)}");
        foreach (var c in _filtrosAplicados.Centros)
        {
            var centro = c;
            Chip($"centro {c}", () => { _filtrosAplicados.Centros.Remove(centro); _ = AplicarFiltrosAsync(); });
        }
        if (_filtrosAplicados.Moneda is { Length: > 0 })
        {
            var mon = _filtrosAplicados.Moneda;
            Chip($"moneda {mon}", () => { _filtrosAplicados.Moneda = null; _ = AplicarFiltrosAsync(); });
        }
        if (_filtrosAplicados.Centros.Count == 0 && _filtrosAplicados.Moneda is null or { Length: 0 })
            _chipsFiltros.Children.Add(new TextBlock { Text = "solo ejercicio y período", FontSize = 10.5, Opacity = 0.55, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) });
    }

    private int EjercicioSeleccionado => _filtrosAplicados.Ejercicio != 0 ? _filtrosAplicados.Ejercicio : (_plantillaActiva?.EjercicioPorDefecto ?? 2026);
    private int PeriodoSeleccionado => _filtrosAplicados.Periodo != 0 ? _filtrosAplicados.Periodo : 12;

    /// <summary>Filtros efectivos de un widget: hereda los globales o usa sus centros específicos (P2).</summary>
    private FiltrosAnaliticos FiltrosEfectivos(InstanciaWidget w) =>
        w.Config.HeredaFiltrosGlobales
            ? _filtrosAplicados.Analiticos
            : new FiltrosAnaliticos { CentrosCosto = w.Config.CentrosCostoEspecificos, Moneda = _filtrosAplicados.Moneda };

    private void ConstruirWidgets()
    {
        _gridWidgets!.Children.Clear();
        _gridWidgets.RowDefinitions.Clear();
        _hosts.Clear();
        _datosWidget.Clear();
        if (_plantillaActiva is null) return;

        int filasMax = _plantillaActiva.Widgets.Where(w => w.Visible).DefaultIfEmpty().Max(w => w?.Fila ?? 0) + 1;
        for (int f = 0; f < filasMax; f++)
            _gridWidgets.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        foreach (var w in _plantillaActiva.Widgets.Where(w => w.Visible).OrderBy(w => w.Fila).ThenBy(w => w.Columna))
        {
            var host = CrearHostWidget(w);
            Grid.SetColumn(host, Math.Clamp(w.Columna, 0, 11));
            Grid.SetRow(host, Math.Clamp(w.Fila, 0, filasMax - 1));
            Grid.SetColumnSpan(host, Math.Clamp(w.AnchoColumnas, 1, 12 - Math.Clamp(w.Columna, 0, 11)));
            Grid.SetRowSpan(host, Math.Clamp(w.AltoFilas, 1, 6));
            _gridWidgets.Children.Add(host);
            _hosts[w.Id] = host;
        }
    }

    /// <summary>Host de widget: cabecera con título, procedencia, indicador de filtros
    /// propios y botón de exportación contextual (MISIÓN 013 P3).</summary>
    private Border CrearHostWidget(InstanciaWidget w)
    {
        var border = new Border
        {
            Margin = new Thickness(4),
            Padding = new Thickness(10),
            CornerRadius = new CornerRadius(8),
            Background = TryFindResource("ControlFillColorDefaultBrush") as Brush,
            BorderBrush = TryFindResource("ControlElevationBorderBrush") as Brush,
            BorderThickness = new Thickness(1),
        };
        var sp = new StackPanel();
        border.Child = sp;

        var def = DefinicionesAnaliticas.PorId(w.DefinicionId);
        var cabecera = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };

        var titulo = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(titulo, Dock.Left);
        titulo.Children.Add(new TextBlock { Text = w.Titulo, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        if (def != null)
        {
            titulo.Children.Add(new TextBlock
            {
                Text = " · " + def.Origen,
                FontSize = 9.5, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 1),
                ToolTip = "Definición analítica (regla aprobada, no editable desde la UI): " + def.Regla,
            });
        }
        // indicador honesto de filtros propios (nunca ignorar en silencio, misión §4.2)
        if (!w.Config.HeredaFiltrosGlobales)
        {
            var n = w.Config.CentrosCostoEspecificos?.Count ?? 0;
            var chip = new Border
            {
                Background = TryFindResource("SystemFillColorAttentionBrush") as Brush,
                CornerRadius = new CornerRadius(7), Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Este widget NO hereda los filtros globales: usa sus centros de costo específicos.",
            };
            chip.Child = new TextBlock { Text = $"filtros propios ({n})", FontSize = 9.5 };
            titulo.Children.Add(chip);
        }
        cabecera.Children.Add(titulo);

        var acciones = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(acciones, Dock.Right);
        var btnExportar = new Button { Content = "CSV", Padding = new Thickness(8, 2, 8, 2), FontSize = 10.5, ToolTip = "Exportar los datos de este widget con los filtros aplicados" };
        btnExportar.SetValue(AutomationProperties.NameProperty, $"Exportar widget {w.Titulo} a CSV");
        btnExportar.Click += (_, _) => ExportarWidget(w);
        acciones.Children.Add(btnExportar);
        cabecera.Children.Add(acciones);

        sp.Children.Add(cabecera);
        if (!string.IsNullOrEmpty(w.Subtitulo))
            sp.Children.Add(new TextBlock { Text = w.Subtitulo, FontSize = 10.5, Opacity = 0.65, Margin = new Thickness(0, 0, 0, 4) });

        var contenido = new ContentControl { MinHeight = w.Visualizacion == WidgetTipo.KpiTarjeta ? 120 : 190 };
        sp.Children.Add(contenido);
        border.Tag = (w, contenido);
        return border;
    }

    private void SetEstadoWidget(FrameworkElement host, string estado, string? detalle = null)
    {
        var (_, contenido) = ((InstanciaWidget, ContentControl))((Border)host).Tag;
        if (contenido.Content is not StackPanel panel)
        {
            panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            contenido.Content = panel;
        }
        panel.Children.Clear();
        panel.Children.Add(new TextBlock
        {
            Text = detalle is { Length: > 0 } ? $"{estado} — {detalle}" : estado,
            Opacity = 0.75, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5,
        });
    }

    // ───────── recarga coordinada (una consulta por definición Y filtros, cancelable) ─────────

    private void CancelarConsultas()
    {
        try { _cts?.Cancel(); } catch { }
        _cts = new CancellationTokenSource();
    }

    private async Task RefrescarAsync()
    {
        if (_plantillaActiva is null || _vista is null) return;
        _componentesRefrescar = null;
        var prov = Proveedor;
        if (prov is null)
        {
            foreach (var h in _hosts.Values) SetEstadoWidget(h, "Sin conexión SQL activa", "Configure una conexión en el módulo Conexiones; no se muestran datos ficticios.");
            _txtActualizado!.Text = "Sin conexión SQL activa.";
            return;
        }

        CancelarConsultas();
        var ct = _cts!.Token;
        _cache.Clear();
        foreach (var h in _hosts.Values) SetEstadoWidget(h, "Cargando…");
        var sw = Stopwatch.StartNew();
        int consultas = 0;

        try
        {
            var ej = EjercicioSeleccionado;
            var per = PeriodoSeleccionado;

            // MISIÓN 014: modelo contable compartido por los componentes del catálogo
            // (UNA consulta agregada para todos los KPI/cuadres/jerarquía del dashboard)
            _modelosComponentes.Clear();
            _componentesRefrescar = null;
            var clavesComponentes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var w in _plantillaActiva.Widgets.Where(x => x.Visible && x.ComponenteId is { Length: > 0 }))
            {
                var claveModelo = FiltrosEfectivos(w).Resumen();
                if (!clavesComponentes.Add(claveModelo)) continue;
                _motorContableSql ??= new DataExtractor.Core.Contabilidad.MotorContableSql(AppState.Instance.CadenaConexionActiva!);
                var modelo = await _motorContableSql.CargarAsync(FiltrosEfectivos(w), ct);
                modelo.InicioHistoricoConfigurado = _configContable.InicioHistorico(ClaveEntidad); // MISIÓN 015.1: mismo inicio efectivo que el proveedor SQL
                _modelosComponentes[claveModelo] = modelo;
                consultas++;
                if (modelo.RegistrosIgnorados > 0)
                    Notificar($"Atención: {modelo.RegistrosIgnorados} filas de la fuente no se pudieron interpretar (año no numérico o cuenta vacía) y NO forman parte de los cálculos.", "aviso");
            }

            // una consulta por (definición, filtros efectivos): los widgets que heredan
            // comparten resultado; los de filtros propios consultan aparte (misión §8/§25)
            var clavesUnicas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var w in _plantillaActiva.Widgets.Where(x => x.Visible))
            {
                var clave = w.DefinicionId + "|" + FiltrosEfectivos(w).Resumen();
                if (clavesUnicas.Add(clave))
                {
                    if (ct.IsCancellationRequested) return;
                    var cache = new ProveedorCache();
                    var f = FiltrosEfectivos(w);
                    switch (w.DefinicionId)
                    {
                        case "ventas-900":
                        case "salarios-50":
                            cache.Serie = await prov.SerieMensualAsync(w.DefinicionId, ej, ct, f); consultas++;
                            break;
                        case "control-700-731":
                            cache.Matriz = await prov.MatrizControlAsync(ej, ct, f); consultas++;
                            break;
                        case "saldo-731":
                            cache.Saldo = await prov.SaldoAcumulado731Async(ej, per, ct, f); consultas++;
                            break;
                        case "nominales-800-900":
                            cache.Desglose = await prov.DesgloseNominalesAsync(ej, null, ct, f); consultas++;
                            break;
                    }
                    _cache[clave] = cache;
                }
            }

            foreach (var w in _plantillaActiva.Widgets.Where(x => x.Visible))
            {
                if (!_hosts.TryGetValue(w.Id, out var host)) continue;
                if (ct.IsCancellationRequested) return;
                try { RenderizarWidget(w, host, prov, ct); }
                catch (Exception ex) { SetEstadoWidget(host, "Error al representar", ex.Message); }
            }

            sw.Stop();
            var resumenFiltros = _filtrosAplicados.Resumen();
            _txtActualizado!.Text = $"Última actualización: {DateTime.Now:HH:mm:ss} · ejercicio {EjercicioSeleccionado}, período {ProveedorAnaliticoSql.NombreMes(PeriodoSeleccionado)}"
                + (resumenFiltros.Length > 0 ? " · " + resumenFiltros : "")
                + $" · {consultas} consultas SQL en {sw.Elapsed.TotalMilliseconds:0} ms (compartidas entre widgets con los mismos filtros)"
                // MISIÓN 015.1: un problema del archivo de configuración local se informa, nunca se oculta
                + (_configContable.UltimoError is { } errCfg ? " · ⚠ " + errCfg : "");
            SincronizarSelectorEstadoPeriodo(); // MISIÓN 015.1: el selector refleja el estado guardado del ejercicio consultado
        }
        catch (OperationCanceledException) { /* recarga sustituida por otra más reciente */ }
        catch (Exception ex)
        {
            Notificar("Error al actualizar el dashboard: " + ex.Message, "error");
            foreach (var h in _hosts.Values) SetEstadoWidget(h, "Error", ex.Message);
        }
    }

    // ═════════════════ COMPONENTES DEL CATÁLOGO (MISIÓN 014 §9) ═════════════════

    /// <summary>Renderiza un widget de componente: KPI (tarjeta con variación) o Cuadre
    /// (estado con severidad; evaluación individual cuando el modo lo exige, §7.2).</summary>
    private void RenderizarComponente(InstanciaWidget w, ContentControl contenido)
    {
        _componentesRefrescar ??= _catalogoComponentes.Listar(); // una sola lectura del catálogo por refresco (MISIÓN 015)
        var comp = _componentesRefrescar.FirstOrDefault(c => c.Id == w.ComponenteId);
        if (comp is null)
        {
            contenido.Content = new TextBlock { Text = "Componente no encontrado en el catálogo (puede haber sido eliminado).", Opacity = 0.7, TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
            return;
        }
        if (!comp.Activo)
        {
            contenido.Content = new TextBlock { Text = "Componente inactivo.", Opacity = 0.7, FontSize = 11.5 };
            return;
        }
        if (!_modelosComponentes.TryGetValue(FiltrosEfectivos(w).Resumen(), out var _datosContables))
        {
            contenido.Content = new TextBlock { Text = "Sin datos contables cargados (conexión).", Opacity = 0.7, FontSize = 11.5 };
            return;
        }
        var sp = new StackPanel();
        var ver = new Button { Content = "Ver detalle →", Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 3, 8, 3), FontSize = 10.5 };
        ver.SetValue(AutomationProperties.NameProperty, $"Abrir detalle del componente {comp.Nombre}");
        var widgetDetalle = w;
        ver.Click += (_, _) => AbrirDetalleComponente(comp, widgetDetalle);

        if (comp.Tipo == DataExtractor.Core.Contabilidad.TipoComponente.Kpi)
        {
            var r = _evaluadorComponentes.EvaluarKpi(comp, _datosContables, EjercicioSeleccionado, PeriodoSeleccionado);
            if (r.Error != null)
            {
                contenido.Content = new TextBlock { Text = "Error: " + r.Error, Opacity = 0.7 };
                return;
            }
            // MISIÓN 015: sin registros considerados NO se muestra un 0,00 fabricado — se distingue «sin datos».
            var sinDatos = r.Valor is null;
            sp.Children.Add(new TextBlock
            {
                Text = sinDatos ? "Sin datos" : r.Valor!.Value.ToString("N2", CultureInfo.CurrentCulture),
                FontSize = sinDatos ? 20 : 26, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 2), TextTrimming = TextTrimming.CharacterEllipsis,
            });
            sp.Children.Add(new TextBlock { Text = sinDatos
                ? $"No hay registros de «{(comp.CuentaKpi is null ? "" : comp.CuentaKpi.Prefijo.Trim() + (comp.CuentaKpi.TodasLasSubcuentas ? "*" : ""))}» hasta {ProveedorAnaliticoSql.NombreMes(PeriodoSeleccionado)} {EjercicioSeleccionado} con los filtros aplicados"
                : $"Valor a {ProveedorAnaliticoSql.NombreMes(PeriodoSeleccionado)} {EjercicioSeleccionado} · {r.RegistrosConsiderados:N0} registros considerados",
                FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock
            {
                Text = r.VariacionAbsoluta is { } v ? $"Variación: {v.ToString("N2", CultureInfo.CurrentCulture)} ({r.VariacionPorcentual:0.##}%)" : "Variación: sin base anterior con datos",
                FontSize = 11, Opacity = 0.75,
            });
            if (r.VariacionAbsoluta is { } v2 && v2 < 0)
                ((TextBlock)sp.Children[^1]).Foreground = new SolidColorBrush(Color.FromRgb(196, 43, 28));
        }
        else if (comp.ModoCuentaIndividual)
        {
            // §7.2: cada cuenta por separado, incumplidas visibles sin saturar
            var estadoPeriodo = EstadoPeriodoSeleccionado;
            var rs = _evaluadorComponentes.EvaluarCuadreIndividual(comp, _datosContables, EjercicioSeleccionado, PeriodoSeleccionado, estadoPeriodo, EstadoAnualSeleccionado);
            // MISIÓN 015.1: la condición depende del estado del período; los importes son los mismos en cualquier caso.
            var incumplen = rs.Where(x => x.Resultado.Estado is DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple or DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional).ToList();
            var sinDatos = rs.Count(x => x.Resultado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DatosInsuficientes);
            var sinDictamen = rs.Count(x => x.Resultado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion);
            var cumplen = rs.Count - sinDatos - incumplen.Count - sinDictamen;
            var resumen = estadoPeriodo switch
            {
                DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado => $"{cumplen}/{rs.Count} cuentas cumplen · {incumplen.Count} incumplen",
                DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto => $"{cumplen}/{rs.Count} cuentas dentro de tolerancia (provisional) · {incumplen.Count} desviaciones provisionales",
                _ => $"{sinDictamen}/{rs.Count} cuentas sin dictamen (estado del período sin definir)",
            };
            var tb = new TextBlock
            {
                Text = resumen + (sinDatos > 0 ? $" · {sinDatos} sin datos" : ""),
                FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 2), TextWrapping = TextWrapping.Wrap,
                Foreground = ColorEstado(estadoPeriodo, incumplen.Count == 0 && sinDictamen == 0),
            };
            sp.Children.Add(tb);
            sp.Children.Add(new TextBlock { Text = $"Período {estadoPeriodo.Etiqueta().ToLowerInvariant()} · los importes no dependen del estado", FontSize = 10.5, Opacity = 0.65, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = $"Cuentas {comp.RangoDesde}–{comp.RangoHasta} evaluadas individualmente al cierre de {ProveedorAnaliticoSql.NombreMes(PeriodoSeleccionado)}", FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
            if (incumplen.Count > 0)
                sp.Children.Add(new TextBlock
                {
                    Text = (estadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto ? "Desviaciones provisionales: " : "Incumplen: ") + string.Join(", ", incumplen.Select(x => $"{x.Cuenta} ({x.Resultado.Obtenido:N2})")),
                    FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(196, 43, 28)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0),
                });
            sp.Children.Add(new TextBlock { Text = $"Severidad {comp.Severidad} · tolerancia {comp.Tolerancia:0.##}", FontSize = 10.5, Opacity = 0.65 });
        }
        else
        {
            var r = _evaluadorComponentes.EvaluarCuadre(comp, _datosContables, EjercicioSeleccionado, PeriodoSeleccionado, EstadoPeriodoSeleccionado, EstadoAnualSeleccionado);
            var color = ColorEstado(r.EstadoPeriodo, r.Estado is DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple or DataExtractor.Core.Contabilidad.EstadoCuadre.CumpleProvisional);
            sp.Children.Add(new TextBlock { Text = EtiquetaEstado(r.Estado), FontSize = r.Estado is DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple or DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple ? 24 : 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 2), Foreground = color, TextWrapping = TextWrapping.Wrap });
            if (r.Estado is DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional or DataExtractor.Core.Contabilidad.EstadoCuadre.CumpleProvisional or DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion)
                sp.Children.Add(new TextBlock
                {
                    Text = r.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional
                        ? $"Desviación pendiente de cierre: el período está ABIERTO y la diferencia puede corregirse antes del cierre. Al cerrarlo, el control se evalúa de forma definitiva."
                        : r.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.CumpleProvisional
                            ? "Dentro de tolerancia al corte de un período abierto: situación provisional, no un cumplimiento definitivo."
                            : "La condición de cierre del ejercicio no está definida (selector «Estado del período»): no se emite dictamen definitivo. Los importes y la diferencia son los calculados.",
                    FontSize = 10.5, Opacity = 0.8, TextWrapping = TextWrapping.Wrap,
                });
            if (r.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DatosInsuficientes)
                sp.Children.Add(new TextBlock { Text = "Algún operando no tiene registros en el período: la relación no puede evaluarse (no es un cumplimiento ni un incumplimiento).", FontSize = 10.5, Opacity = 0.8, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = $"esperado {r.Esperado:N2} · obtenido {r.Obtenido:N2} · diferencia {r.Diferencia:N2} (tolerancia {comp.Tolerancia:0.##})", FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
            if (r.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.NoAplicable && r.Error != null)
                sp.Children.Add(new TextBlock { Text = r.Error, FontSize = 10.5, Opacity = 0.8, TextWrapping = TextWrapping.Wrap });
            if (r.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.ErrorCalculo && r.Error != null)
                sp.Children.Add(new TextBlock { Text = r.Error, FontSize = 10.5, Foreground = Brushes.IndianRed, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = $"Severidad {comp.Severidad} · {comp.Frecuencia}", FontSize = 10.5, Opacity = 0.65 });
        }
        sp.Children.Add(ver);
        contenido.Content = sp;
    }

    /// <summary>Color según el estado del período: cerrado = definitivo (verde/rojo); abierto = provisional (ámbar);
    /// sin definir = neutro (sin dictamen).</summary>
    private Brush? ColorEstado(DataExtractor.Core.Contabilidad.EstadoPeriodo periodo, bool favorable)
    {
        if (periodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado)
            return favorable ? (Brush?)TryFindResource("SystemFillColorSuccessBrush") : new SolidColorBrush(Color.FromRgb(196, 43, 28));
        if (periodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto)
            return (Brush?)TryFindResource("SystemFillColorCautionBrush") ?? (Brush?)TryFindResource("TextFillColorSecondaryBrush");
        return (Brush?)TryFindResource("TextFillColorSecondaryBrush");
    }

    /// <summary>Persiste el estado del período consultado (ejercicio, mes) y reevalúa los controles. Nunca toca importes ni datos.</summary>
    private async Task CambiarEstadoPeriodoAsync()
    {
        if (_fijandoEstadoPeriodo || _cbEstadoPeriodo is null || _cbEstadoPeriodo.SelectedIndex < 0) return;
        var estado = (DataExtractor.Core.Contabilidad.EstadoPeriodo)_cbEstadoPeriodo.SelectedIndex;
        if (ClaveEntidad.Length == 0) { Notificar("No hay un perfil de conexión activo: el estado del período no se puede guardar.", "aviso"); return; }
        try { _configContable.FijarEstadoPeriodo(ClaveEntidad, EjercicioSeleccionado, PeriodoSeleccionado, estado); }
        catch (Exception ex) { Notificar("No se pudo guardar el estado del período: " + ex.Message, "error"); return; }
        Notificar(estado == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido
            ? $"{NombrePeriodoConsultado}: estado sin definir. Los controles no emiten dictamen definitivo."
            : $"{NombrePeriodoConsultado}: período {estado.Etiqueta().ToLowerInvariant()}. Los controles se reevalúan; los importes no cambian.");
        await RefrescarAsync();
    }

    /// <summary>Persiste el cierre anual declarado del ejercicio consultado y reevalúa los controles anuales.</summary>
    private async Task CambiarCierreAnualAsync()
    {
        if (_fijandoEstadoPeriodo || _cbCierreAnual is null || _cbCierreAnual.SelectedIndex < 0) return;
        var estado = (DataExtractor.Core.Contabilidad.EstadoPeriodo)_cbCierreAnual.SelectedIndex;
        if (ClaveEntidad.Length == 0) { Notificar("No hay un perfil de conexión activo: el cierre anual no se puede guardar.", "aviso"); return; }
        try { _configContable.FijarCierreAnual(ClaveEntidad, EjercicioSeleccionado, estado); }
        catch (Exception ex) { Notificar("No se pudo guardar el cierre anual: " + ex.Message, "error"); return; }
        Notificar(estado == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido
            ? $"Ejercicio {EjercicioSeleccionado}: cierre anual sin definir."
            : $"Ejercicio {EjercicioSeleccionado}: cierre anual {estado.Etiqueta().ToLowerInvariant()}. Los controles anuales se reevalúan; los importes no cambian.");
        await RefrescarAsync();
    }

    /// <summary>Declara el estado actual del período para los doce meses del ejercicio consultado (entrada única).</summary>
    private async Task AplicarEstadoTodoElEjercicioAsync()
    {
        if (ClaveEntidad.Length == 0) { Notificar("No hay un perfil de conexión activo: el estado del período no se puede guardar.", "aviso"); return; }
        var estado = EstadoPeriodoSeleccionado;
        try { _configContable.FijarEstadoEjercicio(ClaveEntidad, EjercicioSeleccionado, estado); }
        catch (Exception ex) { Notificar("No se pudo guardar el estado del ejercicio: " + ex.Message, "error"); return; }
        Notificar(estado == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido
            ? $"Ejercicio {EjercicioSeleccionado}: los doce meses quedan sin definir."
            : $"Ejercicio {EjercicioSeleccionado}: los doce meses declarados «{estado.Etiqueta().ToLowerInvariant()}».");
        await RefrescarAsync();
    }

    private string NombrePeriodoConsultado =>
        $"{ProveedorAnaliticoSql.NombreMes(PeriodoSeleccionado).ToLowerInvariant()} de {EjercicioSeleccionado}";

    private void AbrirCatalogoComponentes()
    {
        var vista = new CatalogoComponentesView(
            VolverADesdeDetalle,
            comp =>
            {
                // añade el componente como widget del dashboard actual (misión §8.10)
                if (_plantillaActiva is null) return;
                var destino = _plantillaActiva;
                try
                {
                    if (destino.EsSistema)
                    {
                        destino = destino.Clonar(Guid.NewGuid().ToString("N"), destino.Nombre + " (copia)", "Personal");
                        _store.Guardar(destino);
                        _plantillaActiva = destino;
                    }
                destino.Widgets.Add(new InstanciaWidget
                {
                    DefinicionId = "componente",
                    ComponenteId = comp.Id,
                    Visualizacion = WidgetTipo.Tabla,
                    Titulo = comp.Nombre,
                    Subtitulo = comp.Tipo == DataExtractor.Core.Contabilidad.TipoComponente.Kpi ? "KPI del catálogo" : "Cuadre del catálogo",
                    Columna = 0,
                    Fila = destino.Widgets.Count == 0 ? 0 : destino.Widgets.Max(x => x.Fila) + 1,
                    AnchoColumnas = comp.Tipo == DataExtractor.Core.Contabilidad.TipoComponente.Kpi ? 3 : 6,
                    AltoFilas = 1,
                });
                _store.Guardar(destino);
                Notificar($"Componente «{comp.Nombre}» añadido al dashboard como widget.");
                AbrirPlantilla(destino);
                }
                catch (Exception ex) { Notificar("No se pudo añadir el componente al dashboard: " + ex.Message, "error"); }
            });
        Raiz.Children.Clear();
        Raiz.Children.Add(vista);
    }

    private void AbrirDetalleComponente(DataExtractor.Core.Contabilidad.ComponenteAnalitico comp, InstanciaWidget? widget = null)
    {
        var claveModelo = widget is null ? _filtrosAplicados.Analiticos.Resumen() : FiltrosEfectivos(widget).Resumen();
        if (!_modelosComponentes.TryGetValue(claveModelo, out var modeloDetalle) || _motorContableSql is null) { Notificar("El detalle requiere el modelo contable cargado (conexión).", "aviso"); return; }
        _detalle?.Detener();
        _detalleComponente?.Dispose();
        _detalleComponente = new DetalleComponenteView(comp, EjercicioSeleccionado, PeriodoSeleccionado, modeloDetalle, _motorContableSql, VolverADesdeDetalle, EstadoPeriodoSeleccionado)
        { Margin = new Thickness(0) };
        Raiz.Children.Clear();
        Raiz.Children.Add(_detalleComponente);
    }

    private ProveedorCache CacheDe(InstanciaWidget w) =>
        _cache.TryGetValue(w.DefinicionId + "|" + FiltrosEfectivos(w).Resumen(), out var c) ? c : new ProveedorCache();

    private void RenderizarWidget(InstanciaWidget w, FrameworkElement host, ProveedorAnaliticoSql prov, CancellationToken ct)
    {
        var (_, contenido) = ((InstanciaWidget, ContentControl))((Border)host).Tag;

        // MISIÓN 014 §9: widget de COMPONENTE del catálogo unificado (KPI o Cuadre)
        if (w.ComponenteId is { Length: > 0 })
        {
            RenderizarComponente(w, contenido);
            return;
        }

        var cache = CacheDe(w);

        switch (w.Visualizacion)
        {
            case WidgetTipo.KpiTarjeta:
            {
                var panel = ConstruirKpi(w, cache, out var datos);
                contenido.Content = panel;
                _datosWidget[w.Id] = (datos, "kpi");
                break;
            }

            case WidgetTipo.GraficoColumnas or WidgetTipo.GraficoLineas:
            {
                if (cache.Serie is null) { SetEstadoWidget(host, "Esta definición no publica serie mensual"); return; }
                if (cache.Serie.Error is not null) { SetEstadoWidget(host, "Error de datos", cache.Serie.Error); return; }
                var g = new GraficoSerieControl
                {
                    Puntos = cache.Serie.Puntos,
                    Tipo = w.Visualizacion == WidgetTipo.GraficoLineas ? GraficoSerieControl.TipoSerie.Lineas : GraficoSerieControl.TipoSerie.Columnas,
                    Decimales = w.Config.Decimales,
                    EtiquetasVisibles = w.Config.Etiquetas,
                    UmbralMin = w.Config.UmbralMin,
                    UmbralMax = w.Config.UmbralMax,
                    UmbralDentro = w.Config.UmbralDentro,
                    Height = 220,
                    MinHeight = 180,
                };
                g.SetValue(AutomationProperties.NameProperty, $"{w.Titulo}: gráfico mensual del ejercicio {EjercicioSeleccionado}");
                g.MesConfirmado += mes => AbrirDetalle(w, mes, null, null);
                contenido.Content = g;
                _datosWidget[w.Id] = (cache.Serie, "serie");
                break;
            }

            case WidgetTipo.Matriz:
            {
                if (cache.Matriz is null) { SetEstadoWidget(host, "Esta definición no publica matriz"); return; }
                if (cache.Matriz.Error is not null) { SetEstadoWidget(host, "Error de datos", cache.Matriz.Error); return; }
                var m = new MatrizControlGrid { Resultado = cache.Matriz, Decimales = w.Config.Decimales, MinHeight = 260, Height = 320 };
                var widgetMatriz = w;
                m.CeldaActivada += (cta, mes) => AbrirDetalle(widgetMatriz, mes, cta, null);
                contenido.Content = m;
                _datosWidget[w.Id] = (cache.Matriz, "matriz");
                break;
            }

            case WidgetTipo.Tabla:
            {
                var filas = cache.Desglose;
                if (filas is null) { SetEstadoWidget(host, "Esta definición no publica desglose tabular"); return; }
                var lv = new ListView { MaxHeight = 320, MinHeight = 200 };
                lv.SetValue(AutomationProperties.NameProperty, w.Titulo + ": tabla de desglose");
                var gv = new GridView();
                gv.Columns.Add(new GridViewColumn { Header = "Código", DisplayMemberBinding = new Binding("Codigo"), Width = 80 });
                gv.Columns.Add(new GridViewColumn { Header = "Descripción", DisplayMemberBinding = new Binding("Descripcion"), Width = 160 });
                gv.Columns.Add(new GridViewColumn { Header = "Registros", DisplayMemberBinding = new Binding("Registros") { StringFormat = "N0" }, Width = 70 });
                gv.Columns.Add(new GridViewColumn { Header = "Acumulado", DisplayMemberBinding = new Binding("Acumulado") { StringFormat = "N" + w.Config.Decimales }, Width = 120 });
                lv.View = gv;
                lv.ItemsSource = filas;
                // MISIÓN 015: localización robusta del contenedor (ascendiendo por el árbol visual).
                lv.MouseDoubleClick += (_, e) =>
                {
                    if (e.OriginalSource is DependencyObject d && DetalleComponenteView.EncontrarPadre<ListViewItem>(d) is { } item && item.DataContext is FilaDesglose f)
                        AbrirDetalle(w, null, f.Codigo.Length <= 3 ? f.Codigo : null, f.Codigo.Length > 3 ? f.Codigo : null);
                };
                contenido.Content = lv;
                _datosWidget[w.Id] = (filas, "desglose");
                break;
            }
        }
    }

    // ───────── exportación contextual por widget (MISIÓN 013 P3, ADR-005) ─────────

    private void ExportarWidget(InstanciaWidget w)
    {
        if (_plantillaActiva is null || !_datosWidget.TryGetValue(w.Id, out var datosWidget)) { Notificar("El widget aún no tiene datos cargados que exportar.", "aviso"); return; }
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"widget_{w.DefinicionId}_{EjercicioSeleccionado}_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            Filter = "CSV (*.csv)|*.csv",
        };
        if (dlg.ShowDialog() != true) return;

        var filtrosTexto = FiltrosEfectivos(w).Resumen();
        var op = new OpcionesCsv();
        try
        {
            string contenido = datosWidget.Tipo switch
            {
                "serie" => ExportadorCsv.SerieACsv((ResultadoSerie)datosWidget.Datos, _plantillaActiva.Nombre, w.Titulo, filtrosTexto, op),
                "matriz" => ExportadorCsv.MatrizACsv((ResultadoMatriz)datosWidget.Datos, _plantillaActiva.Nombre, w.Titulo, filtrosTexto, op),
                "desglose" => ExportadorCsv.DesgloseACsv((List<FilaDesglose>)datosWidget.Datos, _plantillaActiva.Nombre, w.Titulo, EjercicioSeleccionado, filtrosTexto, op),
                "kpi" => ExportarKpi(w, op),
                _ => "",
            };
            if (!w.Config.ExportarContexto)
                contenido = QuitarContexto(contenido);
            File.WriteAllBytes(dlg.FileName, ExportadorCsv.ABytes(contenido, op));
            Notificar($"Widget exportado ({datosWidget.Tipo}): {System.IO.Path.GetFileName(dlg.FileName)}");
        }
        catch (Exception ex)
        {
            Notificar("Error al exportar el widget: " + ex.Message, "error");
        }
    }

    /// <summary>KPI: exporta el resultado subyacente de su definición.</summary>
    private string ExportarKpi(InstanciaWidget w, OpcionesCsv op)
    {
        var cache = CacheDe(w);
        var filtrosTexto = FiltrosEfectivos(w).Resumen();
        if (cache.Serie != null) return ExportadorCsv.SerieACsv(cache.Serie, _plantillaActiva!.Nombre, w.Titulo, filtrosTexto, op);
        if (cache.Saldo != null) return ExportadorCsv.SaldoACsv(cache.Saldo, _plantillaActiva!.Nombre, w.Titulo, filtrosTexto, op);
        if (cache.Matriz != null) return ExportadorCsv.MatrizACsv(cache.Matriz, _plantillaActiva!.Nombre, w.Titulo, filtrosTexto, op);
        if (cache.Desglose != null) return ExportadorCsv.DesgloseACsv(cache.Desglose, _plantillaActiva!.Nombre, w.Titulo, EjercicioSeleccionado, filtrosTexto, op);
        return "";
    }

    private static string QuitarContexto(string csv)
    {
        var lineas = csv.Replace("\r\n", "\n").Split('\n');
        var desde = 0;
        for (int i = 0; i < lineas.Length; i++)
        {
            if (lineas[i].Length == 0 || lineas[i].StartsWith("# ", StringComparison.Ordinal)) { desde = i + 1; continue; }
            break;
        }
        return string.Join("\r\n", lineas.Skip(desde)) + "\r\n";
    }

    // ───────── KPI con umbrales visuales (P2, presentación neutra) ─────────

    private StackPanel ConstruirKpi(InstanciaWidget w, ProveedorCache cache, out object datos)
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Stretch };
        string valorPrincipal, detalle1, detalle2, detalle3;
        string? nota = null;
        datos = cache.Serie ?? (object?)cache.Saldo ?? cache.Matriz ?? (object?)cache.Desglose ?? "";

        switch (w.DefinicionId)
        {
            case "ventas-900":
            case "salarios-50":
            {
                var s = cache.Serie;
                if (s is null || s.Error is not null) { valorPrincipal = "—"; detalle1 = s is null ? "Definición sin serie" : "Error: " + s.Error; detalle2 = detalle3 = "—"; break; }
                if (s.Puntos.All(p => p.Valor is null)) { valorPrincipal = "Sin datos"; detalle1 = "El ejercicio " + s.Ejercicio + " no existe en la fuente (con los filtros activos)"; detalle2 = detalle3 = "—"; break; }
                var total = s.Puntos.Where(p => p.Valor.HasValue).Sum(p => p.Valor!.Value);
                var mes = s.Puntos.FirstOrDefault(p => p.Mes == PeriodoSeleccionado);
                var anterior = s.Puntos.FirstOrDefault(p => p.Mes == PeriodoSeleccionado - 1);
                var acumulado = s.Puntos.Where(p => p.Mes <= PeriodoSeleccionado).Sum(p => p.Valor ?? 0m);
                valorPrincipal = total.ToString("N" + w.Config.Decimales, CultureInfo.CurrentCulture);
                detalle1 = "Total del ejercicio " + s.Ejercicio;
                detalle2 = mes is { Valor: not null }
                    ? $"Período seleccionado ({mes.Etiqueta}): {mes.Valor.Value.ToString("N" + w.Config.Decimales, CultureInfo.CurrentCulture)}"
                    : $"Período seleccionado ({ProveedorAnaliticoSql.NombreMes(PeriodoSeleccionado)}): " + (mes is { Estado: EstadoDato.NoDisponible } ? "sin información disponible" : "sin registros");
                detalle3 = $"Acumulado hasta {ProveedorAnaliticoSql.NombreMes(PeriodoSeleccionado)}: {acumulado.ToString("N" + w.Config.Decimales, CultureInfo.CurrentCulture)}";
                nota = anterior is { Valor: not null } && mes is { Valor: not null }
                    ? $"Variación mensual: {(mes.Valor.Value - anterior.Valor.Value).ToString("N" + w.Config.Decimales, CultureInfo.CurrentCulture)}"
                    : "Variación mensual: sin base de comparación en el mes anterior";
                break;
            }

            case "control-700-731":
            {
                var m = cache.Matriz;
                if (m is null || m.Error is not null) { valorPrincipal = "—"; detalle1 = m is null ? "Definición sin matriz" : "Error: " + m.Error; detalle2 = detalle3 = "—"; break; }
                valorPrincipal = m.Incidencias.ToString("N0", CultureInfo.CurrentCulture);
                detalle1 = "Combinaciones cuenta-período con valor ≠ 0";
                detalle2 = $"Cuentas controladas: {m.Cuentas.Count} × 12 períodos";
                detalle3 = m.Incidencias == 0 ? "Control limpio en el ejercicio " + m.Ejercicio : "Abra la matriz para ver cada incidencia";
                break;
            }

            case "saldo-731":
            {
                var s = cache.Saldo;
                if (s is null || s.Error is not null) { valorPrincipal = "—"; detalle1 = s is null ? "Definición sin saldo" : "Error: " + s.Error; detalle2 = detalle3 = "—"; break; }
                valorPrincipal = (s.AcumuladoDesdeInicio ?? 0m).ToString("N" + w.Config.Decimales, CultureInfo.CurrentCulture);
                detalle1 = "Acumulado desde el inicio (sin reinicio anual)";
                detalle2 = $"Movimiento del período {ProveedorAnaliticoSql.NombreMes(s.Periodo)} {s.Ejercicio}: {(s.MovimientoPeriodo?.ToString("N" + w.Config.Decimales, CultureInfo.CurrentCulture) ?? "sin registros")}";
                detalle3 = $"Fecha de corte: {s.Ejercicio}/{s.Periodo:00} · {s.Subcuentas.Count} subcuentas";
                break;
            }

            default:
                valorPrincipal = "—"; detalle1 = "Definición sin KPI"; detalle2 = detalle3 = "—";
                break;
        }

        var tbValor = new TextBlock { Text = valorPrincipal, FontSize = 26, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 2), TextTrimming = TextTrimming.CharacterEllipsis };
        var colorUmbral = ColorUmbral(ValorUmbral(w, cache), w);
        if (colorUmbral != null)
        {
            tbValor.Foreground = colorUmbral;
            tbValor.ToolTip = $"Umbral visual configurado en el widget ({(w.Config.UmbralDentro ? "resalta dentro del rango" : "resalta fuera del rango")}) — presentación, sin significado contable.";
        }
        if (w.DefinicionId == "control-700-731" && cache.Matriz is { Incidencias: > 0 } && colorUmbral is null)
            tbValor.Foreground = new SolidColorBrush(Color.FromRgb(196, 43, 28));
        sp.Children.Add(tbValor);
        sp.Children.Add(new TextBlock { Text = detalle1, FontSize = 11, Opacity = 0.75 });
        sp.Children.Add(new TextBlock { Text = detalle2, FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = detalle3, FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
        if (nota is not null) sp.Children.Add(new TextBlock { Text = nota, FontSize = 10.5, Opacity = 0.65, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
        var ver = new Button { Content = "Ver detalle y desglose →", Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 3, 8, 3), FontSize = 10.5 };
        ver.SetValue(AutomationProperties.NameProperty, $"Abrir detalle de {w.Titulo}");
        ver.Click += (_, _) => AbrirDetalle(w, null, w.DefinicionId == "saldo-731" ? "731" : null, w.DefinicionId == "salarios-50" ? "50" : null);
        sp.Children.Add(ver);
        return sp;
    }

    private static decimal? ValorUmbral(InstanciaWidget w, ProveedorCache cache) => w.DefinicionId switch
    {
        "control-700-731" => cache.Matriz?.Incidencias,
        "saldo-731" => cache.Saldo?.AcumuladoDesdeInicio,
        _ => cache.Serie is { } s && s.Puntos.Any(p => p.Valor.HasValue) ? s.Puntos.Where(p => p.Valor.HasValue).Sum(p => p.Valor!.Value) : null,
    };

    /// <summary>Color de umbral visual (P2): neutro, sin significado contable atribuido.</summary>
    private static Brush? ColorUmbral(decimal? valor, InstanciaWidget w)
    {
        if (valor is null || (!w.Config.UmbralMin.HasValue && !w.Config.UmbralMax.HasValue)) return null;
        var dentro = (!w.Config.UmbralMin.HasValue || valor >= w.Config.UmbralMin.Value)
                     && (!w.Config.UmbralMax.HasValue || valor <= w.Config.UmbralMax.Value);
        return dentro == w.Config.UmbralDentro ? new SolidColorBrush(Color.FromRgb(196, 43, 28)) : null;
    }

    // ═════════════════ DRILL-DOWN (012 §22; conserva el contexto de filtros — 013 P1 §4.4) ═════════════════

    private void AbrirDetalle(InstanciaWidget w, int? mes, string? prefijoCuenta, string? prefijoSubelemento)
    {
        if (_plantillaActiva is null) return;
        var prov = Proveedor;
        if (prov is null) { Notificar("El detalle requiere conexión SQL activa.", "error"); return; }
        _detalle?.Detener();
        _detalle = new DetalleWidgetView(w.DefinicionId, EjercicioSeleccionado, PeriodoSeleccionado, mes, prefijoCuenta, prefijoSubelemento,
            FiltrosEfectivos(w), _plantillaActiva.Nombre, w.Titulo, prov, VolverADesdeDetalle)
        { Margin = new Thickness(0) };
        Raiz.Children.Clear();
        Raiz.Children.Add(_detalle);
    }

    private void VolverADesdeDetalle()
    {
        if (_vista is null || _plantillaActiva is null) { CargarGaleria(); return; }
        // regreso sin reconsultar: el contexto (filtros + resultados) se conserva en memoria
        Raiz.Children.Clear();
        Raiz.Children.Add(_vista);
    }

    // ═════════════════ EDICIÓN (012 §6.C; madurada en 013 P2) ═════════════════

    private void EntrarEnEdicion()
    {
        if (_plantillaActiva is null) return;
        var objetivo = _plantillaActiva;
        bool esCopia = false;
        if (objetivo.EsSistema)
        {
            objetivo = objetivo.Clonar(Guid.NewGuid().ToString("N"), objetivo.Nombre + " (copia)", "Personal");
            esCopia = true;
        }

        void AlGuardar(PlantillaDashboard guardada)
        {
            _plantillaActiva = guardada;
            CargarGaleria();
            AbrirPlantilla(guardada);
        }
        void AlDescartar() => VolverADesdeDetalle();

        _editor = new DashboardEditorView(objetivo, esCopia, _store, Proveedor, AlGuardar, AlDescartar);
        Raiz.Children.Clear();
        Raiz.Children.Add(_editor);
    }
}
