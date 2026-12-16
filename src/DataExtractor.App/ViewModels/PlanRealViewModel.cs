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
/// Todas las consultas son async con CancellationToken: la UI nunca se bloquea
/// (criterio de cierre 11). Los comandos se deshabilitan mientras corre una consulta.
/// </summary>
public sealed class PlanRealViewModel : INotifyPropertyChanged
{
    private readonly PlanVsRealUseCase _useCase;
    private readonly StreamReportExporter _exporter;
    private readonly IRealDataSource _real;
    private CancellationTokenSource? _cts;

    public PlanRealViewModel(PlanVsRealUseCase useCase, IRealDataSource real, StreamReportExporter exporter)
    {
        _useCase = useCase;
        _real = real;
        _exporter = exporter;
        ConsultarCommand = new AsyncRelayCommand(_ => ConsultarAsync(), _ => !Ocupado);
        CancelarCommand = new RelayCommand(_ => _cts?.Cancel(), _ => Ocupado);
        ExportarCommand = new AsyncRelayCommand(_ => ExportarAsync(), _ => !Ocupado && _filas.Count > 0);
        _ = CargarMetadatosAsync();
    }

    // ─────────── filtros ───────────
    private ObservableCollection<int> _años = new();
    public ObservableCollection<int> Años { get => _años; private set { _años = value; OnPropertyChanged(); } }

    private int _añoSel = 2026;
    public int AñoSel { get => _añoSel; set { _añoSel = value; OnPropertyChanged(); } }

    private ObservableCollection<MesCheck> _meses = new(Enumerable.Range(1, 6).Select(m => new MesCheck { Mes = m, Marcado = true }));
    public ObservableCollection<MesCheck> Meses { get => _meses; private set { _meses = value; OnPropertyChanged(); } }

    private string? _partidaSel;
    public string? PartidaSel { get => _partidaSel; set { _partidaSel = value; OnPropertyChanged(); } }

    private string? _areaSel;
    public string? AreaSel { get => _areaSel; set { _areaSel = value; OnPropertyChanged(); } }

    private ObservableCollection<string> _areas = new();
    public ObservableCollection<string> Areas { get => _areas; private set { _areas = value; OnPropertyChanged(); } }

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

    public ICommand ConsultarCommand { get; }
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
            var mesesReal = await _useCase.GetRealPorMesAsync(AñoSel, MesesSeleccionados(), null, CancellationToken.None);
            RealPorMes = new ObservableCollection<RealMes>(mesesReal);
            var clasifs = await _useCase.GetClasificadoresAsync(CancellationToken.None);
            Areas = new ObservableCollection<string> { "(Todas)" };
            foreach (var a in clasifs.SelectMany(c => c.Mapeo.Values).Distinct().OrderBy(v => v))
                Areas.Add(a);
            AreaSel = "(Todas)";
            Estado = "Fuente Real disponible.";
        }
        catch (Exception ex)
        {
            Estado = $"Sin conexión a la fuente Real: {AppState.TraducirError(ex)}";
        }
    }

    private List<int> MesesSeleccionados() => Meses.Where(m => m.Marcado).Select(m => m.Mes).ToList();

    private async Task ConsultarAsync()
    {
        _cts = new CancellationTokenSource();
        Ocupado = true;
        Estado = "Consultando…";
        try
        {
            var meses = MesesSeleccionados();
            if (meses.Count == 0) { Estado = "Seleccione al menos un mes."; return; }
            string? partida = string.IsNullOrEmpty(PartidaSel) ? null : PartidaSel;
            string? area = AreaSel is null or "(Todas)" ? null : AreaSel;

            var resumenTask = _useCase.GetResumenAsync(AñoSel, meses, partida, _cts.Token);
            var tablaTask = _useCase.GetTablaAsync(AñoSel, meses, partida, area, pagina: 1, porPagina: 500, _cts.Token);
            var porMesTask = _useCase.GetRealPorMesAsync(AñoSel, meses, partida, _cts.Token);
            var porSubTask = _useCase.GetRealPorSubelementoAsync(AñoSel, meses, partida, _cts.Token);
            await Task.WhenAll(resumenTask, tablaTask, porMesTask, porSubTask);

            Resumen = resumenTask.Result;
            Filas = new ObservableCollection<PlanRealRow>(tablaTask.Result.Items);
            RealPorMes = new ObservableCollection<RealMes>(porMesTask.Result);
            RealPorSubelemento = new ObservableCollection<RealSubelemento>(porSubTask.Result);

            var r = resumenTask.Result;
            MensajePendientes = (r.GruposSubgrupoPendiente, r.GruposAreaPendiente) switch
            {
                (0, 0) => "",
                (var s, 0) => $"ℹ {s} grupos con subgrupo pendiente de clasificación (visibles, no ocultos).",
                (0, var a) => $"ℹ {a} grupos con área pendiente o sin centro de costo (visibles).",
                (var s, var a) => $"ℹ {s} grupos con subgrupo pendiente y {a} con área pendiente/sin CC (visibles).",
            };
            Estado = $"Consulta completada: {Filas.Count} filas (de {tablaTask.Result.TotalItems:N0}).";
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

    private async Task ExportarAsync()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Libro de Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv",
            FileName = $"PlanReal_{AñoSel}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
        };
        if (dlg.ShowDialog() != true) return;
        Ocupado = true;
        Estado = "Exportando…";
        try
        {
            var cab = new[] { "Área", "Partida", "Subgrupo", "Mes", "Plan", "Real", "Desviación", "% Desv.", "Estado clasificación", "Filas Real" };
            long n = await _exporter.ExportAsync(dlg.FileName, cab, Filas, f => new[]
            {
                f.Area, f.Partida, f.Subgrupo, f.Periodo.Mes.ToString(),
                f.Plan.Valor.ToString("0.00"), f.Real.Valor.ToString("0.00"),
                f.Desviacion.Valor.ToString("0.00"),
                f.DesviacionPct?.ToString("0.00") ?? "",
                f.EstadoTexto, f.FilasReal.ToString()
            }, CancellationToken.None);
            Estado = $"Exportadas {n} filas a {Path.GetFileName(dlg.FileName)}.";
        }
        catch (Exception ex)
        {
            Estado = $"Error exportando: {ex.Message}";
        }
        finally { Ocupado = false; CommandManager.InvalidateRequerySuggested(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new(name));
}

/// <summary>Mes marcable para el filtro.</summary>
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
