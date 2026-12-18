using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using DataExtractor.Modules.PlanReal;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;
using DataExtractor.Platform.Infrastructure;

namespace DataExtractor.App.ViewModels;

/// <summary>
/// ViewModel del módulo Plan vs Real (MVVM; sin lógica en code-behind).
///
/// REM-002 Fase C:
/// - C1: el selector de Área se alimenta SOLO del clasificador CC→Área ("clasifcc");
///   los subgrupos nunca aparecen como áreas.
/// - C2: los DOCE meses del ejercicio están disponibles (cierre = período aparte, no mes).
/// - C3: resumen y tabla usan la MISMA consulta con los MISMOS filtros (área incluida).
/// - C4: paginación visible (página actual, total de páginas, total de registros, filas visibles).
/// - C5: la exportación recorre TODAS las filas que cumplen los filtros (no solo la página).
/// Async con CancellationToken en todo: la UI nunca se bloquea.
/// </summary>
public sealed class PlanRealViewModel : INotifyPropertyChanged
{
    private readonly PlanVsRealUseCase _useCase;
    private readonly StreamReportExporter _exporter;
    private readonly IRealDataSource _real;
    private CancellationTokenSource? _cts;
    private const string TodasAreas = "(Todas)";

    public PlanRealViewModel(PlanVsRealUseCase useCase, IRealDataSource real, StreamReportExporter exporter)
    {
        _useCase = useCase;
        _real = real;
        _exporter = exporter;
        ConsultarCommand = new AsyncRelayCommand(_ => ConsultarAsync(), _ => !Ocupado);
        PaginaAnteriorCommand = new RelayCommand(_ => _ = IrPagina(_paginaActual - 1), _ => !Ocupado && _paginaActual > 1);
        PaginaSiguienteCommand = new RelayCommand(_ => _ = IrPagina(_paginaActual + 1), _ => !Ocupado && HayMasPaginas);
        CancelarCommand = new RelayCommand(_ => _cts?.Cancel(), _ => Ocupado);
        ExportarCommand = new AsyncRelayCommand(_ => ExportarAsync(), _ => !Ocupado && _ultimaTabla is not null);
        _ = CargarMetadatosAsync();   // fire-and-forget intencional: reporta su propio estado
    }

    // ─────────── filtros ───────────
    private ObservableCollection<int> _años = new();
    public ObservableCollection<int> Años { get => _años; private set { _años = value; OnPropertyChanged(); } }

    private int _añoSel = 2026;
    public int AñoSel { get => _añoSel; set { _añoSel = value; OnPropertyChanged(); } }

    // C2: los DOCE meses del ejercicio (1..12). El cierre (13) es un período aparte del
    // núcleo, nunca un mes marcable aquí.
    private ObservableCollection<MesCheck> _meses = new(Enumerable.Range(1, 12).Select(m => new MesCheck { Mes = m, Marcado = m <= 6 }));
    public ObservableCollection<MesCheck> Meses { get => _meses; private set { _meses = value; OnPropertyChanged(); } }

    private string? _partidaSel;
    public string? PartidaSel { get => _partidaSel; set { _partidaSel = value; OnPropertyChanged(); } }

    // C1: SOLO áreas del clasificador CC→Área
    private ObservableCollection<string> _areas = new();
    public ObservableCollection<string> Areas { get => _areas; private set { _areas = value; OnPropertyChanged(); } }

    private string? _areaSel;
    public string? AreaSel { get => _areaSel; set { _areaSel = value; OnPropertyChanged(); } }

    // ─────────── resultados ───────────
    private PlanRealResumen? _resumen;
    public PlanRealResumen? Resumen { get => _resumen; private set { _resumen = value; OnPropertyChanged(); OnPropertyChanged(nameof(HayResultados)); } }

    private ObservableCollection<PlanRealRow> _filas = new();
    public ObservableCollection<PlanRealRow> Filas { get => _filas; private set { _filas = value; OnPropertyChanged(); } }

