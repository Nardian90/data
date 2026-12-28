using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using DataExtractor.Core.Analytics;
using DataExtractor.Core.Dashboards;
using DataExtractor.App.Controls;

namespace DataExtractor.App.Views;

/// <summary>
/// MISIÓN 012 §6.C — editor visual de dashboards, separado del modo de visualización.
/// Reorganiza la composición mediante CONTROLES y TECLADO (no depende de
/// arrastrar y soltar): visibilidad, título, subtítulo, visualización permitida,
/// tamaño, posición y orden. Configura la PRESENTACIÓN; nunca la definición de
/// negocio de los KPI (misión §6.D — la definición analítica no es editable aquí).
/// Edita una copia en memoria: Guardar persiste; Descartar la abandona.
/// </summary>
public sealed class DashboardEditorView : UserControl
{
    private readonly PlantillaDashboard _trabajo;
    private readonly bool _esCopiaDeSistema;
    private readonly IDashboardTemplateStore _store;
    private readonly ProveedorAnaliticoSql? _proveedor;
    private readonly Action<PlantillaDashboard> _alGuardar;
    private readonly Action _alDescartar;
    private readonly TextBox _txtNombre = new() { Width = 320, Padding = new Thickness(6, 3, 6, 3) };
    private readonly TextBox _txtDescripcion = new() { Width = 320, Padding = new Thickness(6, 3, 6, 3) };
    private readonly StackPanel _listaWidgets = new();
    private Grid? _preview;

    public DashboardEditorView(PlantillaDashboard plantilla, bool esCopiaDeSistema, IDashboardTemplateStore store,
        ProveedorAnaliticoSql? proveedor, Action<PlantillaDashboard> alGuardar, Action alDescartar)
    {
        _trabajo = plantilla;
        _esCopiaDeSistema = esCopiaDeSistema;
        _store = store;
        _proveedor = proveedor;
        _alGuardar = alGuardar;
        _alDescartar = alDescartar;
        Construir();
    }

