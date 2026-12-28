using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DataExtractor.Core.Data;
using DataExtractor.Core.Analytics;
using DataExtractor.Platform.Runtime;

namespace DataExtractor.App.Views;

/// <summary>
/// Espacio de trabajo de una consulta específica (MISIÓN 008 — UX/UI).
/// Muestra filtros dinámicos, ejecuta la consulta SQL integrada, pagina los
/// resultados y permite exportación en flujo.
///
/// La lógica de datos (SQL, filtros, exportación, cancelación) es EXACTAMENTE
/// la de MISIÓN 005; aquí solo cambia la presentación: cabecera con identidad
/// completa de la consulta, chip de entorno, estados explícitos de vacío/sin
/// conexión, barra única de resultados junto a la paginación y columnas
/// alineadas para información contable (importes/cantidades a la derecha,
/// fechas con formato, columnas de texto proporcionales).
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
        Services.EstadoEntornoUi.Aplicar(ChipEntornoTexto, ChipEntornoPunto);
        AppState.Instance.EstadoCambio += () => Dispatcher.Invoke(() =>
            Services.EstadoEntornoUi.Aplicar(ChipEntornoTexto, ChipEntornoPunto));
    }

    public EspacioConsultaView(ConsultaDefinicion definicion)
        : this()
    {
        CargarConsulta(definicion);
    }

    /// <summary>Carga (o recarga) la definición de consulta en este espacio.</summary>
    internal void CargarConsulta(ConsultaDefinicion definicion)
    {
        _definicion = definicion;

        TxtNombreConsulta.Text = definicion.Nombre;
        TxtCategoria.Text = ConsultaTarjetaVm.CategoriaDeId(definicion.Id);
        TxtObjetoSql.Text = $"{definicion.ObjetoSql} · {definicion.TipoOrigen}";
        TxtDescripcion.Text = definicion.Descripcion;
        TxtDescripcion.Visibility = string.IsNullOrEmpty(definicion.Descripcion)
            ? Visibility.Collapsed : Visibility.Visible;
        IconoConsulta.Geometry = Application.Current.TryFindResource(definicion.IconoKey) as System.Windows.Media.Geometry
            ?? (System.Windows.Media.Geometry)FindResource("Icon.Datos.Tabla");

        PanelFiltros.Children.Clear();
        _controlesFiltro.Clear();
        ConstruirFiltros();
        _ = PoblarCombosCatalogoAsync(definicion.Id); // MISIÓN 012: catálogos reales desde SQL (no bloquea la UI)
        TxtContadorFiltros.Text = definicion.CamposFiltrables.Count == 0
            ? "" : $"· {definicion.CamposFiltrables.Count} campos";

        CbPorPagina.SelectedItem = CbPorPagina.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => i.Content?.ToString() == definicion.PaginaPorDefecto.ToString())
            ?? CbPorPagina.Items[1];

        GridResultados.Columns.Clear();
        GridResultados.ItemsSource = null;
        _resultadoActual = null;
        MostrarEstadoSegunEntorno();
    }

    /// <summary>
    /// Estados explícitos (§5): sin conexión SQL nunca se presentan datos
    /// ficticios como reales; con conexión, estado vacío antes de consultar.
    /// </summary>
    private void MostrarEstadoSegunEntorno()
    {
        EstadoSinConexion.Visibility = Visibility.Collapsed;
        EstadoVacio.Visibility = Visibility.Collapsed;
        if (_resultadoActual is not null) return;
        if (AppState.Instance.ConsultaEjecutor is null)
            EstadoSinConexion.Visibility = Visibility.Visible;
        else
            EstadoVacio.Visibility = Visibility.Visible;
        TxtInfoPagina.Text = "Sin resultados";
        TxtPaginaActual.Text = "";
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
                // Fecha: Desde / Hasta (dos controles etiquetados)
                var wrap = new StackPanel { Orientation = Orientation.Horizontal };
                var spDesde = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
                spDesde.Children.Add(new TextBlock
                {
                    Text = "Desde",
                    FontSize = 10,
                    Margin = new Thickness(0, 0, 0, 2),
                    Foreground = (System.Windows.Media.Brush)FindResource("TextFillColorSecondaryBrush"),
                });
                var dpDesde = new DatePicker { Width = 125 };
                spDesde.Children.Add(dpDesde);
                var spHasta = new StackPanel();
                spHasta.Children.Add(new TextBlock
                {
                    Text = "Hasta (incluido)",
                    FontSize = 10,
                    Margin = new Thickness(0, 0, 0, 2),
                    Foreground = (System.Windows.Media.Brush)FindResource("TextFillColorSecondaryBrush"),
                });
                var dpHasta = new DatePicker { Width = 125 };
                spHasta.Children.Add(dpHasta);
                wrap.Children.Add(spDesde);
                wrap.Children.Add(spHasta);
                ctrl = wrap;
                _controlesFiltro[paramName + "_desde"] = dpDesde;
                _controlesFiltro[paramName + "_hasta"] = dpHasta;
            }
            else if (campo.Equals("Estado", StringComparison.OrdinalIgnoreCase) ||
                     campo.Equals("Moneda", StringComparison.OrdinalIgnoreCase) ||
                     campo.Equals("Almacen", StringComparison.OrdinalIgnoreCase) ||
                     campo.EndsWith("Estado", StringComparison.OrdinalIgnoreCase) ||
                     campo.EndsWith("Moneda", StringComparison.OrdinalIgnoreCase))
            {
                var cb = new ComboBox { Width = 160 };
                cb.Items.Add(new ComboBoxItem { Content = "(todos)" });
                ctrl = cb;
                _controlesFiltro[paramName] = cb;
            }
            else
            {
                var txt = new TextBox { Width = 160 };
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
                Foreground = (System.Windows.Media.Brush)FindResource("TextFillColorSecondaryBrush"),
                FontStyle = FontStyles.Italic,
                Margin = new Thickness(0, 8, 0, 0)
            });
        }
    }

    // ───────── MISIÓN 012: población de catálogos reales (SQL Server) ─────────
    // Los ComboBox dejan de mostrar solo «(todos)»: se cargan en segundo plano con los
    // valores DISTINCT reales de la vista correspondiente (whitelist del proveedor),
    // con cancelación al cambiar de consulta y sin bloquear la interfaz.
    private async Task PoblarCombosCatalogoAsync(string consultaId)
    {
        var cs = DataExtractor.Platform.Runtime.AppState.Instance.CadenaConexionActiva;
        if (string.IsNullOrEmpty(cs)) return; // sin conexión: el ComboBox queda en «(todos)»
        var destinos = DestinosCatalogo(consultaId);
        if (destinos.Count == 0) return;
        try
        {
            var prov = new ProveedorAnaliticoSql(cs, 30);
            foreach (var kv in destinos)
            {
                if (_controlesFiltro.TryGetValue(kv.Key, out var ctrl) && ctrl is ComboBox cb)
                {
                    var valores = await prov.CatalogoDistintoAsync(kv.Value.vista, kv.Value.columna, 500, CancellationToken.None);
                    await Dispatcher.InvokeAsync(() =>
                    {
                        foreach (var v in valores)
                            cb.Items.Add(new ComboBoxItem { Content = v });
                    });
                }
            }
        }
        catch { /* sin catálogo disponible: los filtros siguen siendo texto válido «(todos)» */ }
    }

    private static Dictionary<string, (string vista, string columna)> DestinosCatalogo(string consultaId) => consultaId switch
    {
        "afzas80000" => new() { ["@Estado"] = ("dbo.Afzas80000", "Estado Dcto"), ["@Moneda"] = ("dbo.Afzas80000", "MONEDA") },
        "ventas" => new() { ["@Almacen"] = ("dbo.Aventas", "ALMAC") },
        "disponibilidad" => new() { ["@Almacen"] = ("dbo.ADisponta", "NombAlm") },
        "compras" => new() { ["@Almacen"] = ("dbo.Acompras", "NombAlmacen") },
        "actaconcproducc" => new() { ["@CodAlmacen"] = ("dbo.AactaConcProducc", "CodAlm") },
        "invgastoccosto" => new() { ["@Almacen"] = ("dbo.AInvGastoCCosto", "Almacen") },
        _ => new(),
    };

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

        // D-011-1b (MISIÓN 011): declarar TODOS los parámetros de la definición con
        // valor null (los fijados por el usuario se sobrescriben abajo). Sin esto,
        // el SQL referencia @X sin declarar y SQL Server falla con el error 137
        // «Must declare the scalar variable» en cuanto falta algún filtro.
        foreach (var kv in _definicion.ParametrosNulos())
            filtros.Parametros[kv.Key] = kv.Value;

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
            MostrarEstadoSegunEntorno();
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
        EstadoSinConexion.Visibility = Visibility.Collapsed;
        EstadoVacio.Visibility = Visibility.Collapsed;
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
            if (_resultadoActual is null)
                MostrarEstadoSegunEntorno();
        }
    }

    private void MostrarResultados()
    {
        if (_resultadoActual is null) return;

        EstadoSinConexion.Visibility = Visibility.Collapsed;
        EstadoVacio.Visibility = Visibility.Collapsed;

        // Columnas dinámicas con alineación profesional (§4): importes y
        // cantidades a la derecha con formato numérico; fechas con formato
        // corto; identificadores compactos; texto proporcional.
        GridResultados.Columns.Clear();
        foreach (var col in _resultadoActual.Columnas)
        {
            var txtCol = new DataGridTextColumn
            {
                Header = col,
                Binding = new Binding("[" + col + "]") { TargetNullValue = "" },
            };

            if (EsColumnaImporte(col))
            {
                txtCol.Binding.StringFormat = "N2";
                txtCol.Width = new DataGridLength(110);
                txtCol.ElementStyle = EstiloAlineado(HorizontalAlignment.Right);
            }
            else if (EsColumnaCantidad(col))
            {
                txtCol.Binding.StringFormat = "N2";
                txtCol.Width = new DataGridLength(110);
                txtCol.ElementStyle = EstiloAlineado(HorizontalAlignment.Right);
            }
            else if (EsColumnaFecha(col))
            {
                txtCol.Binding.StringFormat = "dd/MM/yyyy";
                txtCol.Width = new DataGridLength(105);
            }
            else if (EsColumnaIdentificador(col))
            {
                txtCol.Width = new DataGridLength(95);
                txtCol.ElementStyle = EstiloAlineado(HorizontalAlignment.Right);
            }
            else
            {
                txtCol.Width = new DataGridLength(1, DataGridLengthUnitType.Star);
                txtCol.MinWidth = 140;
            }
            GridResultados.Columns.Add(txtCol);
        }

        // Filas como diccionarios expuestos vía ICustomTypeDescriptor para binding indexado
        var filasView = _resultadoActual.Filas.Select(f => new FilaResultado(f)).ToList();
        GridResultados.ItemsSource = filasView;

        // Barra única de resultados (junto a la paginación, sin caja aparte).
        TxtInfoPagina.Text = $"{_resultadoActual.TotalFilas:N0} registros · {_resultadoActual.Duracion.TotalMilliseconds:0} ms";
        TxtPaginaActual.Text = $"Página {_resultadoActual.Pagina} de {_resultadoActual.TotalPaginas}";
    }

    /// <summary>Importes/valores monetarios: derecha con formato N2.</summary>
    private static bool EsColumnaImporte(string col) =>
        col.Contains("Importe", StringComparison.OrdinalIgnoreCase);

    /// <summary>Cantidades y saldos: derecha con formato N2.</summary>
    private static bool EsColumnaCantidad(string col) =>
        col.Contains("Cantidad", StringComparison.OrdinalIgnoreCase)
        || col.Contains("Adeudo", StringComparison.OrdinalIgnoreCase)
        || col.Contains("Saldo", StringComparison.OrdinalIgnoreCase);

    /// <summary>Fechas: formato corto dd/MM/yyyy.</summary>
    private static bool EsColumnaFecha(string col) =>
        col.Contains("Fecha", StringComparison.OrdinalIgnoreCase);

    /// <summary>Identificadores numéricos (nº documento, cuenta, acta): compactos.</summary>
    private static bool EsColumnaIdentificador(string col) =>
        col.Contains("Numero", StringComparison.OrdinalIgnoreCase)
        || col.Contains("Acta", StringComparison.OrdinalIgnoreCase)
        || col.Equals("Cuenta", StringComparison.OrdinalIgnoreCase);

    private static Style EstiloAlineado(HorizontalAlignment alineacion) => new()
    {
        TargetType = typeof(TextBlock),
        Setters = { new Setter(TextBlock.HorizontalAlignmentProperty, alineacion) },
    };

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
        _resultadoActual = null;
        MostrarEstadoSegunEntorno();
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
