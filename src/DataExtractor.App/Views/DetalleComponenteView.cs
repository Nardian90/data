using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using DataExtractor.Core.Contabilidad;

namespace DataExtractor.App.Views;

/// <summary>
/// MISIÓN 014 §9/§16 — detalle navegable de un componente del catálogo:
///  · KPI: valor, variación, serie mensual y desglose por cuenta general participante
///    (con la regla de su tipo contable) → registros paginados.
///  · Cuadre: resultado global o evaluación individual por cuenta (§7.2),
///    con esperado/obtenido/diferencia/estado y acceso a los registros de cada cuenta.
/// Conserva el contexto (ejercicio/mes/filtros) y vuelve sin reconsultar el modelo.
///
/// MISIÓN 015 (auditoría, trazabilidad del importe):
///  · El desglose muestra SIEMPRE los dos componentes del saldo (cierres anteriores / ordinarios del
///    ejercicio) para que el origen de la cifra sea visible; el saldo de una cuenta real se compone de ambos.
///  · El cuadre global desglosa cada operando por cuenta general (antes solo una fila por operando y no se
///    podía saber qué cuenta origina una diferencia — p. ej. el memorándum de 2026/11: 037 frente a 099).
///  · El registro paginado ofrece «incluir cierres históricos» para las cuentas reales y es cancelable.
///  · El doble clic localiza el contenedor ascendiendo por el árbol visual (patrón robusto).
/// </summary>
public sealed class DetalleComponenteView : UserControl, IDisposable
{
    private readonly ComponenteAnalitico _componente;
    private readonly int _ejercicio, _mes;
    private readonly DatosContables _datos;
    private readonly EvaluadorComponentes _ev;
    private readonly MotorSaldos _motor = new();
    private readonly EstadoPeriodo _estadoPeriodo; // MISIÓN 015.1: condición de cierre del ejercicio (no altera importes)
    private readonly MotorContableSql _motorSql;
    private readonly Action _alVolver;
    private CancellationTokenSource? _cts;
    private readonly ListView _tabla = new() { MinHeight = 200, MaxHeight = 520 };
    private readonly TextBlock _txtInfo = new() { FontSize = 11, Opacity = 0.75 };
    private readonly TextBlock _txtContexto = new() { FontSize = 11, Opacity = 0.8, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _txtComposicion = new() { FontSize = 11, Opacity = 0.85, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _btnAnterior = new() { Content = "◀", Padding = new Thickness(8, 3, 8, 3) };
    private readonly Button _btnSiguiente = new() { Content = "▶", Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBlock _txtPagina = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 11 };
    private readonly Button _btnExportar = new() { Content = "Exportar CSV", Padding = new Thickness(10, 3, 10, 3) };
    private readonly CheckBox _chkCierres = new() { Content = "incluir cierres históricos", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), ToolTip = "Las cuentas reales (1–7) suman los cierres de ejercicios anteriores; márquelo para ver también esos registros." };
    private readonly StackPanel _desglose = new();
    private int _pagina = 1;
    private const int PorPagina = 200;
    private string? _prefijoDetalle;
    private decimal? _cierresDetalle, _ordinariosDetalle;

    public DetalleComponenteView(ComponenteAnalitico componente, int ejercicio, int mes, DatosContables datos,
        MotorContableSql motorSql, Action alVolver, EstadoPeriodo estadoPeriodo = EstadoPeriodo.Desconocido)
    {
        _estadoPeriodo = estadoPeriodo;
        _componente = componente;
        _ejercicio = ejercicio;
        _mes = mes;
        _datos = datos;
        _motorSql = motorSql;
        _ev = new EvaluadorComponentes();
        _alVolver = alVolver;
        Construir();
        _ = CargarAsync();
    }

    /// <summary>Cancela la consulta de registros en curso al abandonar la vista (MISIÓN 015).</summary>
    public void Dispose()
    {
        try { _cts?.Cancel(); } catch { }
        _cts?.Dispose();
        _cts = null;
    }

    private void Construir()
    {
        var raiz = new Grid();
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var cab = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        raiz.Children.Add(cab);
        Grid.SetRow(cab, 0);
        var btnVolver = new Button { Content = "← Volver al dashboard", Padding = new Thickness(10, 6, 10, 6), VerticalAlignment = VerticalAlignment.Center };
        btnVolver.Click += (_, _) => _alVolver();
        DockPanel.SetDock(btnVolver, Dock.Left);
        cab.Children.Add(btnVolver);
        var id = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        id.Children.Add(new TextBlock { Text = _componente.Nombre + (_componente.Tipo == TipoComponente.Kpi ? " · KPI" : " · Cuadre"), FontSize = 18, FontWeight = FontWeights.SemiBold });
        id.Children.Add(_txtContexto);
        cab.Children.Add(id);

        var zona = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        zona.Children.Add(new TextBlock { Text = _componente.Tipo == TipoComponente.Kpi ? "Desglose por cuenta participante" : "Evaluación por cuenta", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4), Opacity = 0.85 });
        zona.Children.Add(_desglose);
        raiz.Children.Add(zona);
        Grid.SetRow(zona, 1);

        var paginacion = new DockPanel { Margin = new Thickness(0, 4, 0, 6) };
        DockPanel.SetDock(_txtInfo, Dock.Left);
        paginacion.Children.Add(_txtInfo);
        var der = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        _chkCierres.SetValue(AutomationProperties.NameProperty, "Incluir cierres históricos en los registros");
        _chkCierres.Checked += (_, _) => { _pagina = 1; _ = CargarAsync(); };
        _chkCierres.Unchecked += (_, _) => { _pagina = 1; _ = CargarAsync(); };
        der.Children.Add(_chkCierres);
        _btnExportar.Click += (_, _) => _ = ExportarAsync();
        _btnAnterior.Click += (_, _) => { _pagina--; _ = CargarAsync(); };
        _btnSiguiente.Click += (_, _) => { _pagina++; _ = CargarAsync(); };
        der.Children.Add(_btnExportar);
        der.Children.Add(_btnAnterior);
        der.Children.Add(_txtPagina);
        der.Children.Add(_btnSiguiente);
        paginacion.Children.Add(der);
        raiz.Children.Add(paginacion);
        Grid.SetRow(paginacion, 2);

        var cuerpo = new DockPanel();
        DockPanel.SetDock(_txtComposicion, Dock.Top);
        cuerpo.Children.Add(_txtComposicion);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _tabla.SetValue(AutomationProperties.NameProperty, "Registros del componente");
        scroll.Content = _tabla;
        cuerpo.Children.Add(scroll);
        raiz.Children.Add(cuerpo);
        Grid.SetRow(cuerpo, 3);

        _txtContexto.Text = $"Ejercicio {_ejercicio} · período {DataExtractor.Core.Analytics.ProveedorAnaliticoSql.NombreMes(_mes)} · estado del período: {_estadoPeriodo.Etiqueta().ToLowerInvariant()} · " + _componente.Descripcion;
        Content = raiz;
    }