    private ObservableCollection<RealMes> _realMes = new();
    public ObservableCollection<RealMes> RealPorMes { get => _realMes; private set { _realMes = value; OnPropertyChanged(); } }

    private ObservableCollection<RealSubelemento> _realSub = new();
    public ObservableCollection<RealSubelemento> RealPorSubelemento { get => _realSub; private set { _realSub = value; OnPropertyChanged(); } }

    private string _estado = "Listo.";
    public string Estado { get => _estado; private set { _estado = value; OnPropertyChanged(); } }

    private bool _ocupado;
    public bool Ocupado { get => _ocupado; private set { _ocupado = value; OnPropertyChanged(); OnPropertyChanged(nameof(HayResultados)); } }

    public bool HayResultados => !Ocupado && Resumen is not null;

    private string _mensajePendientes = "";
    public string MensajePendientes { get => _mensajePendientes; private set { _mensajePendientes = value; OnPropertyChanged(); } }

    // C4: estado de paginación VISIBLE
    private int _paginaActual = 1;
    public int PaginaActual { get => _paginaActual; private set { _paginaActual = value; OnPropertyChanged(); } }
    private long _totalRegistros;
    public long TotalRegistros { get => _totalRegistros; private set { _totalRegistros = value; OnPropertyChanged(); } }
    private int _filasVisibles;
    public int FilasVisibles { get => _filasVisibles; private set { _filasVisibles = value; OnPropertyChanged(); } }
    private bool HayMasPaginas => _ultimaTabla is not null && _ultimaTabla.HayMas;
    private PagedResult<PlanRealRow>? _ultimaTabla;

    public ICommand ConsultarCommand { get; }
    public ICommand PaginaAnteriorCommand { get; }
    public ICommand PaginaSiguienteCommand { get; }
    public ICommand CancelarCommand { get; }
    public ICommand ExportarCommand { get; }

    // ─────────── operaciones ───────────
    private async Task CargarMetadatosAsync()
    {
        try
        {
            var rango = await _real.GetRangoFechasAsync(CancellationToken.None);
            int aMin = rango.minFecha?.Year ?? 2026, aMax = rango.maxFecha?.Year ?? 2026;
            Años = new ObservableCollection<int>(Enumerable.Range(aMin, aMax - aMin + 1));
            AñoSel = Años.Contains(2026) ? 2026 : aMax;

            // C1: SOLO el clasificador cuya dimensión destino es Área (id validado "clasifcc")
            var clasificadores = await _useCase.GetClasificadoresAsync(CancellationToken.None);
            var clasifArea = clasificadores.FirstOrDefault(c => c.DimensionDestino.Id == Dimension.Area.Id)
                             ?? clasificadores.FirstOrDefault(c => c.Id == "clasifcc");
            var areas = clasifArea is null
                ? Enumerable.Empty<string>()
                : clasifArea.Mapeo.Values.Distinct().OrderBy(v => v);
            Areas = new ObservableCollection<string> { TodasAreas };
            foreach (var a in areas) Areas.Add(a);
            AreaSel = TodasAreas;
            Estado = "Fuente Real disponible.";
        }
        catch (Exception ex)
        {
            Estado = $"Sin conexión a la fuente Real: {AppState.TraducirError(ex)}";
        }
    }

    private List<int> MesesSeleccionados() => Meses.Where(m => m.Marcado).Select(m => m.Mes).ToList();

    private async Task ConsultarAsync() => await ConsultarPaginaAsync(1);

    private async Task IrPagina(int pagina)
    {
        if (pagina < 1) return;
        await ConsultarPaginaAsync(pagina);
    }

