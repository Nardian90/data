using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using DataExtractor.Core.Analytics;
using DataExtractor.Core.Data;

namespace DataExtractor.App.Views;

/// <summary>
/// MISIÓN 012 §22 — detalle (drill-down) navegable desde cada widget, conservando el
/// contexto de filtros (ejercicio/período/cuenta/subelemento). Muestra:
///  · desglose por subcuenta o subelemento (según la definición) con acceso a registros;
///  · registros paginados del MISMO proveedor analítico (una única implementación
///    de resumen y detalle: sin SQL duplicado ni fórmulas divergentes);
///  · exportación CSV con el contrato de la aplicación (UTF-8 con BOM para Excel,
///    separador «;», comillas y campos multilínea escapados, NULL como vacío).
/// El botón «← Volver al dashboard» regresa sin reconsultar (el contexto se conserva).
/// </summary>
public sealed class DetalleWidgetView : UserControl
{
    private readonly ProveedorAnaliticoSql _prov;
    private readonly Action _alVolver;
    private readonly string _defId;
    private readonly int _ejercicio, _periodo;
    private readonly int? _mes;
    private string? _prefijoCuenta;
    private string? _prefijoSub;
    private readonly int? _corteEjercicio, _cortePeriodo;
    private int _pagina = 1;
    private const int PorPagina = 200;
    private long _total;
    private ConsultaResultado? _resultado;
    private readonly ListView _tabla = new() { MinHeight = 200, MaxHeight = 640 };
    private readonly TextBlock _txtInfo = new() { FontSize = 11, Opacity = 0.75 };
    private readonly TextBlock _txtContexto = new() { FontSize = 11, Opacity = 0.8, TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _desglose = new();
    private readonly Button _btnAnterior = new() { Content = "◀", Padding = new Thickness(8, 3, 8, 3) };
    private readonly Button _btnSiguiente = new() { Content = "▶", Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBlock _txtPagina = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 11 };
    private readonly Button _btnExportar = new() { Content = "Exportar CSV", Padding = new Thickness(10, 3, 10, 3) };
    private CancellationTokenSource? _cts;

    private readonly FiltrosAnaliticos _filtros;
    private readonly string _plantillaNombre;
    private readonly string _widgetTitulo;

    public DetalleWidgetView(string defId, int ejercicio, int periodo, int? mes, string? prefijoCuenta,
        string? prefijoSubelemento, FiltrosAnaliticos? filtros, string plantillaNombre, string widgetTitulo,
        ProveedorAnaliticoSql prov, Action alVolver)
    {
        _defId = defId;
        _ejercicio = ejercicio;
        _periodo = periodo;
        _mes = mes;
        _prefijoCuenta = prefijoCuenta;
        _prefijoSub = prefijoSubelemento;
        _filtros = filtros ?? new FiltrosAnaliticos();
        _plantillaNombre = plantillaNombre;
        _widgetTitulo = widgetTitulo;
        _prov = prov;
        _alVolver = alVolver;
        // la cuenta 731 acumula desde el inicio: su detalle se corta en el período seleccionado
        _corteEjercicio = defId == "saldo-731" ? ejercicio : null;
        _cortePeriodo = defId == "saldo-731" ? periodo : null;
        _tabla.SetValue(AutomationProperties.NameProperty, "Detalle de registros");
        Construir();
        _ = CargarAsync();
    }

    public void Detener() { try { _cts?.Cancel(); } catch { } }

    private void Construir()
    {
        var def = DefinicionesAnaliticas.PorId(_defId);
        var raiz = new Grid();
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var cab = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        raiz.Children.Add(cab);
        Grid.SetRow(cab, 0);
        var btnVolver = new Button { Content = "← Volver al dashboard", Padding = new Thickness(10, 6, 10, 6), VerticalAlignment = VerticalAlignment.Center };
        btnVolver.Click += (_, _) => { Detener(); _alVolver(); };
        DockPanel.SetDock(btnVolver, Dock.Left);
        cab.Children.Add(btnVolver);
        var id = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        id.Children.Add(new TextBlock { Text = def?.Nombre ?? _defId, FontSize = 18, FontWeight = FontWeights.SemiBold });
        id.Children.Add(_txtContexto);
        cab.Children.Add(id);

        var zonaDesglose = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        zonaDesglose.Children.Add(new TextBlock { Text = "Desglose", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4), Opacity = 0.85 });
        zonaDesglose.Children.Add(_desglose);
        raiz.Children.Add(zonaDesglose);
        Grid.SetRow(zonaDesglose, 1);

        var paginacion = new DockPanel { Margin = new Thickness(0, 4, 0, 6) };
        DockPanel.SetDock(_txtInfo, Dock.Left);
        paginacion.Children.Add(_txtInfo);
        var der = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        _btnAnterior.Click += (_, _) => { _pagina--; _ = CargarAsync(); };
        _btnSiguiente.Click += (_, _) => { _pagina++; _ = CargarAsync(); };
        _btnExportar.Click += (_, _) => _ = ExportarAsync();
        der.Children.Add(_btnExportar);
        der.Children.Add(new TextBlock { Text = "  ", });
        der.Children.Add(_btnAnterior);
        der.Children.Add(_txtPagina);
        der.Children.Add(_btnSiguiente);
        paginacion.Children.Add(der);
        raiz.Children.Add(paginacion);
        Grid.SetRow(paginacion, 2);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        scroll.Content = _tabla;
        raiz.Children.Add(scroll);
        Grid.SetRow(scroll, 3);

        ActualizarContexto();
        Content = raiz;
    }

