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
/// </summary>
public sealed class DetalleComponenteView : UserControl
{
    private readonly ComponenteAnalitico _componente;
    private readonly int _ejercicio, _mes;
    private readonly DatosContables _datos;
    private readonly EvaluadorComponentes _ev;
    private readonly MotorContableSql _motorSql;
    private readonly Action _alVolver;
    private readonly ListView _tabla = new() { MinHeight = 200, MaxHeight = 520 };
    private readonly TextBlock _txtInfo = new() { FontSize = 11, Opacity = 0.75 };
    private readonly TextBlock _txtContexto = new() { FontSize = 11, Opacity = 0.8, TextWrapping = TextWrapping.Wrap };
    private readonly Button _btnAnterior = new() { Content = "◀", Padding = new Thickness(8, 3, 8, 3) };
    private readonly Button _btnSiguiente = new() { Content = "▶", Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBlock _txtPagina = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 11 };
    private readonly Button _btnExportar = new() { Content = "Exportar CSV", Padding = new Thickness(10, 3, 10, 3) };
    private readonly StackPanel _desglose = new();
    private int _pagina = 1;
    private const int PorPagina = 200;
    private string? _prefijoDetalle;

    public DetalleComponenteView(ComponenteAnalitico componente, int ejercicio, int mes, DatosContables datos,
        MotorContableSql motorSql, Action alVolver)
    {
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

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _tabla.SetValue(AutomationProperties.NameProperty, "Registros del componente");
        scroll.Content = _tabla;
        raiz.Children.Add(scroll);
        Grid.SetRow(scroll, 3);

        _txtContexto.Text = $"Ejercicio {_ejercicio} · período {DataExtractor.Core.Analytics.ProveedorAnaliticoSql.NombreMes(_mes)} · " + _componente.Descripcion;
        Content = raiz;
    }

    private async Task CargarAsync()
    {
        try
        {
            _txtInfo.Text = "Consultando…";
            if (_desglose.Children.Count == 0) ConstruirDesglose();
            var prefijo = _prefijoDetalle ?? (_componente.Tipo == TipoComponente.Kpi ? _componente.CuentaKpi?.Prefijo : "0");
            if (string.IsNullOrEmpty(prefijo)) { _txtInfo.Text = "Sin cuenta configurada."; return; }
            var incluirCierres = false; // por defecto el detalle muestra movimientos ordinarios del ejercicio
            var r = await _motorSql.DetalleAsync(prefijo, _ejercicio, null, incluirCierres, _pagina, PorPagina, CancellationToken.None);
            if (!r.Exito) { _txtInfo.Text = "Error: " + r.Error; return; }
            var gv = new GridView();
            foreach (var c in r.Columnas)
                gv.Columns.Add(new GridViewColumn { Header = c, DisplayMemberBinding = new Binding("[" + c + "]"), Width = 110 });
            _tabla.View = gv;
            _tabla.ItemsSource = r.Filas;
            _txtInfo.Text = $"{r.TotalFilas:N0} registros de «{prefijo}*» · página {_pagina} de {r.TotalPaginas}";
            _txtPagina.Text = $" {_pagina}/{r.TotalPaginas} ";
            _btnAnterior.IsEnabled = _pagina > 1;
            _btnSiguiente.IsEnabled = _pagina < r.TotalPaginas;
        }
        catch (Exception ex) { _txtInfo.Text = "Error: " + ex.Message; }
    }

