using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using DataExtractor.Core.Analytics;
using DataExtractor.Core.Dashboards;
using DataExtractor.Platform.Runtime;
using DataExtractor.App.Controls;

namespace DataExtractor.App.Views;

/// <summary>
/// MISIÓN 012 — módulo Dashboards:
///  · Galería de plantillas (sistema + personalizadas) con duplicar/crear/importar/eliminar.
///  · Visor del dashboard con filtros globales (ejercicio, período), recarga
///    coordinada con cancelación, y cuadrícula de widgets definida por la plantilla.
///  · Modo de edición (DashboardEditorView) separado del modo de visualización.
///  · Drill-down (DetalleWidgetView) que conserva el contexto de filtros.
/// Cada definición analítica se consulta UNA vez por actualización y su resultado
/// se comparte entre todos los widgets que la usan (misión §8 — sin duplicar SQL).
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
    private TextBlock? _txtActualizado;
    private Grid? _gridWidgets;
    private readonly Dictionary<string, FrameworkElement> _hosts = new();
    private DashboardEditorView? _editor;
    private DetalleWidgetView? _detalle;

    private sealed class ProveedorCache
    {
        public ResultadoSerie? Serie;
        public ResultadoMatriz? Matriz;
        public ResultadoSaldoAcumulado? Saldo;
        public List<FilaDesglose>? Desglose;
    }

    private ProveedorAnaliticoSql? Proveedor =>
        AppState.Instance.CadenaConexionActiva is { Length: > 0 } cs ? new ProveedorAnaliticoSql(cs) : null;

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
        dock.Children.Add(cab);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _galeriaPanel = new WrapPanel();
        scroll.Content = _galeriaPanel;
        dock.Children.Add(scroll);
        Raiz.Children.Add(dock);

        if (Proveedor is null)
        {
            _galeriaEstado.Text = "Sin conexión SQL activa: configure una conexión en el módulo Conexiones para usar los dashboards (no se muestran datos ficticios).";
            _galeriaEstado.Foreground = TryFindResource("SystemFillColorCautionBrush") as Brush ?? Brushes.DarkGoldenrod;
            _galeriaPanel.IsEnabled = false;
        }
        else
        {
            _galeriaEstado.Text = "Catálogo de plantillas disponible para el servidor conectado.";
        }

        // tarjeta «nueva plantilla vacía»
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
                Geometry = (System.Windows.Media.Geometry)TryFindResource("Icon.Nav.Dashboards"), Width = 16, Height = 16,
                Foreground = TryFindResource("AccentTextFillColorPrimaryBrush") as Brush,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            },
        };
        encabezado.Children.Add(insignia);
        var sp2 = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        sp2.Children.Add(new TextBlock { Text = esNueva ? "Nueva plantilla" : p!.Nombre, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var chip = esNueva ? "crear" : p!.EsSistema ? "Sistema" : p.DerivadaDe is { Length: > 0 } ? "Personalizada (copia)" : "Personalizada";
        sp2.Children.Add(new TextBlock { Text = (esNueva ? "" : p!.Categoria + " · ") + chip, FontSize = 10, Foreground = TryFindResource("AccentTextFillColorPrimaryBrush") as Brush, Opacity = 0.9 });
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
        try
        {
            if (_store.Eliminar(p.Id)) { Notificar($"Plantilla «{p.Nombre}» eliminada."); CargarGaleria(); }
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

        var vista = new Grid();
        _vista = vista;
        vista.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        vista.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        vista.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Raiz.Children.Add(vista);

        // ── cabecera (misión §17) ──
        var cab = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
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

        var filtros = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        _cbEjercicio = new ComboBox { Width = 100, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _cbEjercicio.SetValue(AutomationProperties.NameProperty, "Filtro global: ejercicio");
        _cbPeriodo = new ComboBox { Width = 120, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _cbPeriodo.SetValue(AutomationProperties.NameProperty, "Filtro global: período");
        for (int m = 1; m <= 12; m++) _cbPeriodo.Items.Add(ProveedorAnaliticoSql.NombreMes(m));
        _cbPeriodo.SelectedIndex = Math.Clamp(p.PeriodoPorDefecto, 1, 12) - 1;
        filtros.Children.Add(new TextBlock { Text = "Ejercicio", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Opacity = 0.8 });
        filtros.Children.Add(_cbEjercicio);
        filtros.Children.Add(new TextBlock { Text = "Período", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Opacity = 0.8, Margin = new Thickness(10, 0, 0, 0) });
        filtros.Children.Add(_cbPeriodo);
        acciones.Children.Add(filtros);

        var btnActualizar = new Button { Content = "Actualizar", Padding = new Thickness(12, 6, 12, 6), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 8, 0) };
        btnActualizar.Click += (_, _) => _ = RefrescarAsync();
        acciones.Children.Add(btnActualizar);

        var btnEditar = new Button { Content = "Editar", Padding = new Thickness(12, 6, 12, 6) };
        btnEditar.Click += (_, _) => EntrarEnEdicion();
        acciones.Children.Add(btnEditar);

        // ── barra de estado de actualización ──
        var barra = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        _txtActualizado = new TextBlock { FontSize = 10.5, Opacity = 0.7 };
        barra.Children.Add(_txtActualizado);
        vista.Children.Add(barra);
        Grid.SetRow(barra, 1);

        // ── cuadrícula de widgets (composición de la plantilla, no fija en XAML) ──
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 4, 0) };
        _gridWidgets = new Grid();
        for (int c = 0; c < 12; c++) _gridWidgets.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 72 });
        scroll.Content = _gridWidgets;
        vista.Children.Add(scroll);
        Grid.SetRow(scroll, 2);

        ConstruirWidgets();

        // catálogo de ejercicios desde SQL (misión §10 — nunca hardcodeado)
        try
        {
            var prov = Proveedor;
            if (prov != null)
            {
                var ejercicios = await prov.CatalogoEjerciciosAsync(CancellationToken.None);
                foreach (var e in ejercicios) _cbEjercicio.Items.Add(e);
                var idx = ejercicios.IndexOf(p.EjercicioPorDefecto);
                _cbEjercicio.SelectedIndex = idx >= 0 ? idx : 0;
            }
        }
        catch (Exception ex) { Notificar("No se pudo cargar el catálogo de ejercicios: " + ex.Message, "error"); }

        _cbEjercicio.SelectionChanged += (_, _) => _ = RefrescarAsync();
        _cbPeriodo.SelectionChanged += (_, _) => _ = RefrescarAsync();
        await RefrescarAsync();
    }

    private int EjercicioSeleccionado => _cbEjercicio?.SelectedItem is int e ? e : (_plantillaActiva?.EjercicioPorDefecto ?? 2026);
    private int PeriodoSeleccionado => _cbPeriodo?.SelectedIndex + 1 ?? 12;

    private void ConstruirWidgets()
    {
        _gridWidgets!.Children.Clear();
        _gridWidgets.RowDefinitions.Clear();
        _hosts.Clear();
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

    /// <summary>Host de widget: borde con título y área de contenido + estado de carga/error/vacío.</summary>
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

        var titulo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        titulo.Children.Add(new TextBlock { Text = w.Titulo, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var spInfo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        sp.Children.Add(titulo);
        sp.Children.Add(spInfo);

        var contenido = new ContentControl { MinHeight = w.Visualizacion == WidgetTipo.KpiTarjeta ? 120 : 190 };
        sp.Children.Add(contenido);
        border.Tag = (w, contenido);
        return border;
    }

    private void SetEstadoWidget(FrameworkElement host, string estado, string? detalle = null)
    {
        var (w, contenido) = ((InstanciaWidget, ContentControl))((Border)host).Tag;
        if (contenido.Content is not StackPanel panel)
        {
            panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            contenido.Content = panel;
        }
        panel.Children.Clear();
        var tb = new TextBlock
        {
            Text = detalle is { Length: > 0 } ? $"{estado} — {detalle}" : estado,
            Opacity = 0.75, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5,
        };
        panel.Children.Add(tb);
    }

    // ───────── recarga coordinada (misión §8): una consulta por definición, cancelable ─────────

    private void CancelarConsultas()
    {
        try { _cts?.Cancel(); } catch { }
        _cts = new CancellationTokenSource();
    }

    private async Task RefrescarAsync()
    {
        if (_plantillaActiva is null || _vista is null) return;
        var prov = Proveedor;
        if (prov is null) { Notificar("Sin conexión SQL activa.", "error"); return; }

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

            // cargamos cada definición usada UNA vez (misión §8/§25)
            foreach (var defId in _plantillaActiva.Widgets.Where(w => w.Visible).Select(w => w.DefinicionId).Distinct())
            {
                if (ct.IsCancellationRequested) return;
                var cache = new ProveedorCache();
                switch (defId)
                {
                    case "ventas-900":
                    case "salarios-50":
                        cache.Serie = await prov.SerieMensualAsync(defId, ej, ct); consultas++;
                        break;
                    case "control-700-731":
                        cache.Matriz = await prov.MatrizControlAsync(ej, ct); consultas++;
                        break;
                    case "saldo-731":
                        cache.Saldo = await prov.SaldoAcumulado731Async(ej, per, ct); consultas++;
                        break;
                    case "nominales-800-900":
                        cache.Desglose = await prov.DesgloseNominalesAsync(ej, null, ct); consultas++;
                        break;
                }
                _cache[defId] = cache;
            }

            foreach (var w in _plantillaActiva.Widgets.Where(w => w.Visible))
            {
                if (!_hosts.TryGetValue(w.Id, out var host)) continue;
                if (ct.IsCancellationRequested) return;
                try { RenderizarWidget(w, host, prov, ct); }
                catch (Exception ex) { SetEstadoWidget(host, "Error al representar", ex.Message); }
            }

            sw.Stop();
            _txtActualizado!.Text = $"Última actualización: {DateTime.Now:HH:mm:ss} · ejercicio {EjercicioSeleccionado}, período {ProveedorAnaliticoSql.NombreMes(PeriodoSeleccionado)}"
                + $" · {consultas} consultas SQL en {sw.Elapsed.TotalMilliseconds:0} ms (una por definición, compartidas entre widgets)";
        }
        catch (OperationCanceledException) { /* recarga sustituida por otra más reciente */ }
        catch (Exception ex)
        {
            Notificar("Error al actualizar el dashboard: " + ex.Message, "error");
            foreach (var h in _hosts.Values) SetEstadoWidget(h, "Error", ex.Message);
        }
    }

    private void RenderizarWidget(InstanciaWidget w, FrameworkElement host, ProveedorAnaliticoSql prov, CancellationToken ct)
    {
        var (_, contenido) = ((InstanciaWidget, ContentControl))((Border)host).Tag;
        if (!_cache.TryGetValue(w.DefinicionId, out var cache))
        {
            SetEstadoWidget(host, "Sin datos para la definición «" + w.DefinicionId + "»");
            return;
        }

        switch (w.Visualizacion)
        {
            case WidgetTipo.KpiTarjeta:
                contenido.Content = ConstruirKpi(w, cache);
                break;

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
                    Height = 220,
                    MinHeight = 180,
                };
                g.SetValue(AutomationProperties.NameProperty, $"{w.Titulo}: gráfico mensual del ejercicio {EjercicioSeleccionado}");
                g.MesConfirmado += mes => AbrirDetalle(w.DefinicionId, mes, null, null);
                contenido.Content = g;
                break;
            }

            case WidgetTipo.Matriz:
            {
                if (cache.Matriz is null) { SetEstadoWidget(host, "Esta definición no publica matriz"); return; }
                if (cache.Matriz.Error is not null) { SetEstadoWidget(host, "Error de datos", cache.Matriz.Error); return; }
                var m = new MatrizControlGrid { Resultado = cache.Matriz, Decimales = w.Config.Decimales, MinHeight = 260, Height = 320 };
                m.CeldaActivada += (cta, mes) => AbrirDetalle("control-700-731", mes, cta, null);
                contenido.Content = m;
                break;
            }

            case WidgetTipo.Tabla:
            {
                var filas = cache.Desglose;
                if (filas is null) { SetEstadoWidget(host, "Esta definición no publica desglose tabular"); return; }
                var lv = new ListView { MaxHeight = 320, MinHeight = 200 };
                lv.SetValue(AutomationProperties.NameProperty, w.Titulo + ": tabla de desglose");
                var gv = new GridView();
                gv.Columns.Add(ColGridView("Código", "Codigo", 70));
                gv.Columns.Add(ColGridView("Descripción", "Descripcion", 150));
                gv.Columns.Add(ColGridView("Registros", "Registros", 70, "N0"));
                gv.Columns.Add(ColGridView("Acumulado", "Acumulado", 110, "N" + w.Config.Decimales));
                lv.View = gv;
                lv.ItemsSource = filas;
                lv.MouseDoubleClick += (_, e) =>
                {
                    if (e.OriginalSource is System.Windows.DependencyObject d && System.Windows.Controls.ItemsControl.ItemsControlFromItemContainer(d) is ListView l && l.SelectedItem is FilaDesglose f)
                        AbrirDetalle(w.DefinicionId, null, f.Codigo.Length <= 3 ? f.Codigo : null, f.Codigo.Length > 3 ? f.Codigo : null);
                };
                contenido.Content = lv;
                break;
            }
        }
    }

    private static GridViewColumn ColGridView(string cab, string ruta, double ancho, string? formato = null)
    {
        var factory = new FrameworkElementFactory(typeof(TextBlock));
        factory.SetValue(TextBlock.TextProperty, new Binding(ruta) { StringFormat = formato });
        var col = new GridViewColumn { Header = cab, Width = ancho, DisplayMemberBinding = new Binding(ruta) { StringFormat = formato } };
        return col;
    }

    private StackPanel ConstruirKpi(InstanciaWidget w, ProveedorCache cache)
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Stretch };
        string valorPrincipal, detalle1, detalle2, detalle3;
        string? nota = null;
        string prefijoDrill = null, prefijoSub = null;

        switch (w.DefinicionId)
        {
            case "ventas-900":
            case "salarios-50":
            {
                prefijoDrill = w.DefinicionId == "ventas-900" ? "900" : null;
                prefijoSub = w.DefinicionId == "salarios-50" ? "50" : null;
                var s = cache.Serie!;
                if (s.Error is not null) { valorPrincipal = "—"; detalle1 = detalle2 = detalle3 = "Error: " + s.Error; break; }
                if (s.Puntos.All(p => p.Valor is null)) { valorPrincipal = "Sin datos"; detalle1 = "El ejercicio " + s.Ejercicio + " no existe en la fuente"; detalle2 = detalle3 = "—"; break; }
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
                var m = cache.Matriz!;
                if (m.Error is not null) { valorPrincipal = "—"; detalle1 = "Error: " + m.Error; detalle2 = detalle3 = "—"; break; }
                valorPrincipal = m.Incidencias.ToString("N0", CultureInfo.CurrentCulture);
                detalle1 = "Combinaciones cuenta-período con valor ≠ 0";
                detalle2 = $"Cuentas controladas: {m.Cuentas.Count} × 12 períodos";
                var maxMes = m.EtiquetasPeriodos.Count;
                detalle3 = m.Incidencias == 0 ? "Control limpio en el ejercicio " + m.Ejercicio : "Abra la matriz para ver cada incidencia";
                break;
            }

            case "saldo-731":
            {
                prefijoDrill = "731";
                var s = cache.Saldo!;
                if (s.Error is not null) { valorPrincipal = "—"; detalle1 = "Error: " + s.Error; detalle2 = detalle3 = "—"; break; }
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
        if (w.DefinicionId == "control-700-731" && cache.Matriz is { Incidencias: > 0 })
            tbValor.Foreground = new SolidColorBrush(Color.FromRgb(196, 43, 28));
        sp.Children.Add(tbValor);
        sp.Children.Add(new TextBlock { Text = detalle1, FontSize = 11, Opacity = 0.75 });
        sp.Children.Add(new TextBlock { Text = detalle2, FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = detalle3, FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
        if (nota is not null) sp.Children.Add(new TextBlock { Text = nota, FontSize = 10.5, Opacity = 0.65, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
        var ver = new Button { Content = "Ver detalle y desglose →", Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 3, 8, 3), FontSize = 10.5 };
        ver.SetValue(AutomationProperties.NameProperty, $"Abrir detalle de {w.Titulo}");
        var pd = prefijoDrill; var ps = prefijoSub;
        ver.Click += (_, _) => AbrirDetalle(w.DefinicionId, null, pd, ps);
        sp.Children.Add(ver);
        return sp;
    }

    // ═════════════════ DRILL-DOWN (misión §22) ═════════════════

    private void AbrirDetalle(string defId, int? mes, string? prefijoCuenta, string? prefijoSubelemento)
    {
        if (_plantillaActiva is null) return;
        _detalle?.Detener();
        _detalle = new DetalleWidgetView(defId, EjercicioSeleccionado, PeriodoSeleccionado, mes, prefijoCuenta, prefijoSubelemento, Proveedor!, VolverADesdeDetalle)
        {
            Margin = new Thickness(0),
        };
        Raiz.Children.Clear();
        Raiz.Children.Add(_detalle);
    }

    private void VolverADesdeDetalle()
    {
        if (_plantillaActiva is null) return;
        // regreso sin reconsultar: el contexto (filtros + resultados) se conserva en memoria
        Raiz.Children.Clear();
        Raiz.Children.Add(_vista);
    }

    // ═════════════════ EDICIÓN (misión §6.C) ═════════════════

    private void EntrarEnEdicion()
    {
        if (_plantillaActiva is null) return;
        var objetivo = _plantillaActiva;
        bool esCopia = false;
        if (objetivo.EsSistema)
        {
            // misión §6.B: para personalizar una plantilla del sistema se edita una copia
            objetivo = objetivo.Clonar(Guid.NewGuid().ToString("N"), objetivo.Nombre + " (copia)", "Personal");
            esCopia = true;
        }

        void AlGuardar(PlantillaDashboard guardada)
        {
            _plantillaActiva = guardada;
            CargarGaleria(); // recarga del store
            AbrirPlantilla(guardada);
        }
        void AlDescartar() => VolverADesdeDetalle();

        _editor = new DashboardEditorView(objetivo, esCopia, _store, AlGuardar, AlDescartar);
        Raiz.Children.Clear();
        Raiz.Children.Add(_editor);
    }
}