    private async Task ConsultarPaginaAsync(int pagina)
    {
        _cts = new CancellationTokenSource();
        Ocupado = true;
        Estado = pagina == 1 ? "Consultando…" : $"Consultando página {pagina}…";
        try
        {
            var meses = MesesSeleccionados();
            if (meses.Count == 0) { Estado = "Seleccione al menos un mes."; return; }
            string? partida = string.IsNullOrEmpty(PartidaSel) ? null : PartidaSel;
            string? area = AreaSel is null or TodasAreas ? null : AreaSel;

            var ct = _cts.Token;
            // C3: resumen y tabla con los MISMOS filtros (misma población)
            var resumenTask = _useCase.GetResumenAsync(AñoSel, meses, partida, area, ct);
            var tablaTask = _useCase.GetTablaAsync(AñoSel, meses, partida, area, pagina, 500, ct);
            var porMesTask = _useCase.GetRealPorMesAsync(AñoSel, meses, partida, ct);
            var porSubTask = _useCase.GetRealPorSubelementoAsync(AñoSel, meses, partida, ct);
            await Task.WhenAll(resumenTask, tablaTask, porMesTask, porSubTask);

            Resumen = resumenTask.Result;
            _ultimaTabla = tablaTask.Result;
            Filas = new ObservableCollection<PlanRealRow>(tablaTask.Result.Items);
            RealPorMes = new ObservableCollection<RealMes>(porMesTask.Result);
            RealPorSubelemento = new ObservableCollection<RealSubelemento>(porSubTask.Result);

            // C4: estado de paginación VISIBLE
            PaginaActual = tablaTask.Result.Pagina;
            TotalRegistros = tablaTask.Result.TotalItems;
            FilasVisibles = tablaTask.Result.Items.Count;

            var r = resumenTask.Result;
            var partes = new List<string>();
            if (r.GruposSubgrupoPendiente > 0) partes.Add($"{r.GruposSubgrupoPendiente} grupos con subgrupo pendiente");
            if (r.GruposAreaPendiente > 0) partes.Add($"{r.GruposAreaPendiente} con área pendiente/sin CC");
            if (r.FilasMonedaNoComparable > 0)
            {
                var desglose = string.Join(", ", r.ImportePorMonedaNoComparable.Select(kv => $"{kv.Value:N2} {kv.Key}"));
                partes.Add($"{r.FilasMonedaNoComparable} filas en moneda no comparable con el plan (visibles, sin sumar: {desglose})");
            }
            MensajePendientes = partes.Count == 0 ? "" : $"Información: {string.Join(" · ", partes)} (visibles, no ocultos).";
            Estado = $"Consulta completada: {FilasVisibles} filas visibles de {TotalRegistros:N0} (página {PaginaActual} de {tablaTask.Result.TotalPaginas:N0}).";
        }
        catch (OperationCanceledException)
        {
            Estado = "Consulta cancelada por el usuario.";
        }
        catch (Exception ex)
        {
            Estado = $"Error: {AppState.TraducirError(ex)}";
        }
        finally
        {
            Ocupado = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    // C5: exportar TODAS las filas que cumplen los filtros (no solo la página visible)
    private async Task ExportarAsync()
    {
        // PR #5 (spec §3.6): en Demo, nombre con sufijo _DEMO obligatorio.
        var esDemo = AppState.Instance.Modo == Services.ModoApp.Demo;
        var sufijo = esDemo ? "_DEMO" : "";
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Libro de Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv",
            FileName = $"PlanReal{sufijo}_{AñoSel}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
        };
        if (dlg.ShowDialog() != true) return;
        Ocupado = true;
        Estado = "Exportando todas las filas de la consulta…";
        _cts = new CancellationTokenSource();
        try
        {
            var ct = _cts.Token;
            var meses = MesesSeleccionados();
            string? partida = string.IsNullOrEmpty(PartidaSel) ? null : PartidaSel;
            string? area = AreaSel is null or TodasAreas ? null : AreaSel;
            // C5: TODA la población del filtro (el caso de uso expone el flujo completo)
            var filasExport = await _useCase.GetFilasExportacionAsync(AñoSel, meses, partida, area, ct);

            var cab = new[] { "Área", "Partida", "Subgrupo", "Mes", "Moneda", "Comparabilidad", "Plan", "Real", "Desviación", "% Desv.", "Estado clasificación", "Filas Real" };
            // PR #5 (spec §3.6): el export del Demo lleva UNA primera fila de metadatos
            // que identifica inequívocamente el origen sintético, ANTES de los datos y
            // en el MISMO archivo (una sola llamada al exportador en flujo).
            if (esDemo)
            {
                cab = new[] { "ORIGEN" }.Concat(cab).ToArray();
            }
            // REM-003 C/E: celdas TIPADAS con Moneda y Estado de comparación visibles;
            // la desviación AUSENTE (fila no comparable) se exporta como texto «—»,
            // nunca como cero. Escritura en flujo: sin materializar la población.
            IEnumerable<PlanRealRow> filas = filasExport;
            if (esDemo)
            {
                // Fila de metadatos con la MISMA forma (12 columnas): texto de origen
                // en la primera columna, resto neutro comparable. Moneda CUP con ceros.
                var meta = new PlanRealRow
                {
                    Area = "Entorno: DEMO — datos sintéticos no productivos",
                    Partida = "—", Subgrupo = "—",
                    Periodo = new Periodo(AñoSel, 1),
                    Moneda = Moneda.CUP,
                    EsComparable = false,
                    Plan = Money.Zero(Moneda.CUP),
                    Real = Money.Zero(Moneda.CUP),
                    Desviacion = null, DesviacionPct = null,
                    FilasReal = 0,
                    EstadoClasificacion = ClassificationStatus.None,
                    HayPlan = false,
                    HayReal = false,
                    Evidencia = null,
                };
                filas = new[] { meta }.Concat(filasExport);
            }
            long n = await _exporter.ExportAsync(dlg.FileName, cab, filas, f => new CeldaExport[]
            {
                f.Area, f.Partida, f.Subgrupo,
                f.Periodo.Mes,
                f.Moneda.ToString(),
                f.EstadoComparacion,
                f.Plan.Valor,
                f.Real.Valor,
                f.Desviacion is { } d ? d.Valor : "—",
                f.DesviacionPct is { } pct ? pct : "—",
                f.EstadoTexto,
                f.FilasReal,
            }, ct);
            Estado = $"Exportación completada: {n:N0} filas en {Path.GetFileName(dlg.FileName)}.";
        }
        catch (OperationCanceledException)
        {
            Estado = "Exportación cancelada por el usuario.";
        }
        catch (Exception ex)
        {
            Estado = $"Error exportando: {AppState.TraducirError(ex)}";
        }
        finally { Ocupado = false; CommandManager.InvalidateRequerySuggested(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new(name));
}

/// <summary>Mes marcable para el filtro (C2: 1..12; el cierre no es un mes).</summary>
public sealed class MesCheck : INotifyPropertyChanged
{
    private static readonly string[] Nombres = { "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre" };
    public int Mes { get; init; }
    private bool _marcado;
    public bool Marcado { get => _marcado; set { _marcado = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Marcado))); } }
    public string Nombre => Mes is >= 1 and <= 12 ? Nombres[Mes - 1] : $"Mes {Mes}";
    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>Comando async con guard de reentrada.</summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<object?, Task> _exec;
    private readonly Func<object?, bool> _can;
    public AsyncRelayCommand(Func<object?, Task> exec, Func<object?, bool> can) { _exec = exec; _can = can; }
    public bool CanExecute(object? p) => _can(p);
    public void Execute(object? p) => _ = _exec(p);
    public event EventHandler? CanExecuteChanged { add => CommandManager.RequerySuggested += value; remove => CommandManager.RequerySuggested -= value; }
}

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _exec;
    private readonly Func<object?, bool> _can;
    public RelayCommand(Action<object?> exec, Func<object?, bool> can) { _exec = exec; _can = can; }
    public bool CanExecute(object? p) => _can(p);
    public void Execute(object? p) => _exec(p);
    public event EventHandler? CanExecuteChanged { add => CommandManager.RequerySuggested += value; remove => CommandManager.RequerySuggested -= value; }
}