    private void Construir()
    {
        var raiz = new Grid();
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ── cabecera ──
        var cab = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        raiz.Children.Add(cab);
        Grid.SetRow(cab, 0);
        var btnDescartar = new Button { Content = "← Descartar cambios", Padding = new Thickness(10, 6, 10, 6), VerticalAlignment = VerticalAlignment.Center };
        btnDescartar.Click += (_, _) => ConfirmarDescartar();
        DockPanel.SetDock(btnDescartar, Dock.Left);
        cab.Children.Add(btnDescartar);
        var identidad = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
        identidad.Children.Add(new TextBlock { Text = "Modo de edición — " + (_esCopiaDeSistema ? "editando una copia de la plantilla del sistema" : "editando plantilla personalizada"), FontSize = 16, FontWeight = FontWeights.SemiBold });
        identidad.Children.Add(new TextBlock { Text = "La copia de seguridad es la plantilla guardada: Guardar aplica los cambios, Descartar los abandona. La definición contable de cada KPI no se edita aquí.", FontSize = 10.5, Opacity = 0.7 });
        cab.Children.Add(identidad);

        // ── cuerpo: catálogo a la izquierda, composición a la derecha ──
        var cuerpo = new Grid();
        cuerpo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320, GridUnitType.Pixel) });
        cuerpo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        raiz.Children.Add(cuerpo);
        Grid.SetRow(cuerpo, 1);

        // catálogo de widgets disponibles (misión §6.E)
        var izq = new DockPanel { Margin = new Thickness(0, 0, 12, 0) };
        cuerpo.Children.Add(izq);
        Grid.SetColumn(izq, 0);
        var catTitulo = new TextBlock { Text = "Widgets disponibles", FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(catTitulo, Dock.Top);
        izq.Children.Add(catTitulo);
        var catScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var catPanel = new StackPanel();
        catScroll.Content = catPanel;
        izq.Children.Add(catScroll);
        foreach (var def in DefinicionesAnaliticas.Todas)
        {
            var card = new Border
            {
                Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(6),
                Background = TryFindResource("ControlFillColorSecondaryBrush") as Brush,
                BorderBrush = TryFindResource("ControlElevationBorderBrush") as Brush, BorderThickness = new Thickness(1),
            };
            var sp = new StackPanel();
            card.Child = sp;
            sp.Children.Add(new TextBlock { Text = def.Nombre, FontSize = 12, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = def.Origen, FontSize = 10, Opacity = 0.65 });
            var fila = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var viz in def.Visualizaciones)
            {
                var tipo = viz switch
                {
                    "kpi-tarjeta" => WidgetTipo.KpiTarjeta,
                    "grafico-columnas" => WidgetTipo.GraficoColumnas,
                    "grafico-lineas" => WidgetTipo.GraficoLineas,
                    "matriz" => WidgetTipo.Matriz,
                    _ => WidgetTipo.Tabla,
                };
                var b = new Button { Content = "+ " + CatalogoWidgets.Etiqueta(tipo), Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 0, 6, 4), FontSize = 10.5 };
                b.SetValue(AutomationProperties.NameProperty, $"Añadir {CatalogoWidgets.Etiqueta(tipo)} de {def.Nombre} al final del dashboard");
                b.Click += (_, _) => AnadirWidget(def.Id, tipo);
                fila.Children.Add(b);
            }
            sp.Children.Add(fila);
            catPanel.Children.Add(card);
        }

        // Componentes del catálogo unificado (MISIÓN 014): se añaden como widgets al dashboard
        var catTitulo2 = new TextBlock { Text = "Componentes del catálogo (KPI y Cuadres)", FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4) };
        DockPanel.SetDock(catTitulo2, Dock.Top);
        izq.Children.Add(catTitulo2);
        foreach (var comp in new DataExtractor.Core.Contabilidad.CatalogoComponentes().Listar().Where(c => c.Activo))
        {
            var card = new Border
            {
                Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(6),
                Background = TryFindResource("ControlFillColorSecondaryBrush") as Brush,
                BorderBrush = TryFindResource("ControlElevationBorderBrush") as Brush, BorderThickness = new Thickness(1),
            };
            var spc = new StackPanel();
            card.Child = spc;
            spc.Children.Add(new TextBlock { Text = comp.Nombre, FontSize = 12, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            spc.Children.Add(new TextBlock { Text = (comp.Tipo == DataExtractor.Core.Contabilidad.TipoComponente.Kpi ? "KPI" : "Cuadre") + (comp.EsSistema ? " · plantilla del sistema" : " · personalizado"), FontSize = 10, Opacity = 0.65 });
            var b = new Button { Content = "+ Añadir al final", Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 6, 0, 0), FontSize = 10.5 };
            b.SetValue(AutomationProperties.NameProperty, $"Añadir componente {comp.Nombre} al dashboard");
            b.Click += (_, _) =>
            {
                int fila = _trabajo.Widgets.Count == 0 ? 0 : _trabajo.Widgets.Max(x => x.Fila) + 1;
                _trabajo.Widgets.Add(new InstanciaWidget
                {
                    DefinicionId = "componente",
                    ComponenteId = comp.Id,
                    Visualizacion = WidgetTipo.Tabla,
                    Titulo = comp.Nombre,
                    Subtitulo = comp.Tipo == DataExtractor.Core.Contabilidad.TipoComponente.Kpi ? "KPI del catálogo" : "Cuadre del catálogo",
                    Columna = 0, Fila = fila,
                    AnchoColumnas = comp.Tipo == DataExtractor.Core.Contabilidad.TipoComponente.Kpi ? 3 : 6, AltoFilas = 1,
                });
                Redibujar();
            };
            spc.Children.Add(b);
            catPanel.Children.Add(card);
        }

        var der = new DockPanel();
        cuerpo.Children.Add(der);
        Grid.SetColumn(der, 1);
        var derArriba = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(derArriba, Dock.Top);
        derArriba.Children.Add(new TextBlock { Text = "Nombre de la plantilla:", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Margin = new Thickness(0, 0, 6, 0) });
        _txtNombre.Text = _trabajo.Nombre;
        _txtNombre.SetValue(AutomationProperties.NameProperty, "Nombre de la plantilla");
        derArriba.Children.Add(_txtNombre);
        derArriba.Children.Add(new TextBlock { Text = "Descripción:", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Margin = new Thickness(12, 0, 6, 0) });
        _txtDescripcion.Text = _trabajo.Descripcion;
        _txtDescripcion.SetValue(AutomationProperties.NameProperty, "Descripción de la plantilla");
        derArriba.Children.Add(_txtDescripcion);
        der.Children.Add(derArriba);

        var derScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var derPanel = new StackPanel();
        derScroll.Content = derPanel;
        der.Children.Add(derScroll);

        _preview = new Grid { Margin = new Thickness(0, 0, 0, 10), Height = 120 };
        for (int c = 0; c < 12; c++) _preview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        derPanel.Children.Add(new TextBlock { Text = "Composición (posición y tamaño en la cuadrícula)", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Opacity = 0.8, Margin = new Thickness(0, 0, 0, 4) });
        derPanel.Children.Add(_preview);
        derPanel.Children.Add(_listaWidgets);
        Redibujar();

        // ── pie: guardar ──
        var pie = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        raiz.Children.Add(pie);
        Grid.SetRow(pie, 2);
        var btnGuardar = new Button { Content = "Guardar cambios", Padding = new Thickness(14, 6, 14, 6), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 8, 0) };
        btnGuardar.Click += (_, _) => Guardar();
        pie.Children.Add(btnGuardar);

        Content = raiz;
    }

    private void AnadirWidget(string defId, WidgetTipo tipo)
    {
        var def = DefinicionesAnaliticas.PorId(defId)!;
        int fila = _trabajo.Widgets.Count == 0 ? 0 : _trabajo.Widgets.Max(w => w.Fila) + 1;
        _trabajo.Widgets.Add(new InstanciaWidget
        {
            DefinicionId = defId,
            Visualizacion = tipo,
            Titulo = def.Nombre,
            Subtitulo = null,
            Columna = 0,
            Fila = fila,
            AnchoColumnas = tipo == WidgetTipo.KpiTarjeta ? 3 : 6,
            AltoFilas = 1,
            Visible = true,
        });
        Redibujar();
    }

    private void Redibujar()
    {
        _listaWidgets.Children.Clear();
        _preview!.Children.Clear();
        _preview.RowDefinitions.Clear();
        int filasMax = _trabajo.Widgets.Count == 0 ? 1 : _trabajo.Widgets.Max(w => w.Fila) + 1;
        for (int f = 0; f < filasMax; f++) _preview.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        foreach (var w in _trabajo.Widgets)
        {
            var m = new Border
            {
                Background = w.Visible ? TryFindResource("AccentFillColorTertiaryBrush") as Brush : TryFindResource("ControlFillColorDisabledBrush") as Brush,
                CornerRadius = new CornerRadius(3), Margin = new Thickness(1), MinHeight = 22,
                Child = new TextBlock { Text = w.Titulo, FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
                ToolTip = $"{w.Titulo} — columna {w.Columna}, fila {w.Fila}, {w.AnchoColumnas}×{w.AltoFilas}" + (w.Visible ? "" : " (oculto)"),
            };
            Grid.SetColumn(m, Math.Clamp(w.Columna, 0, 11));
            Grid.SetRow(m, Math.Clamp(w.Fila, 0, filasMax - 1));
            Grid.SetColumnSpan(m, Math.Clamp(w.AnchoColumnas, 1, 12 - Math.Clamp(w.Columna, 0, 11)));
            Grid.SetRowSpan(m, Math.Clamp(w.AltoFilas, 1, 6));
            _preview.Children.Add(m);
        }

        foreach (var w in _trabajo.Widgets.OrderBy(x => x.Fila).ThenBy(x => x.Columna).ToList())
        {
            var def = DefinicionesAnaliticas.PorId(w.DefinicionId);
            var item = new Border
            {
                Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(6),
                Background = TryFindResource("ControlFillColorSecondaryBrush") as Brush,
                BorderBrush = TryFindResource("ControlElevationBorderBrush") as Brush, BorderThickness = new Thickness(1),
                Tag = w,
            };
            var sp = new StackPanel();
            item.Child = sp;

            var fila1 = new StackPanel { Orientation = Orientation.Horizontal };
            var chk = new CheckBox { Content = null, IsChecked = w.Visible, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            chk.SetValue(AutomationProperties.NameProperty, $"Mostrar u ocultar {w.Titulo}");
            chk.Checked += (_, _) => { w.Visible = true; Redibujar(); };
            chk.Unchecked += (_, _) => { w.Visible = false; Redibujar(); };
            fila1.Children.Add(chk);
            var txt = new TextBox { Text = w.Titulo, Width = 260, Padding = new Thickness(5, 2, 5, 2) };
            txt.SetValue(AutomationProperties.NameProperty, $"Título del widget {def?.Nombre}");
            txt.LostFocus += (_, _) => { w.Titulo = txt.Text; Redibujar(); };
            fila1.Children.Add(txt);
            var lab = new TextBlock { Text = def?.Nombre ?? w.DefinicionId, FontSize = 10, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 };
            lab.ToolTip = "Definición analítica (no editable desde el editor visual: misión §6.D): " + def?.Regla;
            fila1.Children.Add(lab);
            sp.Children.Add(fila1);

            var fila2 = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var caps = CatalogoWidgets.Capacidades[w.Visualizacion];

            // visualizaciones permitidas por la definición
            var spViz = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            var cbViz = new ComboBox { Width = 140, FontSize = 10.5 };
            foreach (var viz in def!.Visualizaciones)
            {
                var t = viz switch
                {
                    "kpi-tarjeta" => WidgetTipo.KpiTarjeta,
                    "grafico-columnas" => WidgetTipo.GraficoColumnas,
                    "grafico-lineas" => WidgetTipo.GraficoLineas,
                    "matriz" => WidgetTipo.Matriz,
                    _ => WidgetTipo.Tabla,
                };
                cbViz.Items.Add(CatalogoWidgets.Etiqueta(t));
            }
            cbViz.SelectedItem = CatalogoWidgets.Etiqueta(w.Visualizacion);
            cbViz.SelectionChanged += (_, _) =>
            {
                if (CatalogoWidgets.DesdeEtiqueta((string?)cbViz.SelectedItem) is { } nueva) { w.Visualizacion = nueva; Redibujar(); }
            };
            spViz.Children.Add(new TextBlock { Text = "Visual:", FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            spViz.Children.Add(cbViz);
            fila2.Children.Add(spViz);

            // posición y tamaño por controles numéricos (alternativa completa al arrastre)
            fila2.Children.Add(SelectorNumerico("Col", w.Columna, 0, 11, v => { w.Columna = v; Redibujar(); }));
            fila2.Children.Add(SelectorNumerico("Fila", w.Fila, 0, 30, v => { w.Fila = v; Redibujar(); }));
            fila2.Children.Add(SelectorNumerico("Ancho", w.AnchoColumnas, 1, 12, v => { w.AnchoColumnas = v; Redibujar(); }));
            fila2.Children.Add(SelectorNumerico("Alto", w.AltoFilas, 1, 6, v => { w.AltoFilas = v; Redibujar(); }));
            fila2.Children.Add(SelectorNumerico("Dec.", w.Config.Decimales, 0, 6, v => w.Config.Decimales = v));
            var btnQuitar = new Button { Content = "Quitar", Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5, Margin = new Thickness(8, 0, 0, 0) };
            btnQuitar.Click += (_, _) => { _trabajo.Widgets.Remove(w); Redibujar(); };
            fila2.Children.Add(btnQuitar);
            sp.Children.Add(fila2);

            // ── fila 3: configuración de presentación ampliada (MISIÓN 013 P2) ──
            var fila3 = new WrapPanel { Margin = new Thickness(24, 4, 0, 0) };
            var esKpiOGrafico = w.Visualizacion is WidgetTipo.KpiTarjeta or WidgetTipo.GraficoColumnas or WidgetTipo.GraficoLineas;

            fila3.Children.Add(new TextBlock { Text = "Umbrales visuales (opcional):", FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            var txtMin = new TextBox { Width = 64, Padding = new Thickness(3, 1, 3, 1), FontSize = 10.5, ToolTip = "Umbral mínimo (vacío = sin límite). Presentación visual, sin significado contable." };
            txtMin.SetValue(AutomationProperties.NameProperty, $"Umbral mínimo de {w.Titulo}");
            txtMin.Text = w.Config.UmbralMin.HasValue ? w.Config.UmbralMin.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
            var txtMax = new TextBox { Width = 64, Padding = new Thickness(3, 1, 3, 1), FontSize = 10.5, ToolTip = "Umbral máximo (vacío = sin límite)" };
            txtMax.SetValue(AutomationProperties.NameProperty, $"Umbral máximo de {w.Titulo}");
            txtMax.Text = w.Config.UmbralMax.HasValue ? w.Config.UmbralMax.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
            var cbDentro = new CheckBox { Content = "resaltar dentro del rango", FontSize = 10, IsChecked = w.Config.UmbralDentro, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Desmarcado: resalta los valores FUERA del rango" };
            cbDentro.SetValue(AutomationProperties.NameProperty, $"Modo de umbral de {w.Titulo}");
            if (!esKpiOGrafico) { txtMin.IsEnabled = txtMax.IsEnabled = cbDentro.IsEnabled = false; fila3.Children.Add(new TextBlock { Text = " (solo KPI y gráficos)", FontSize = 9.5, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center }); }
            fila3.Children.Add(txtMin);
            fila3.Children.Add(new TextBlock { Text = "a", FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 3, 0) });
            fila3.Children.Add(txtMax);
            fila3.Children.Add(cbDentro);

            var chkHereda = new CheckBox { Content = "Hereda filtros globales", FontSize = 10.5, IsChecked = w.Config.HeredaFiltrosGlobales, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 6, 0) };
            chkHereda.SetValue(AutomationProperties.NameProperty, $"Heredar filtros globales en {w.Titulo}");
            var centros = new FiltroMultiSeleccionControl { Etiqueta = "Centros específicos", VerticalAlignment = VerticalAlignment.Center, IsEnabled = !w.Config.HeredaFiltrosGlobales };
            centros.SetValue(AutomationProperties.NameProperty, $"Centros de costo específicos de {w.Titulo}");
            if (w.Config.CentrosCostoEspecificos != null) centros.FijarSeleccion(w.Config.CentrosCostoEspecificos);
            centros.SeleccionCambio += () => w.Config.CentrosCostoEspecificos = centros.Seleccion.ToList();
            chkHereda.Checked += (_, _) => { w.Config.HeredaFiltrosGlobales = true; w.Config.CentrosCostoEspecificos = null; Redibujar(); };
            chkHereda.Unchecked += (_, _) => { w.Config.HeredaFiltrosGlobales = false; w.Config.CentrosCostoEspecificos = centros.Seleccion.ToList(); Redibujar(); };
            if (_proveedor != null)
            {
                centros.CargarCatalogo = async ct => (await _proveedor.BuscarCentrosCostoAsync("", 500, ct)).Valores;
                centros.Buscar = async (q, limite, ct) =>
                {
                    var pagina = await _proveedor.BuscarCentrosCostoAsync(q, limite, ct);
                    return (pagina.Valores, pagina.TotalCoincidencias);
                };
            }
            fila3.Children.Add(chkHereda);
            fila3.Children.Add(centros);

            var chkContexto = new CheckBox { Content = "Incluir contexto al exportar", FontSize = 10.5, IsChecked = w.Config.ExportarContexto, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), ToolTip = "Encabezado con plantilla, widget, ejercicio, filtros y fecha en el CSV exportado" };
            chkContexto.SetValue(AutomationProperties.NameProperty, $"Incluir contexto de exportación en {w.Titulo}");
            chkContexto.Checked += (_, _) => w.Config.ExportarContexto = true;
            chkContexto.Unchecked += (_, _) => w.Config.ExportarContexto = false;
            fila3.Children.Add(chkContexto);
            sp.Children.Add(fila3);

            // los umbrales se validan y guardan al perder el foco (formato invariable)
            void FijarUmbral()
            {
                w.Config.UmbralMin = decimal.TryParse(txtMin.Text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var mn) ? mn : null;
                w.Config.UmbralMax = decimal.TryParse(txtMax.Text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var mx) ? mx : null;
                w.Config.UmbralDentro = cbDentro.IsChecked == true;
            }
            txtMin.LostFocus += (_, _) => FijarUmbral();
            txtMax.LostFocus += (_, _) => FijarUmbral();
            cbDentro.Checked += (_, _) => FijarUmbral();
            cbDentro.Unchecked += (_, _) => FijarUmbral();

            _listaWidgets.Children.Add(item);
        }
    }

    private static StackPanel SelectorNumerico(string etiqueta, int valor, int min, int max, Action<int>? alCambiar)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        sp.Children.Add(new TextBlock { Text = etiqueta, FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 3, 0) });
        var nud = new NumericUpDownLite(min, max, valor) { Width = 54, FontSize = 10.5 };
        nud.SetValue(AutomationProperties.NameProperty, etiqueta);
        nud.Cambio += v => alCambiar?.Invoke(v);
        sp.Children.Add(nud);
        return sp;
    }

    private void ConfirmarDescartar()
    {
        var res = System.Windows.MessageBox.Show(
            "¿Descartar los cambios de edición y volver al dashboard?",
            "Descartar cambios", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (res == MessageBoxResult.Yes) _alDescartar();
    }

    private void Guardar()
    {
        try
        {
            _trabajo.Nombre = string.IsNullOrWhiteSpace(_txtNombre.Text) ? "Plantilla sin nombre" : _txtNombre.Text.Trim();
            _trabajo.Descripcion = _txtDescripcion.Text.Trim();
            _store.Guardar(_trabajo);
            ((MainWindow)Application.Current.MainWindow).Notificar($"Plantilla guardada: «{_trabajo.Nombre}» ({_trabajo.Widgets.Count} widgets)");
            _alGuardar(_trabajo);
        }
        catch (Exception ex)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("No se pudo guardar: " + ex.Message, "error");
        }
    }
}

/// <summary>UpDown mínimo y accesible para la cuadrícula del editor (teclado: ↑/↓ o escribir).</summary>
internal sealed class NumericUpDownLite : ContentControl
{
    private readonly TextBox _txt = new();
    private bool _silencio;
    public int Value { get; private set; }
    public int Min { get; set; }
    public int Max { get; set; } = 12;
    public event Action<int>? Cambio;

    public NumericUpDownLite(int min, int max, int inicial)
    {
        Min = min; Max = max;
        var up = new Button { Content = "▲", Padding = new Thickness(2, 0, 2, 0), FontSize = 7, Width = 16, Height = 12 };
        var down = new Button { Content = "▼", Padding = new Thickness(2, 0, 2, 0), FontSize = 7, Width = 16, Height = 12 };
        up.SetValue(AutomationProperties.NameProperty, "Aumentar");
        down.SetValue(AutomationProperties.NameProperty, "Reducir");
        up.Click += (_, _) => Fijar(Value + 1);
        down.Click += (_, _) => Fijar(Value - 1);
        _txt.Width = 36; _txt.TextAlignment = TextAlignment.Center; _txt.Padding = new Thickness(1, 2, 1, 2);
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(_txt);
        var spBtn = new StackPanel();
        spBtn.Children.Add(up); spBtn.Children.Add(down);
        sp.Children.Add(spBtn);
        Content = sp;
        _txt.TextChanged += (_, _) => { if (!_silencio && int.TryParse(_txt.Text, out var v)) Fijar(v); };
        _txt.LostFocus += (_, _) => { _silencio = true; _txt.Text = Value.ToString(); _silencio = false; };
        _silencio = true; _txt.Text = "0"; _silencio = false;
    }

    private void Fijar(int v)
    {
        var fijado = Math.Clamp(v, Min, Max);
        if (fijado != Value) { Value = fijado; Cambio?.Invoke(Value); }
        _silencio = true; _txt.Text = Value.ToString(); _silencio = false;
    }
}