    private void ActualizarContexto()
    {
        var partes = new List<string> { $"Ejercicio {_ejercicio}" };
        partes.Add(_mes is int m ? "Período " + ProveedorAnaliticoSql.NombreMes(m) : "Todos los períodos del ejercicio");
        if (_prefijoCuenta is { Length: > 0 }) partes.Add("Cuentas con prefijo " + _prefijoCuenta);
        if (_prefijoSub is { Length: > 0 }) partes.Add("Subelementos con prefijo " + _prefijoSub);
        if (_corteEjercicio is int ce) partes.Add($"Movimientos acumulados hasta {ce}/{_cortePeriodo:00} (regla acumulativa)");
        var rf = _filtros.Resumen();
        if (rf.Length > 0) partes.Add(rf);
        _txtContexto.Text = string.Join(" · ", partes);
    }

    private async Task CargarAsync()
    {
        Detener();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        try
        {
            _txtInfo.Text = "Consultando…";
            _btnAnterior.IsEnabled = _pagina > 1;

            // desglose solo cuando la definición lo publica (misión §22: total → código → registros)
            if (_desglose.Children.Count == 0 && _defId is "salarios-50" or "saldo-731" or "nominales-800-900" or "ventas-900")
            {
                List<FilaDesglose>? filas = null;
                if (_defId == "salarios-50" && _prefijoSub is { Length: > 0 }) filas = await _prov.DesglosePorSubelementoAsync(_prefijoSub, _ejercicio, _mes, ct, _filtros);
                else if (_defId == "saldo-731") filas = await _prov.DesglosePorCuentaAsync("731", _ejercicio, null, ct, _filtros);
                else if (_defId == "ventas-900" && _prefijoCuenta is { Length: > 0 }) filas = await _prov.DesglosePorCuentaAsync(_prefijoCuenta, _ejercicio, _mes, ct, _filtros);
                if (filas is { Count: > 0 }) ConstruirDesglose(filas);
            }

            _resultado = await _prov.DetalleAsync(_prefijoCuenta, _prefijoSub, _defId == "saldo-731" ? null : _ejercicio,
                _defId == "saldo-731" ? null : _mes, _pagina, PorPagina, ct, _corteEjercicio, _cortePeriodo, _filtros);
            if (!_resultado.Exito)
            {
                _txtInfo.Text = "Error: " + _resultado.Error;
                return;
            }
            _total = _resultado.TotalFilas;
            ConstruirTabla(_resultado);
            _txtInfo.Text = $"{_total:N0} registros · página {_pagina} de {_resultado.TotalPaginas} · filtros: " + _txtContexto.Text;
            _txtPagina.Text = $" {_pagina}/{_resultado.TotalPaginas} ";
            _btnAnterior.IsEnabled = _pagina > 1;
            _btnSiguiente.IsEnabled = _pagina < _resultado.TotalPaginas;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _txtInfo.Text = "Error: " + ex.Message; }
    }

