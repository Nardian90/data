using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DataExtractor.Core.Data;
using DataExtractor.Platform.Runtime;

namespace DataExtractor.App.Views;

/// <summary>
/// Espacio de trabajo de una consulta específica.
/// Muestra filtros dinámicos, ejecuta la consulta SQL integrada, pagina los
/// resultados y permite exportación en flujo.
/// </summary>
public partial class EspacioConsultaView : UserControl
{
    private ConsultaDefinicion _definicion;
    private readonly Dictionary<string, FrameworkElement> _controlesFiltro = new();
    private CancellationTokenSource? _cts;
    private ConsultaResultado? _resultadoActual;

    public EspacioConsultaView()
    {
        InitializeComponent();
        _definicion = new ConsultaDefinicion
        {
            Id = "vacío",
            Nombre = "Sin consulta",
            ObjetoSql = "",
            TipoOrigen = "",
            Disponibilidad = "",
            Descripcion = "",
            Columnas = new List<string>(),
            CamposFiltrables = new List<string>(),
            SqlSelect = "",
            SqlCount = "",
            ColumnasOrden = new List<string>(),
        };
    }

    public EspacioConsultaView(ConsultaDefinicion definicion)
        : this()
    {
        _definicion = definicion;

        TxtNombreConsulta.Text = definicion.Nombre;
        TxtObjetoSql.Text = $"Objeto SQL: {definicion.ObjetoSql} ({definicion.TipoOrigen})";

        ConstruirFiltros();
        CbPorPagina.SelectedItem = CbPorPagina.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => i.Content?.ToString() == definicion.PaginaPorDefecto.ToString())
            ?? CbPorPagina.Items[1];
    }

    /// <summary>Carga (o recarga) la definición de consulta en este espacio.</summary>
    internal void CargarConsulta(ConsultaDefinicion definicion)
    {
        _definicion = definicion;
        TxtNombreConsulta.Text = definicion.Nombre;
        TxtObjetoSql.Text = $"Objeto SQL: {definicion.ObjetoSql} ({definicion.TipoOrigen})";

        PanelFiltros.Children.Clear();
        _controlesFiltro.Clear();
        ConstruirFiltros();

        CbPorPagina.SelectedItem = CbPorPagina.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => i.Content?.ToString() == definicion.PaginaPorDefecto.ToString())
            ?? CbPorPagina.Items[1];

        GridResultados.Columns.Clear();
        GridResultados.ItemsSource = null;
        PanelResumen.Visibility = Visibility.Collapsed;
        _resultadoActual = null;
    }

    // ───────────── Filtros dinámicos ─────────────

    private void ConstruirFiltros()
    {
        foreach (var campo in _definicion.CamposFiltrables)
        {
            var sp = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 16, 0) };

            var lbl = new TextBlock
            {
                Text = campo,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = (System.Windows.Media.Brush)FindResource("TextFillColorSecondaryBrush"),
                Margin = new Thickness(0, 0, 0, 4)
            };
            sp.Children.Add(lbl);

            FrameworkElement ctrl;
            string paramName = "@" + campo;

            if (campo.Equals("Fecha", StringComparison.OrdinalIgnoreCase) ||
                campo.EndsWith("Fecha", StringComparison.OrdinalIgnoreCase))
            {
                // Fecha: Desde / Hasta (dos controles)
                var dpDesde = new DatePicker { Width = 120, Margin = new Thickness(0, 0, 4, 0) };
                var dpHasta = new DatePicker { Width = 120, Margin = new Thickness(0, 0, 0, 0) };
                var contenedor = new StackPanel { Orientation = Orientation.Horizontal };
                contenedor.Children.Add(dpDesde);
                contenedor.Children.Add(dpHasta);
                ctrl = contenedor;
                _controlesFiltro[paramName + "_desde"] = dpDesde;
                _controlesFiltro[paramName + "_hasta"] = dpHasta;
            }
            else if (campo.Equals("Estado", StringComparison.OrdinalIgnoreCase) ||
                     campo.Equals("Moneda", StringComparison.OrdinalIgnoreCase) ||
                     campo.Equals("Almacen", StringComparison.OrdinalIgnoreCase) ||
                     campo.EndsWith("Estado", StringComparison.OrdinalIgnoreCase) ||
                     campo.EndsWith("Moneda", StringComparison.OrdinalIgnoreCase))
            {
                var cb = new ComboBox { Width = 150, Margin = new Thickness(0, 0, 0, 0) };
                cb.Items.Add(new ComboBoxItem { Content = "(todos)" });
                ctrl = cb;
                _controlesFiltro[paramName] = cb;
            }
            else
            {
                var txt = new TextBox { Width = 150, Margin = new Thickness(0, 0, 0, 0) };
                ctrl = txt;
                _controlesFiltro[paramName] = txt;
            }

            sp.Children.Add(ctrl);
            PanelFiltros.Children.Add(sp);
        }

        // Si no hay filtros definidos, mostrar mensaje
        if (_definicion.CamposFiltrables.Count == 0)
        {
            PanelFiltros.Children.Add(new TextBlock
            {
                Text = "Sin filtros disponibles para esta fuente.",
                FontSize = 11,
                Foreground = (System.Windows.Media.Brush)FindResource("TextFillColorTertiaryBrush"),
                FontStyle = FontStyles.Italic,
                Margin = new Thickness(0, 8, 0, 0)
            });
        }

        // Botón limpiar siempre visible
        var btnLimpiarFiltros = new Button
        {
            Content = "Limpiar filtros",
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(16, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Bottom
        };
        btnLimpiarFiltros.Click += (_, _) => LimpiarFiltros();
        PanelFiltros.Children.Add(btnLimpiarFiltros);
    }

    private void LimpiarFiltros()
    {
        foreach (var kv in _controlesFiltro)
        {
            if (kv.Value is DatePicker dp) dp.SelectedDate = null;
            else if (kv.Value is ComboBox cb) cb.SelectedIndex = 0;
            else if (kv.Value is TextBox tb) tb.Text = "";
        }
    }

    private ConsultaFiltros LeerFiltros()
    {
        var filtros = new ConsultaFiltros
        {
            Pagina = 1,
            PorPagina = int.TryParse(((ComboBoxItem)CbPorPagina.SelectedItem)?.Content?.ToString(), out var n) ? n : 200,
        };

        foreach (var kv in _controlesFiltro)
        {
            object? valor = null;
            string sqlParam = kv.Key; // clave interna del control (ej. "@Fecha_desde", "@Estado")

            // Mapear claves internas de filtro a nombres de parámetro SQL del ConsultaDefinicion.
            // Convención: fecha_desde → FechaIni, fecha_hasta → FechaFin; otros campos usan el nombre tal cual.
            if (sqlParam.EndsWith("_desde", StringComparison.OrdinalIgnoreCase))
                sqlParam = sqlParam.Substring(0, sqlParam.Length - "_desde".Length) + "Ini";
            else if (sqlParam.EndsWith("_hasta", StringComparison.OrdinalIgnoreCase))
                sqlParam = sqlParam.Substring(0, sqlParam.Length - "_hasta".Length) + "Fin";

            if (kv.Value is DatePicker dp && dp.SelectedDate.HasValue)
                valor = dp.SelectedDate.Value;
            else if (kv.Value is ComboBox cb && cb.SelectedItem is ComboBoxItem ci && ci.Content is string s && s != "(todos)")
                valor = s;
            else if (kv.Value is TextBox tb && !string.IsNullOrWhiteSpace(tb.Text))
                valor = tb.Text.Trim();

            if (valor != null)
                filtros.Parametros[sqlParam] = valor;
        }

        return filtros;
    }

    // ───────────── Acciones ─────────────

    private void BtnVolver_Click(object sender, RoutedEventArgs e)
    {
        // Notificar al padre (MainWindow.ConsultasView) para volver a la biblioteca
        var main = (MainWindow)Application.Current.MainWindow;
        main.MostrarBibliotecaConsultas();
    }

    private async void BtnConsultar_Click(object sender, RoutedEventArgs e)
    {
        if (AppState.Instance.ConsultaEjecutor is null)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("No hay conexión SQL activa. Configure la conexión primero.", "error");
            return;
        }

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var filtros = LeerFiltros();

        BtnConsultar.IsEnabled = false;
        BtnExportar.IsEnabled = false;
        Overlay.Visibility = Visibility.Visible;
        BtnCancelar.Visibility = Visibility.Visible;
        Progreso.Visibility = Visibility.Visible;
        PanelResumen.Visibility = Visibility.Collapsed;
        GridResultados.Columns.Clear();
        GridResultados.ItemsSource = null;

        try
        {
            var sqlSelect = _definicion.SqlSelect;
            var sqlCount = _definicion.SqlCount;

            _resultadoActual = await AppState.Instance.ConsultaEjecutor.EjecutarAsync(sqlSelect, sqlCount, filtros, ct);

            if (_resultadoActual.Error is not null)
            {
                ((MainWindow)Application.Current.MainWindow).Notificar(_resultadoActual.Error, "error");
                return;
            }

            MostrarResultados();
            ((MainWindow)Application.Current.MainWindow).Notificar(
                $"Consulta completada: {_resultadoActual.Filas.Count} filas en {_resultadoActual.Duracion.TotalMilliseconds:0} ms");
        }
        catch (OperationCanceledException)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Consulta cancelada por el usuario", "aviso");
        }
        catch (Exception ex)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Error al consultar: " + ex.Message, "error");
        }
        finally
        {
            BtnConsultar.IsEnabled = true;
            BtnExportar.IsEnabled = true;
            Overlay.Visibility = Visibility.Collapsed;
            BtnCancelar.Visibility = Visibility.Collapsed;
            Progreso.Visibility = Visibility.Collapsed;
        }
    }

    private void MostrarResultados()
    {
        if (_resultadoActual is null) return;

        // Columnas dinámicas
        GridResultados.Columns.Clear();
        foreach (var col in _resultadoActual.Columnas)
        {
            var txtCol = new DataGridTextColumn
            {
                Header = col,
                Binding = new Binding("[" + col + "]") { TargetNullValue = "" },
                Width = new DataGridLength(1, DataGridLengthUnitType.Star)
            };
            GridResultados.Columns.Add(txtCol);
        }

        // Filas como diccionarios expuestos vía ICustomTypeDescriptor para binding indexado
        var filasView = _resultadoActual.Filas.Select(f => new FilaResultado(f)).ToList();
        GridResultados.ItemsSource = filasView;

        PanelResumen.Visibility = Visibility.Visible;
        TxtTotalFilas.Text = $"Total: {_resultadoActual.TotalFilas:N0} filas";
        TxtDuracion.Text = $"Duración: {_resultadoActual.Duracion.TotalMilliseconds:0} ms";
        TxtPaginaActual.Text = $"Página {_resultadoActual.Pagina} de {_resultadoActual.TotalPaginas}";
        TxtInfoPagina.Text = $"{_resultadoActual.TotalFilas:N0} registros · {_resultadoActual.Duracion.TotalMilliseconds:0} ms";
    }

    private void BtnCancelar_Click(object sender, RoutedEventArgs e) => _cts?.Cancel();

    private async void BtnExportar_Click(object sender, RoutedEventArgs e)
    {
        if (_definicion is null || string.IsNullOrEmpty(_definicion.SqlSelect))
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("No hay consulta definida para exportar.", "error");
            return;
        }
        if (AppState.Instance.ConsultaEjecutor is null)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("No hay conexión SQL activa. Configure la conexión primero.", "error");
            return;
        }

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"consulta_{_definicion.Id}_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            Filter = "CSV (*.csv)|*.csv",
        };
        if (dlg.ShowDialog() != true) return;

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var filtros = LeerFiltros();
        filtros.Pagina = 1;
        filtros.PorPagina = int.MaxValue; // todas las filas para exportación (sin paginación en SQL)

        BtnExportar.IsEnabled = false;
        BtnConsultar.IsEnabled = false;
        Overlay.Visibility = Visibility.Visible;
        OverlayTxt.Text = "Exportando en flujo…";
        BtnCancelar.Visibility = Visibility.Visible;
        Progreso.Visibility = Visibility.Visible;

        try
        {
            long total = 0;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Join(";", _definicion.Columnas));

            await AppState.Instance.ConsultaEjecutor.LeerEnFlujoAsync(
                _definicion.SqlSelect, filtros,
                fila =>
                {
                    var valores = _definicion.Columnas.Select(c =>
                    {
                        var v = fila.TryGetValue(c, out var val) ? val : null;
                        var txt = v is null ? "" : v.ToString()!;
                        if (txt.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0)
                            txt = "\"" + txt.Replace("\"", "\"\"") + "\"";
                        return txt;
                    });
                    sb.AppendLine(string.Join(";", valores));
                    Interlocked.Increment(ref total);
                    if (total % 5000 == 0)
                        ((MainWindow)Application.Current.MainWindow).Notificar($"Exportando… {total:N0} filas", "aviso");
                },
                n => { /* progreso por bloques */ },
                ct);

            System.IO.File.WriteAllText(dlg.FileName, sb.ToString());
            ((MainWindow)Application.Current.MainWindow).Notificar($"Exportación completada: {total:N0} filas → {System.IO.Path.GetFileName(dlg.FileName)}");
        }
        catch (OperationCanceledException)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Exportación cancelada", "aviso");
        }
        catch (Exception ex)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Error al exportar: " + ex.Message, "error");
        }
        finally
        {
            BtnExportar.IsEnabled = true;
            BtnConsultar.IsEnabled = true;
            Overlay.Visibility = Visibility.Collapsed;
            OverlayTxt.Text = "Consultando…";
            BtnCancelar.Visibility = Visibility.Collapsed;
            Progreso.Visibility = Visibility.Collapsed;
        }
    }

    private void BtnLimpiar_Click(object sender, RoutedEventArgs e)
    {
        LimpiarFiltros();
        GridResultados.Columns.Clear();
        GridResultados.ItemsSource = null;
        PanelResumen.Visibility = Visibility.Collapsed;
        _resultadoActual = null;
    }

    // ───────────── Paginación ─────────────

    private void PagPrimera(object sender, RoutedEventArgs e) => CambiarPagina(1);
    private void PagAnterior(object sender, RoutedEventArgs e)
    {
        if (_resultadoActual is null) return;
        CambiarPagina(Math.Max(1, _resultadoActual.Pagina - 1));
    }
    private void PagSiguiente(object sender, RoutedEventArgs e)
    {
        if (_resultadoActual is null) return;
        CambiarPagina(Math.Min(_resultadoActual.TotalPaginas, _resultadoActual.Pagina + 1));
    }
    private void PagUltima(object sender, RoutedEventArgs e)
    {
        if (_resultadoActual is null) return;
        CambiarPagina(_resultadoActual.TotalPaginas);
    }
    private void CbPorPagina_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_resultadoActual is null) return;
        CambiarPagina(1);
    }

    private async void CambiarPagina(int pagina)
    {
        if (AppState.Instance.ConsultaEjecutor is null || _resultadoActual is null) return;

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var filtros = LeerFiltros();
        filtros.Pagina = pagina;
        filtros.PorPagina = int.TryParse(((ComboBoxItem)CbPorPagina.SelectedItem)?.Content?.ToString(), out var n) ? n : 200;

        Overlay.Visibility = Visibility.Visible;
        Progreso.Visibility = Visibility.Visible;

        try
        {
            _resultadoActual = await AppState.Instance.ConsultaEjecutor.EjecutarAsync(
                _definicion.SqlSelect, _definicion.SqlCount, filtros, ct);
            if (_resultadoActual.Error is not null)
            {
                ((MainWindow)Application.Current.MainWindow).Notificar(_resultadoActual.Error, "error");
                return;
            }
            MostrarResultados();
        }
        catch (Exception ex)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Error al cambiar de página: " + ex.Message, "error");
        }
        finally
        {
            Overlay.Visibility = Visibility.Collapsed;
            Progreso.Visibility = Visibility.Collapsed;
        }
    }

    // ───────────── Fila de resultado para binding indexado ─────────────

    private sealed class FilaResultado : System.ComponentModel.INotifyPropertyChanged
    {
        private readonly Dictionary<string, object?> _valores;
        public FilaResultado(Dictionary<string, object?> valores) => _valores = valores;
        public object? this[string columna] =>
            _valores.TryGetValue(columna, out var v) ? v : null;
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }
}
