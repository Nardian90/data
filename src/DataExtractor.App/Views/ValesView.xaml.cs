using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DataExtractor.Platform.Runtime;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using DataExtractor.Core.Services;
using Microsoft.Win32;

namespace DataExtractor.App.Views;

public partial class ValesView : UserControl
{
    private CancellationTokenSource? _cts;
    private ValesFiltros _filtrosActuales = new();
    private ValesTotales? _totales;
    private List<CatalogoItem> _conceptos = new();
    private readonly HashSet<int> _conceptosSel = new();
    private string _orden = "fecha";
    private bool _ordenDesc;

    public ValesView()
    {
        InitializeComponent();
        DpDesde.SelectedDate = new DateTime(2019, 6, 1);
        DpHasta.SelectedDate = DateTime.Today;
        Grid.ItemsSource = Vales;
        CbAlmacen.Items.Add(new ComboBoxItem { Content = "(todos)" });
        CbEstado.Items.Add(new ComboBoxItem { Content = "(todos)" });
        CbArea.Items.Add(new ComboBoxItem { Content = "(todas)" });
        CbResponsable.Items.Add(new ComboBoxItem { Content = "(todos)" });
        AppState.Instance.EstadoCambio += () => Dispatcher.InvokeAsync(CargarCatalogos);
    }

    public ObservableCollection<ValeSalida> Vales { get; } = new();

    // ───────────── Catálogos ─────────────

    /// <summary>PR #5/REM-001-D3: delega en la selección centralizada del entorno.</summary>
    private static Core.Data.IValesProvider? Proveedor() => EntornoFactory.TryProveedorVales();

    private async void CargarCatalogos()
    {
        // PR #5: proveedor del ENTORNO (Real SQL / Demo sintético), no el repo directo.
        var repo = Proveedor();
        if (repo is null) return;
        try
        {
            var ct = CancellationToken.None;
            var almacenes = await repo.GetCatalogoAsync(SqlQueries.Almacenes, ct);
            var estados = await repo.GetCatalogoAsync(SqlQueries.Estados, ct);
            var centros = await repo.GetCatalogoAsync(SqlQueries.Centros, ct);
            var usuarios = await repo.GetCatalogoAsync(SqlQueries.Usuarios, ct);
            _conceptos = await repo.GetCatalogoAsync(SqlQueries.ConceptosSalida, ct);

            Dispatcher.Invoke(() =>
            {
                FillCombo(CbAlmacen, almacenes, "(todos)");
                FillCombo(CbEstado, estados, "(todos)");
                FillCombo(CbArea, centros, "(todas)");
                FillCombo(CbResponsable, usuarios, "(todos)");
            });
            AppLogger.Info($"Catálogos cargados: {_conceptos.Count} conceptos de salida");
        }
        catch (Exception ex)
        {
            AppLogger.Error("CargarCatálogos", ex);
        }
    }

    private static void FillCombo(ComboBox cb, List<CatalogoItem> items, string todos)
    {
        var sel = (cb.SelectedItem as ComboBoxItem)?.Content?.ToString();
        cb.Items.Clear();
        cb.Items.Add(new ComboBoxItem { Content = todos });
        foreach (var i in items)
            cb.Items.Add(new ComboBoxItem { Content = $"{i.Codigo} — {i.Descripcion}", Tag = i.Id });
        cb.SelectedIndex = 0;
        if (sel != null)
            foreach (ComboBoxItem it in cb.Items)
                if (it.Content?.ToString() == sel) { cb.SelectedItem = it; break; }
    }

    // ───────────── Consulta ─────────────

    private ValesFiltros LeerFiltros()
    {
        return new ValesFiltros
        {
            FechaIni = DpDesde.SelectedDate ?? new DateTime(2019, 6, 1),
            FechaFin = DpHasta.SelectedDate ?? DateTime.Today,
            RecursoCodigo = string.IsNullOrWhiteSpace(TxRecurso.Text) ? null : TxRecurso.Text.Trim(),
            AlmacenCodigo = ComboSel(CbAlmacen),
            IdEstado = ComboId(CbEstado),
            IdCentro = ComboId(CbArea),
            IdUsuario = ComboId(CbResponsable),
            IdConceptos = _conceptosSel.ToList(),
            Orden = _orden,
            OrdenDesc = _ordenDesc,
            Pagina = 1,
            PorPagina = PorPagina(),
        };
    }

    private static string? ComboSel(ComboBox cb) =>
        cb.SelectedItem is ComboBoxItem ci && ci.Tag != null ? null : null; // código no directo: usamos Tag id

    private static int? ComboId(ComboBox cb) =>
        cb.SelectedItem is ComboBoxItem { Tag: int id } ? id : null;

    private int PorPagina() =>
        int.TryParse((CbPorPagina.SelectedItem as ComboBoxItem)?.Content?.ToString(), out var n) ? n : 200;