    private void ConstruirDesglose(List<FilaDesglose> filas)
    {
        _desglose.Children.Clear();
        var lv = new ListView { MaxHeight = 220 };
            lv.SetValue(AutomationProperties.NameProperty, "Desglose por código");
        var gv = new GridView();
        gv.Columns.Add(new GridViewColumn { Header = "Código", DisplayMemberBinding = new Binding("Codigo"), Width = 90 });
        gv.Columns.Add(new GridViewColumn { Header = "Descripción", DisplayMemberBinding = new Binding("Descripcion"), Width = 220 });
        gv.Columns.Add(new GridViewColumn { Header = "Registros", DisplayMemberBinding = new Binding("Registros"), Width = 70 });
        gv.Columns.Add(new GridViewColumn { Header = "Acumulado", DisplayMemberBinding = new Binding("Acumulado") { StringFormat = "N2" }, Width = 110 });
        lv.View = gv;
        lv.ItemsSource = filas;
        lv.MouseDoubleClick += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject d && ItemsControl.ItemsControlFromItemContainer(d) is ListView l && l.SelectedItem is FilaDesglose f)
            {
                // profundiza al código exacto elegido (misión §22: código → registros)
                if (_defId == "salarios-50") _prefijoSub = f.Codigo;
                else _prefijoCuenta = f.Codigo;
                _pagina = 1;
                ActualizarContexto();
                _desglose.Children.Clear();
                _ = CargarAsync();
            }
        };
        _desglose.Children.Add(new TextBlock { Text = "Doble clic (o usar los registros de abajo) para profundizar en un código concreto.", FontSize = 10, Opacity = 0.6, Margin = new Thickness(0, 2, 0, 4) });
        _desglose.Children.Add(lv);
    }

    private void ConstruirTabla(ConsultaResultado r)
    {
        var gv = new GridView();
        foreach (var c in r.Columnas)
        {
            var b = new Binding("[" + c + "]") { Mode = BindingMode.OneWay };
            gv.Columns.Add(new GridViewColumn { Header = c, DisplayMemberBinding = b, Width = c == "Cuenta" ? 110 : 100 });
        }
        _tabla.View = gv;
        _tabla.ItemsSource = r.Filas;
    }

    private async Task ExportarAsync()
    {
        if (_resultado is null || !_resultado.Exito) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"dashboard_{_defId}_{_ejercicio}_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            Filter = "CSV (*.csv)|*.csv",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _txtInfo.Text = "Exportando en flujo…";
            long total = 0;
            var op = new OpcionesCsv();
            var sb = new System.Text.StringBuilder();
            // MISIÓN 013 P3 (ADR-005): contrato RFC 4180 compartido — CRLF, escape,
            // decimales invariantes, encabezado de contexto (plantilla/widget/filtros/fecha).
            ExportadorCsv.EscribirEncabezadoContexto(sb, _plantillaNombre, _widgetTitulo, _ejercicio, _mes,
                (_defId == "saldo-731" ? "corte " : "") + _filtros.Resumen(), op);
            ExportadorCsv.EscribirFila(sb, _resultado.Columnas, op);
            await _prov.DetalleEnFlujoAsync(_prefijoCuenta, _prefijoSub, _defId == "saldo-731" ? null : _ejercicio,
                _defId == "saldo-731" ? null : _mes, fila =>
            {
                var campos = new string[_resultado.Columnas.Count];
                for (int i = 0; i < _resultado.Columnas.Count; i++)
                    campos[i] = ExportadorCsv.Formatear(fila.TryGetValue(_resultado.Columnas[i], out var v) ? v : null, op.NullTexto);
                lock (sb) ExportadorCsv.EscribirFila(sb, campos, op);
                Interlocked.Increment(ref total);
            }, _cts!.Token, _corteEjercicio, _cortePeriodo, _filtros);
            System.IO.File.WriteAllBytes(dlg.FileName, ExportadorCsv.ABytes(sb.ToString(), op)); // UTF-8 + BOM
            _txtInfo.Text = $"Exportadas {total:N0} filas con los filtros del detalle → {System.IO.Path.GetFileName(dlg.FileName)}";
            ((MainWindow)Application.Current.MainWindow).Notificar($"Exportación completada: {total:N0} filas");
        }
        catch (Exception ex)
        {
            _txtInfo.Text = "Error al exportar: " + ex.Message;
            ((MainWindow)Application.Current.MainWindow).Notificar("Error al exportar: " + ex.Message, "error");
        }
    }
}