    private void ConstruirDesglose()
    {
        if (_componente.Tipo == TipoComponente.Kpi)
        {
            var r = _ev.EvaluarKpi(_componente, _datos, _ejercicio, _mes);
            var sp = new StackPanel();
            if (r.Error != null) { sp.Children.Add(new TextBlock { Text = "Error: " + r.Error, Foreground = Brushes.IndianRed }); _desglose.Children.Add(sp); return; }
            sp.Children.Add(new TextBlock
            {
                Text = $"Valor {r.Valor:N2} · anterior {r.ValorAnterior:N2} · variación {r.VariacionAbsoluta:N2} ({r.VariacionPorcentual:0.##}%)",
                FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4),
            });
            var lv = new ListView { MaxHeight = 240 };
            lv.SetValue(AutomationProperties.NameProperty, "Cuentas participantes del KPI");
            var gv = new GridView();
            gv.Columns.Add(new GridViewColumn { Header = "Cuenta", DisplayMemberBinding = new Binding("Cuenta"), Width = 90 });
            gv.Columns.Add(new GridViewColumn { Header = "Descripción", DisplayMemberBinding = new Binding("Descripcion"), Width = 200 });
            gv.Columns.Add(new GridViewColumn { Header = "Saldo", DisplayMemberBinding = new Binding("Valor") { StringFormat = "N2" }, Width = 130 });
            gv.Columns.Add(new GridViewColumn { Header = "Registros", DisplayMemberBinding = new Binding("Registros"), Width = 70 });
            lv.View = gv;
            var motor = new MotorSaldos();
            var clasif = new AccountingClassificationEngine();
            var filas = new List<DetalleOperando>();
            var prefijo = _componente.CuentaKpi?.Prefijo.Trim() ?? "";
            var generales = new SortedSet<string>(_datos.Movimientos.Where(m => m.Cuenta.StartsWith(prefijo)).Select(m => m.Cuenta.Length >= 3 ? m.Cuenta[..3] : m.Cuenta));
            foreach (var g in generales)
            {
                var s = motor.Saldo(_datos, g, _ejercicio, _mes);
                filas.Add(new DetalleOperando { Etiqueta = g, Cuenta = g, Valor = s.Valor, Registros = s.RegistrosConsiderados, Saldo = s });
            }
            lv.ItemsSource = filas.Select(f => new { f.Cuenta, Descripcion = clasif.DescripcionRango(f.Cuenta) ?? "", f.Valor, f.Registros }).ToList();
            lv.MouseDoubleClick += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && ItemsControl.ItemsControlFromItemContainer(d) is ListView l && l.SelectedItem is { } item)
                {
                    var cta = (string)item.GetType().GetProperty("Cuenta")!.GetValue(item)!;
                    _prefijoDetalle = cta; _pagina = 1; _ = CargarAsync();
                }
            };
            sp.Children.Add(lv);
            _desglose.Children.Add(sp);
        }
        else if (_componente.ModoCuentaIndividual)
        {
            var rs = _ev.EvaluarCuadreIndividual(_componente, _datos, _ejercicio, _mes);
            var lv = new ListView { MaxHeight = 300 };
            lv.SetValue(AutomationProperties.NameProperty, "Evaluación individual por cuenta");
            var gv = new GridView();
            gv.Columns.Add(new GridViewColumn { Header = "Cuenta", DisplayMemberBinding = new Binding("Cuenta"), Width = 90 });
            gv.Columns.Add(new GridViewColumn { Header = "Estado", DisplayMemberBinding = new Binding("Estado"), Width = 130 });
            gv.Columns.Add(new GridViewColumn { Header = "Obtenido", DisplayMemberBinding = new Binding("Obtenido") { StringFormat = "N2" }, Width = 120 });
            gv.Columns.Add(new GridViewColumn { Header = "Esperado", DisplayMemberBinding = new Binding("Esperado") { StringFormat = "N2" }, Width = 100 });
            gv.Columns.Add(new GridViewColumn { Header = "Diferencia", DisplayMemberBinding = new Binding("Diferencia") { StringFormat = "N2" }, Width = 110 });
            lv.View = gv;
            lv.ItemsSource = rs.Select(x => new { x.Cuenta, Estado = x.Resultado.Estado.ToString(), x.Resultado.Obtenido, x.Resultado.Esperado, x.Resultado.Diferencia }).ToList();
            lv.MouseDoubleClick += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && ItemsControl.ItemsControlFromItemContainer(d) is ListView l && l.SelectedItem is { } item)
                {
                    var cta = (string)item.GetType().GetProperty("Cuenta")!.GetValue(item)!;
                    _prefijoDetalle = cta; _pagina = 1; _ = CargarAsync();
                }
            };
            _desglose.Children.Add(lv);
        }
        else
        {
            var r = _ev.EvaluarCuadre(_componente, _datos, _ejercicio, _mes);
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = $"Estado {r.Estado} · esperado {r.Esperado:N2} · obtenido {r.Obtenido:N2} · diferencia {r.Diferencia:N2} · tolerancia {_componente.Tolerancia:0.##}",
                FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = r.Estado == EstadoCuadre.Incumple ? new SolidColorBrush(Color.FromRgb(196, 43, 28)) : null,
            });
            var lv = new ListView { MaxHeight = 240, Margin = new Thickness(0, 6, 0, 0) };
            var gv = new GridView();
            gv.Columns.Add(new GridViewColumn { Header = "Operando", DisplayMemberBinding = new Binding("Etiqueta"), Width = 180 });
            gv.Columns.Add(new GridViewColumn { Header = "Valor", DisplayMemberBinding = new Binding("Valor") { StringFormat = "N2" }, Width = 130 });
            gv.Columns.Add(new GridViewColumn { Header = "Registros", DisplayMemberBinding = new Binding("Registros"), Width = 80 });
            lv.View = gv;
            lv.ItemsSource = r.Detalle.ToList();
            sp.Children.Add(lv);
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
            if (_componente.Tipo == TipoComponente.Cuadre)
            {
                DataExtractor.Core.Analytics.ExportadorCsv.EscribirFila(sb, new[] { "Cuenta", "Estado", "Esperado", "Obtenido", "Diferencia" }, op);
                if (_componente.ModoCuentaIndividual)
                    foreach (var (cuenta, r) in _ev.EvaluarCuadreIndividual(_componente, _datos, _ejercicio, _mes))
                        DataExtractor.Core.Analytics.ExportadorCsv.EscribirFila(sb, new[]
                        {
                            cuenta, r.Estado.ToString(),
                            DataExtractor.Core.Analytics.ExportadorCsv.Formatear(r.Esperado),
                            DataExtractor.Core.Analytics.ExportadorCsv.Formatear(r.Obtenido),
                            DataExtractor.Core.Analytics.ExportadorCsv.Formatear(r.Diferencia),
                        }, op);
                else
                {
                    var r = _ev.EvaluarCuadre(_componente, _datos, _ejercicio, _mes);
                    DataExtractor.Core.Analytics.ExportadorCsv.EscribirFila(sb, new[]
                    {
                        "(global)", r.Estado.ToString(),
                        DataExtractor.Core.Analytics.ExportadorCsv.Formatear(r.Esperado),
                        DataExtractor.Core.Analytics.ExportadorCsv.Formatear(r.Obtenido),
                        DataExtractor.Core.Analytics.ExportadorCsv.Formatear(r.Diferencia),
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
                            valor is null ? "" : DataExtractor.Core.Analytics.ExportadorCsv.Formatear(valor),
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