    private async void Consultar(object sender, RoutedEventArgs e)
    {
        // PR #5: disponibilidad según el entorno (Demo siempre disponible).
        if (Proveedor() is null)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("No hay conexión activa. Configure la conexión primero.", "error");
            return;
        }
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _filtrosActuales = LeerFiltros();
        Vales.Clear();
        Overlay.Visibility = Visibility.Visible;
        BtnCancelar.Visibility = Visibility.Visible;
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            var repo = Proveedor()!;
            var totalesTask = repo.GetTotalesAsync(_filtrosActuales, ct);
            var paginaTask = repo.GetValesAsync(_filtrosActuales, ct);
            await Task.WhenAll(totalesTask, paginaTask);
            _totales = totalesTask.Result;
            var filas = paginaTask.Result;

            foreach (var v in filas) Vales.Add(v);
            MostrarIndicadores();
            MostrarPagina();
            AppLogger.Info($"Consulta vales: {_totales.Lineas} líneas, {_totales.Vales} vales en {sw.ElapsedMilliseconds} ms");
            ((MainWindow)Application.Current.MainWindow).Notificar($"Consulta completada: {_totales.Lineas:N0} líneas · {_totales.Vales:N0} vales");
        }
        catch (OperationCanceledException)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Consulta cancelada por el usuario", "aviso");
        }
        catch (Exception ex)
        {
            AppLogger.Error("Consulta vales", ex);
            ((MainWindow)Application.Current.MainWindow).Notificar(AppState.TraducirError(ex), "error");
        }
        finally
        {
            Overlay.Visibility = Visibility.Collapsed;
            BtnCancelar.Visibility = Visibility.Collapsed;
        }
    }

    private void MostrarIndicadores()
    {
        if (_totales is null) return;
        IndLineas.Text = _totales.Lineas.ToString("N0");
        IndVales.Text = _totales.Vales.ToString("N0");
        IndRecursos.Text = _totales.Recursos.ToString("N0");
        IndCantidad.Text = _totales.TotalCantidad.ToString("N2");
        IndCUP.Text = _totales.TotalCUP.ToString("N2");
        IndMLC.Text = _totales.TotalMLC.ToString("N2");
    }

    private void MostrarPagina()
    {
        if (_totales is null) return;
        var porPag = PorPagina();
        var totalPags = (int)Math.Max(1, Math.Ceiling(_totales.Lineas / (double)porPag));
        var pag = Math.Min(Math.Max(1, _filtrosActuales.Pagina), totalPags);
        LbPagina.Text = $"Página {pag} de {totalPags:N0}";
        LbInfoPagina.Text = $"{_totales.Lineas:N0} registros · consultado en {_totales.Duracion.TotalMilliseconds:0} ms";
    }

    private async void IrPagina(int pagina)
    {
        // REV-001/DEF-02: guard de CONSULTA PREVIA (regresión del PR: se eliminó la
        // comprobación de _totales; Grid_Sorting llamaba IrPagina(1) sin consulta y
        // disparaba una consulta no solicitada con rango por defecto).
        if (Proveedor() is null || _totales is null) return;
        _filtrosActuales.Pagina = pagina;
        _filtrosActuales.PorPagina = PorPagina();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        Overlay.Visibility = Visibility.Visible;
        try
        {
            var filas = await Proveedor()!.GetValesAsync(_filtrosActuales, ct);
            Vales.Clear();
            foreach (var v in filas) Vales.Add(v);
            MostrarPagina();
        }
        catch (Exception ex)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar(AppState.TraducirError(ex), "error");
        }
        finally { Overlay.Visibility = Visibility.Collapsed; }
    }

    private void PagPrimera(object s, RoutedEventArgs e) => IrPagina(1);
    private void PagAnterior(object s, RoutedEventArgs e) => IrPagina(Math.Max(1, _filtrosActuales.Pagina - 1));
    private void PagSiguiente(object s, RoutedEventArgs e)
    {
        if (_totales is null) return;
        var totalPags = (int)Math.Max(1, Math.Ceiling(_totales.Lineas / (double)PorPagina()));
        IrPagina(Math.Min(totalPags, _filtrosActuales.Pagina + 1));
    }
    private void PagUltima(object s, RoutedEventArgs e)
    {
        if (_totales is null) return;
        var totalPags = (int)Math.Max(1, Math.Ceiling(_totales.Lineas / (double)PorPagina()));
        IrPagina(totalPags);
    }

    private void PorPaginaCambio(object s, SelectionChangedEventArgs e)
    {
        if (_totales is null) return;
        _filtrosActuales.PorPagina = PorPagina();
        IrPagina(1);
    }

    private void Cancelar(object s, RoutedEventArgs e) => _cts?.Cancel();

    private void Grid_Sorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        var col = e.Column.SortMemberPath ?? "";
        _orden = col switch
        {
            nameof(ValeSalida.Fecha) => "fecha",
            nameof(ValeSalida.NumeroVale) => "numero",
            nameof(ValeSalida.CodRecurso) or nameof(ValeSalida.Recurso) => "recurso",
            nameof(ValeSalida.Cantidad) => "cantidad",
            nameof(ValeSalida.ImporteCUP) => "importecup",
            nameof(ValeSalida.CodAlmacen) or nameof(ValeSalida.Almacen) => "almacen",
            nameof(ValeSalida.CodConcepto) or nameof(ValeSalida.Concepto) => "concepto",
            nameof(ValeSalida.CodAreaDestino) or nameof(ValeSalida.AreaDestino) => "area",
            _ => "fecha",
        };
        _ordenDesc = e.Column.SortDirection != ListSortDirection.Descending;
        foreach (var c in Grid.Columns) c.SortDirection = null;
        e.Column.SortDirection = _ordenDesc ? ListSortDirection.Descending : ListSortDirection.Ascending;
        IrPagina(1);
    }

    private void Grid_Buscar(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // búsqueda simple en la página actual (Ctrl+F futuro)
    }

    // ───────────── Conceptos ─────────────

    private void AbrirConceptos(object s, RoutedEventArgs e)
    {
        var dlg = new ConceptosDialog(_conceptos, _conceptosSel)
        {
            Owner = Application.Current.MainWindow,
        };
        if (dlg.ShowDialog() == true)
        {
            _conceptosSel.Clear();
            foreach (var id in dlg.Seleccionados) _conceptosSel.Add(id);
            LbConceptos.Text = _conceptosSel.Count == 0
                ? "Todos los conceptos de salida"
                : $"{_conceptosSel.Count} conceptos seleccionados";
        }
    }

    // ───────────── Exportación (flujo completo, respeta filtros) ─────────────

    private void ExportarMenu(object s, RoutedEventArgs e)
    {
        if (_totales is null || _totales.Lineas == 0)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Ejecute primero una consulta con resultados.", "aviso");
            return;
        }
        var m = new ContextMenu();
        var xlsx = new MenuItem { Header = "Exportar a Excel (.xlsx)" };
        xlsx.Click += (_, _) => _ = ExportarAsync("xlsx");
        var csv = new MenuItem { Header = "Exportar a CSV (;)" };
        csv.Click += (_, _) => _ = ExportarAsync("csv");
        m.Items.Add(xlsx);
        m.Items.Add(csv);
        m.PlacementTarget = (Button)e.OriginalSource is Button ? (Button)e.OriginalSource : null;
        m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        m.IsOpen = true;
    }

    private async Task ExportarAsync(string formato)
    {
        if (Proveedor() is null) return;
        var ext = formato == "xlsx" ? "xlsx" : "csv";
        // PR #5 (spec §3.6): en modo Demo el nombre propuesto lleva sufijo _DEMO.
        var sufijo = AppState.Instance.Modo == ModoApp.Demo ? "_DEMO" : "";
        var dlg = new SaveFileDialog
        {
            FileName = $"vales_salida{sufijo}_{DateTime.Now:yyyyMMdd_HHmm}.{ext}",
            Filter = formato == "xlsx" ? "Excel|*.xlsx" : "CSV|*.csv",
        };
        if (dlg.ShowDialog() != true) return;

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        Overlay.Visibility = Visibility.Visible;
        OverlayTxt.Text = "Exportando (flujo por bloques)…";
        BtnCancelar.Visibility = Visibility.Visible;
        var filtros = LeerFiltros();
        filtros.Pagina = 1;
        var repo = EntornoFactory.ProveedorVales();

        try
        {
            long n;
            if (formato == "xlsx")
                n = await Exporters.ExportXlsxAsync(
                    (onRow, onProg, token) => repo.ReadValesStreamAsync(filtros, onRow, onProg, token),
                    dlg.FileName, "ValesSalida", ct);
            else
                n = await Exporters.ExportCsvAsync(
                    (onRow, onProg, token) => repo.ReadValesStreamAsync(filtros, onRow, onProg, token),
                    dlg.FileName, ct);

            AppLogger.Info($"Exportación {formato}: {n} filas -> {dlg.FileName}");
            ((MainWindow)Application.Current.MainWindow).Notificar($"Exportación completada: {n:N0} filas → {Path.GetFileName(dlg.FileName)}");
        }
        catch (OperationCanceledException)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Exportación cancelada", "aviso");
        }
        catch (Exception ex)
        {
            AppLogger.Error("Exportación", ex);
            ((MainWindow)Application.Current.MainWindow).Notificar("Error al exportar: " + ex.Message, "error");
        }
        finally
        {
            Overlay.Visibility = Visibility.Collapsed;
            OverlayTxt.Text = "Consultando…";
            BtnCancelar.Visibility = Visibility.Collapsed;
        }
    }
}