    private async Task CargarAsync()
    {
        try
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _txtInfo.Text = "Consultando…";
            if (_desglose.Children.Count == 0) ConstruirDesglose();
            var prefijo = _prefijoDetalle ?? PrefijoPorDefecto();
            if (string.IsNullOrEmpty(prefijo)) { _txtInfo.Text = "Sin cuenta configurada."; return; }
            // Por defecto se muestran los movimientos ordinarios del ejercicio; los cierres históricos se
            // incluyen a petición (forman parte del saldo de una cuenta real según la regla 5.1).
            // MISIÓN 015.1: el detalle llega hasta el MES DE CORTE del widget y, para una cuenta real con cierres
            // históricos, devuelve exactamente los registros de la regla 5.1 (cierres de ejercicios anteriores desde
            // el inicio histórico efectivo + ordinarios del ejercicio hasta el mes): la suma reconcilia el saldo.
            var conCierres = _chkCierres.IsChecked == true;
            // La reconciliación con el saldo (regla 5.1) solo tiene sentido en cuentas REALES; en nominales y
            // memorándum el cierre no forma parte del acumulado y se muestra solo como información.
            var esReal = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine().Clasificar(prefijo).Tipo
                == DataExtractor.Core.Contabilidad.TipoCuenta.Real;
            var r = await _motorSql.DetalleAsync(prefijo, _ejercicio, _mes, conCierres, _pagina, PorPagina, ct, _datos.InicioEfectivo, esReal);
            if (ct.IsCancellationRequested) return;
            if (!r.Exito) { _txtInfo.Text = "Error: " + r.Error; return; }
            var gv = new GridView();
            foreach (var c in r.Columnas.Where(ColumnasDetalle.Contains))
                gv.Columns.Add(new GridViewColumn
                {
                    Header = TituloColumnaDetalle(c),
                    DisplayMemberBinding = new Binding("[" + c + "]"),
                    Width = c == "Importe" ? 120 : c == "Descripcion" ? 230 : c == "TipoRegistro" ? 190 : 95,
                });
            _tabla.View = gv;
            _tabla.ItemsSource = r.Filas;
            var mesNombre = DataExtractor.Core.Analytics.ProveedorAnaliticoSql.NombreMes(_mes);
            _txtInfo.Text = conCierres && !esReal
                ? $"{r.TotalFilas:N0} registros de «{prefijo}*» de {_ejercicio} hasta {mesNombre}, incluidos los cierres del ejercicio, que NO forman parte del acumulado (regla 5.2/5.3: solo movimientos ordinarios)."
                : conCierres
                ? $"{r.TotalFilas:N0} registros que forman el saldo de «{prefijo}*» al {mesNombre} {_ejercicio}: cierres de ejercicios anteriores (desde {_datos.InicioEfectivo}) + movimientos ordinarios de {_ejercicio} hasta {mesNombre}. Su suma equivale al saldo del motor (composición arriba)."
                : $"{r.TotalFilas:N0} movimientos ordinarios de «{prefijo}*» de {_ejercicio} hasta {mesNombre} (sin cierres).";
            _txtPagina.Text = $" {_pagina}/{r.TotalPaginas} ";
            _btnAnterior.IsEnabled = _pagina > 1;
            _btnSiguiente.IsEnabled = _pagina < r.TotalPaginas;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _txtInfo.Text = "Error: " + ex.Message; }
    }

    /// <summary>Orden y títulos de las columnas del detalle (misión 015.1: ejercicio, período y tipo de registro visibles).</summary>
    private static readonly string[] ColumnasDetalle = { "Cuenta", "Descripcion", "Ejercicio", "Mes", "NumMes", "TipoRegistro", "Importe", "CentroCosto", "Partida", "Moneda" };

    private static string TituloColumnaDetalle(string c) => c switch
    {
        "Descripcion" => "Descripción", "Mes" => "Período", "NumMes" => "Nº mes", "TipoRegistro" => "Tipo de registro",
        "CentroCosto" => "Centro de costo", "Partida" => "Partida", "Moneda" => "Moneda", _ => c,
    };

    private string? PrefijoPorDefecto() =>
        _componente.Tipo == TipoComponente.Kpi ? _componente.CuentaKpi?.Prefijo.Trim()
        : _componente.ModoCuentaIndividual ? _componente.RangoDesde
        : _componente.Expresion?.FirstOrDefault()?.Selector.Prefijo.Trim();

    /// <summary>Composición del saldo de una cuenta al período del detalle (cierres anteriores + ordinarios).</summary>
    private void MostrarComposicion(string cuenta, bool exacto)
    {
        var s = _motor.Saldo(_datos, cuenta, _ejercicio, _mes, exacto);
        _cierresDetalle = s.CierresAnteriores;
        _ordinariosDetalle = s.OrdinariosDelEjercicio;
        var tipo = new AccountingClassificationEngine().Clasificar(cuenta).Tipo;
        _txtComposicion.Text = tipo == TipoCuenta.Nominal
            ? $"Cuenta {cuenta} (nominal, regla 5.2): acumulado del ejercicio hasta {DataExtractor.Core.Analytics.ProveedorAnaliticoSql.NombreMes(_mes)} = {s.Valor:N2} · {s.RegistrosConsiderados:N0} registros considerados · el cierre de ejercicio se excluye."
            : $"Cuenta {cuenta} (real, regla 5.1): saldo = cierres de ejercicios anteriores {s.CierresAnteriores:N2} + ordinarios de {_ejercicio} hasta {DataExtractor.Core.Analytics.ProveedorAnaliticoSql.NombreMes(_mes)} {s.OrdinariosDelEjercicio:N2} = {s.Valor:N2} · {s.RegistrosConsiderados:N0} registros considerados.";
        _chkCierres.Visibility = tipo == TipoCuenta.Nominal ? Visibility.Collapsed : Visibility.Visible;
    }

    private void AbrirRegistros(string cuenta)
    {
        _prefijoDetalle = cuenta;
        _pagina = 1;
        _ = CargarAsync();
    }

    /// <summary>Localiza el contenedor de ítem (ListViewItem) ascendiendo por el árbol visual desde el
    /// origen del doble clic; funciona tanto si el origen es el contenedor como un TextBlock interno.</summary>
    internal static T? EncontrarPadre<T>(DependencyObject? origen) where T : DependencyObject
    {
        DependencyObject? d = origen;
        while (d is not null)
        {
            if (d is T hallado) return hallado;
            d = d is System.Windows.Media.Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    private static void AlDobleClic(ListView lista, Action<string> alElegir)
    {
        lista.MouseDoubleClick += (_, e) =>
        {
            if (EncontrarPadre<ListViewItem>(e.OriginalSource as DependencyObject) is { } item && item.DataContext is { } fila)
                alElegir((string)fila.GetType().GetProperty("Cuenta")!.GetValue(fila)!);
        };
    }

    /// <summary>Cuentas generales que intervienen en un selector (prefijo → una por cuenta general; exacto → la propia).</summary>
    private IEnumerable<(string Cuenta, bool Exacto)> CuentasDeSelector(SelectorCuenta sel)
    {
        var prefijo = sel.Prefijo.Trim();
        if (!sel.TodasLasSubcuentas) { yield return (prefijo, true); yield break; }
        foreach (var g in new SortedSet<string>(_datos.De(prefijo).Select(m => m.Cuenta.Trim() is { Length: >= 3 } c ? c[..3] : m.Cuenta.Trim()), StringComparer.Ordinal))
            yield return (g, false);
    }

    private ListView TablaDesglose(IEnumerable<(string Cuenta, string Descripcion, decimal Cierres, decimal Ordinarios, decimal Saldo, int Registros)> filas, bool conComponentes)
    {
        var lv = new ListView { MaxHeight = 300 };
        var gv = new GridView();
        gv.Columns.Add(new GridViewColumn { Header = "Cuenta", DisplayMemberBinding = new Binding("Cuenta"), Width = 90 });
        gv.Columns.Add(new GridViewColumn { Header = "Descripción", DisplayMemberBinding = new Binding("Descripcion"), Width = 200 });
        if (conComponentes)
        {
            gv.Columns.Add(new GridViewColumn { Header = "Cierres anteriores", DisplayMemberBinding = new Binding("Cierres") { StringFormat = "N2" }, Width = 120 });
            gv.Columns.Add(new GridViewColumn { Header = "Ordinarios del ejercicio", DisplayMemberBinding = new Binding("Ordinarios") { StringFormat = "N2" }, Width = 140 });
        }
        gv.Columns.Add(new GridViewColumn { Header = "Saldo", DisplayMemberBinding = new Binding("Saldo") { StringFormat = "N2" }, Width = 130 });
        gv.Columns.Add(new GridViewColumn { Header = "Registros", DisplayMemberBinding = new Binding("Registros") { StringFormat = "N0" }, Width = 70 });
        lv.View = gv;
        lv.ItemsSource = filas.ToList();
        AlDobleClic(lv, AbrirRegistros);
        return lv;
    }

    private (string Cuenta, string Descripcion, decimal Cierres, decimal Ordinarios, decimal Saldo, int Registros) FilaDe(string cuenta, bool exacto)
    {
        var s = _motor.Saldo(_datos, cuenta, _ejercicio, _mes, exacto);
        var clasif = new AccountingClassificationEngine();
        return (cuenta, clasif.DescripcionRango(cuenta) ?? "", s.CierresAnteriores, s.OrdinariosDelEjercicio, s.Valor, s.RegistrosConsiderados);
    }

    private void ConstruirDesglose()
    {
        var prefijoInicial = PrefijoPorDefecto();
        if (!string.IsNullOrEmpty(prefijoInicial) && _componente.Tipo == TipoComponente.Kpi) MostrarComposicion(prefijoInicial, !(_componente.CuentaKpi?.TodasLasSubcuentas ?? true));
        if (_componente.Tipo == TipoComponente.Kpi)
        {
            var r = _ev.EvaluarKpi(_componente, _datos, _ejercicio, _mes);
            var sp = new StackPanel();
            if (r.Error != null) { sp.Children.Add(new TextBlock { Text = "Error: " + r.Error, Foreground = Brushes.IndianRed }); _desglose.Children.Add(sp); return; }
            sp.Children.Add(new TextBlock
            {
                Text = r.Valor is { } valor
                    ? $"Valor {valor:N2} · anterior {(r.ValorAnterior is { } a ? a.ToString("N2") : "sin datos")} · variación {(r.VariacionAbsoluta is { } v ? v.ToString("N2") + " (" + (r.VariacionPorcentual is { } p ? p.ToString("0.##") + "%" : "n/d") + ")" : "n/d")} · {r.RegistrosConsiderados:N0} registros"
                    : "Sin registros del KPI en el período con los filtros aplicados (no hay valor: no se muestra un cero fabricado).",
                FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4), TextWrapping = TextWrapping.Wrap,
            });
            var exacto = !(_componente.CuentaKpi?.TodasLasSubcuentas ?? true);
            sp.Children.Add(TablaDesglose(CuentasDeSelector(_componente.CuentaKpi!).Select(x => FilaDe(x.Cuenta, x.Exacto)), exacto));
            _desglose.Children.Add(sp);
        }
        else if (_componente.ModoCuentaIndividual)
        {
            var rs = _ev.EvaluarCuadreIndividual(_componente, _datos, _ejercicio, _mes, _estadoPeriodo);
            var lv = new ListView { MaxHeight = 300 };
            lv.SetValue(AutomationProperties.NameProperty, "Evaluación individual por cuenta");
            var gv = new GridView();
            gv.Columns.Add(new GridViewColumn { Header = "Cuenta", DisplayMemberBinding = new Binding("Cuenta"), Width = 90 });
            gv.Columns.Add(new GridViewColumn { Header = "Estado", DisplayMemberBinding = new Binding("Estado"), Width = 130 });
            gv.Columns.Add(new GridViewColumn { Header = "Cierres anteriores", DisplayMemberBinding = new Binding("Cierres") { StringFormat = "N2" }, Width = 120 });
            gv.Columns.Add(new GridViewColumn { Header = "Ordinarios del ejercicio", DisplayMemberBinding = new Binding("Ordinarios") { StringFormat = "N2" }, Width = 140 });
            gv.Columns.Add(new GridViewColumn { Header = "Obtenido", DisplayMemberBinding = new Binding("Obtenido") { StringFormat = "N2" }, Width = 120 });
            gv.Columns.Add(new GridViewColumn { Header = "Diferencia", DisplayMemberBinding = new Binding("Diferencia") { StringFormat = "N2" }, Width = 110 });
            gv.Columns.Add(new GridViewColumn { Header = "Registros", DisplayMemberBinding = new Binding("Registros") { StringFormat = "N0" }, Width = 70 });
            lv.View = gv;
            lv.ItemsSource = rs.Select(x =>
            {
                var s = x.Resultado.Detalle.FirstOrDefault()?.Saldo;
                return new { x.Cuenta, Estado = x.Resultado.Estado.ToString(), Cierres = s?.CierresAnteriores ?? 0m, Ordinarios = s?.OrdinariosDelEjercicio ?? 0m, x.Resultado.Obtenido, x.Resultado.Diferencia, Registros = x.Resultado.Detalle.FirstOrDefault()?.Registros ?? 0 };
            }).ToList();
            AlDobleClic(lv, AbrirRegistros);
            _desglose.Children.Add(lv);
        }
        else
        {
            var r = _ev.EvaluarCuadre(_componente, _datos, _ejercicio, _mes, _estadoPeriodo);
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = $"Estado {r.Estado.Etiqueta()} (período {_estadoPeriodo.Etiqueta().ToLowerInvariant()}) · esperado {r.Esperado:N2} · obtenido {r.Obtenido:N2} · diferencia {r.Diferencia:N2} · tolerancia {_componente.Tolerancia:0.##}",
                FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = r.Estado == EstadoCuadre.Incumple ? new SolidColorBrush(Color.FromRgb(196, 43, 28))
                    : r.Estado == EstadoCuadre.DesviacionProvisional ? (System.Windows.Media.Brush?)TryFindResource("SystemFillColorCautionBrush") : null,
            });
            if (r.Estado == EstadoCuadre.NoAplicable && r.Error is not null)
                sp.Children.Add(new TextBlock { Text = r.Error, FontSize = 11, Opacity = 0.8 });
            // MISIÓN 015: desglose por cuenta general de CADA operando (origen visible del importe).
            foreach (var op in _componente.Expresion ?? new List<OperandoCuadre>())
            {
                var etiqueta = op.Etiqueta ?? (op.Selector.Prefijo + (op.Selector.TodasLasSubcuentas ? "*" : ""));
                var det = r.Detalle.FirstOrDefault(d => d.Etiqueta == etiqueta);
                sp.Children.Add(new TextBlock
                {
                    Text = $"{(op.Signo < 0 ? "−" : "+")} {etiqueta} = {(det?.Valor ?? 0m):N2} · {(det?.Registros ?? 0):N0} registros" + ((det?.Registros ?? 0) == 0 ? " · SIN REGISTROS en el período" : ""),
                    FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2),
                });
                sp.Children.Add(TablaDesglose(CuentasDeSelector(op.Selector).Select(x => FilaDe(x.Cuenta, x.Exacto)), conComponentes: true));
            }
            _desglose.Children.Add(sp);
        }
    }

    private async Task ExportarAsync()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"componente_{_componente.Id}_{_ejercicio}_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            Filter = "CSV (*.csv)|*.csv",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var op = new DataExtractor.Core.Analytics.OpcionesCsv();
            var sb = new System.Text.StringBuilder();
            DataExtractor.Core.Analytics.ExportadorCsv.EscribirEncabezadoContexto(sb, "Componente", _componente.Nombre, _ejercicio, _mes, "", op);
            string F(decimal v) => DataExtractor.Core.Analytics.ExportadorCsv.Formatear(v);
            if (_componente.Tipo == TipoComponente.Cuadre)
            {
                DataExtractor.Core.Analytics.ExportadorCsv.EscribirFila(sb, new[] { "Cuenta", "Estado", "Esperado", "Obtenido", "Diferencia", "CierresAnteriores", "OrdinariosEjercicio", "Registros" }, op);
                if (_componente.ModoCuentaIndividual)
                    foreach (var (cuenta, r) in _ev.EvaluarCuadreIndividual(_componente, _datos, _ejercicio, _mes))
                    {
                        var s = r.Detalle.FirstOrDefault()?.Saldo;
                        DataExtractor.Core.Analytics.ExportadorCsv.EscribirFila(sb, new[]
                        {
                            cuenta, r.Estado.ToString(), F(r.Esperado), F(r.Obtenido), F(r.Diferencia), F(s?.CierresAnteriores ?? 0m), F(s?.OrdinariosDelEjercicio ?? 0m),
                            (r.Detalle.FirstOrDefault()?.Registros ?? 0).ToString(CultureInfo.InvariantCulture),
                        }, op);
                    }
                else
                {
                    var r = _ev.EvaluarCuadre(_componente, _datos, _ejercicio, _mes, _estadoPeriodo);
                    foreach (var d in r.Detalle)
                        DataExtractor.Core.Analytics.ExportadorCsv.EscribirFila(sb, new[]
                        {
                            d.Cuenta, r.Estado.ToString(), F(r.Esperado), F(d.Valor), F(r.Diferencia), F(d.Saldo?.CierresAnteriores ?? 0m), F(d.Saldo?.OrdinariosDelEjercicio ?? 0m),
                            d.Registros.ToString(CultureInfo.InvariantCulture),
                        }, op);
                }
            }
            else
            {
                var r = _ev.EvaluarKpi(_componente, _datos, _ejercicio, _mes);
                DataExtractor.Core.Analytics.ExportadorCsv.EscribirFila(sb, new[] { "Mes", "Valor", "Registros" }, op);
                if (r.Serie != null)
                    foreach (var (mes, valor, registros, _) in r.Serie)
                        DataExtractor.Core.Analytics.ExportadorCsv.EscribirFila(sb, new[]
                        {
                            DataExtractor.Core.Analytics.ProveedorAnaliticoSql.NombreMes(mes),
                            valor is null ? "" : F(valor.Value),
                            registros.ToString(CultureInfo.InvariantCulture),
                        }, op);
            }
            System.IO.File.WriteAllBytes(dlg.FileName, DataExtractor.Core.Analytics.ExportadorCsv.ABytes(sb.ToString(), op));
            ((MainWindow)Application.Current.MainWindow).Notificar($"Componente exportado → {System.IO.Path.GetFileName(dlg.FileName)}");
            await Task.CompletedTask;
        }
        catch (Exception ex) { ((MainWindow)Application.Current.MainWindow).Notificar("Error al exportar: " + ex.Message, "error"); }
    }
}
