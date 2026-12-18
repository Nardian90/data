using System.Threading;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;

namespace DataExtractor.Modules.Demo;

/// <summary>
/// Fuente de REAL contable SINTÉTICA (contrato <see cref="IRealDataSource"/>).
/// In-memory, determinista (semilla 42), SIN SQL. Los agregados se calculan a
/// partir del dataset generado (misma granularidad de clave que SqlRealDataSource;
/// REM-003 intacta: cada fila lleva su moneda REAL, nunca mezclada).
/// </summary>
public sealed class DemoRealDataSource : IRealDataSource
{
    private readonly List<RealRow> _filas;
    private readonly List<RealSubelemento> _porSub;

    public string SourceId => "demo.real";
    public string DisplayName => "Real contable sintético (DEMO)";
    public bool IsAvailable => true;

    public DemoRealDataSource(int año = DemoData.AñoBase)
    {
        _filas = DemoData.GenerarReal(año);
        // Agregado por (CodSubelemento incl. null, Moneda) — DEF-01: null/''/código distinguibles.
        _porSub = _filas
            .GroupBy(f => (f.CodSubelemento, f.Moneda))
            .Select(g => new RealSubelemento
            {
                CodSubelemento = g.Key.CodSubelemento,
                EsNullEnOrigen = false,
                DescSubelemento = g.First().DescSubelemento,
                Moneda = g.Key.Moneda,
                Importe = Money.SinRedondear(g.Sum(x => x.Importe.Valor), g.Key.Moneda),
                StdDev = null,
                FilasOrigen = g.Sum(x => x.FilasOrigen),
            })
            .OrderBy(r => r.CodSubelemento ?? "~~~").ToList();
    }

    public Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters filtros, CancellationToken ct)
    {
        var q = Filtrar(filtros);
        long total = q.Count;
        var ordenadas = Ordenar(q, filtros);
        var pagina = ordenadas.Skip((Math.Max(1, filtros.Pagina) - 1) * filtros.PorPagina).Take(filtros.PorPagina).ToList();
        return Task.FromResult(new PagedResult<RealRow>
        {
            Items = pagina,
            TotalItems = total,
            Pagina = Math.Max(1, filtros.Pagina),
            PorPagina = filtros.PorPagina,
        });
    }

    public Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
    {
        IEnumerable<RealRow> q = _filas.Where(f => f.Periodo.Año == año && meses.Contains(f.Periodo.Mes));
        if (partida is not null) q = q.Where(f => f.Partida == partida);
        var res = q
            .GroupBy(f => (f.Periodo, f.Moneda))
            .Select(g => new RealMes
            {
                Periodo = g.Key.Periodo,
                Moneda = g.Key.Moneda,
                Importe = Money.SinRedondear(g.Sum(x => x.Importe.Valor), g.Key.Moneda),
                FilasOrigen = g.Sum(x => x.FilasOrigen),
            })
            .OrderBy(r => r.Periodo.Mes).ToList();
        return Task.FromResult<IReadOnlyList<RealMes>>(res);
    }

    public Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
    {
        IEnumerable<RealRow> q = _filas.Where(f => f.Periodo.Año == año && meses.Contains(f.Periodo.Mes));
        if (partida is not null) q = q.Where(f => f.Partida == partida);
        var res = q
            .GroupBy(f => (f.CodSubelemento, f.Moneda))
            .Select(g => new RealSubelemento
            {
                CodSubelemento = g.Key.CodSubelemento,
                EsNullEnOrigen = false,
                DescSubelemento = g.First().DescSubelemento,
                Moneda = g.Key.Moneda,
                Importe = Money.SinRedondear(g.Sum(x => x.Importe.Valor), g.Key.Moneda),
                StdDev = null,
                FilasOrigen = g.Sum(x => x.FilasOrigen),
            })
            .OrderBy(r => r.CodSubelemento ?? "~~~").ToList();
        return Task.FromResult<IReadOnlyList<RealSubelemento>>(res);
    }

    public Task<(DateTime? minFecha, DateTime? maxFecha)> GetRangoFechasAsync(CancellationToken ct)
    {
        var año = _filas.Min(f => f.Periodo.Año);
        return Task.FromResult<(DateTime?, DateTime?)>((new DateTime(año, 1, 1), new DateTime(año, 12, 31)));
    }

    // ─────────── helpers de consulta (misma semántica de filtros del núcleo) ───────────

    private List<RealRow> Filtrar(RealQueryFilters f)
    {
        IEnumerable<RealRow> q = _filas;
        if (f.Año is { } a) q = q.Where(r => r.Periodo.Año == a);
        var meses = f.Meses.ToList();
        if (meses.Count > 0) q = q.Where(r => meses.Contains(r.Periodo.Mes));
        if (f.Partida is not null) q = q.Where(r => r.Partida == f.Partida);
        if (f.CentroCosto is not null) q = q.Where(r => r.CentroCosto == f.CentroCosto);
        if (f.CodSubelemento is not null) q = q.Where(r => r.CodSubelemento == f.CodSubelemento);
        // Filtro por área: el clasificador CC→Área se aplica tras el cruce en el motor;
        // aquí pre-filtramos con el mismo clasificador del dataset.
        if (f.Area is not null)
        {
            // REM-001/C4: área desconocida ⇒ sin resultados (como el SQL real), no un
            // recaer silencioso en 03-Comercial.
            var cc = DemoData.Areas.Contains(f.Area) ? DemoData.CcDe(f.Area) : null;
            q = cc is null ? Enumerable.Empty<RealRow>() : q.Where(r => r.CentroCosto == cc);
        }
        return q.ToList();
    }

    private static IEnumerable<RealRow> Ordenar(List<RealRow> q, RealQueryFilters f) => f.Orden switch
    {
        "importe" => f.OrdenDesc ? q.OrderByDescending(r => r.Importe.Valor) : q.OrderBy(r => r.Importe.Valor),
        "cuenta" => f.OrdenDesc ? q.OrderByDescending(r => r.Cuenta) : q.OrderBy(r => r.Cuenta),
        _ => f.OrdenDesc ? q.OrderByDescending(r => r.Periodo.Mes) : q.OrderBy(r => r.Periodo.Mes),
    };
}

/// <summary>
/// Fuente de PLAN sintética (contrato <see cref="IPlanDataSource"/>): el mismo
/// dataset del año base; sin libro 02-GE.xlsm.
/// </summary>
public sealed class DemoPlanDataSource : IPlanDataSource
{
    private readonly Dictionary<int, List<PlanRow>> _porAño = new();

    public string SourceId => "demo.plan";
    public string DisplayName => "Plan mensual sintético (DEMO)";
    public bool IsAvailable => true;

    public Task<IReadOnlyList<PlanRow>> GetPlanAsync(int año, CancellationToken ct)
    {
        if (!_porAño.TryGetValue(año, out var filas))
        {
            filas = DemoData.GenerarPlan(año);
            _porAño[año] = filas;
        }
        return Task.FromResult<IReadOnlyList<PlanRow>>(filas);
    }

    public Task<IReadOnlyList<int>> GetAñosConPlanAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<int>>(new[] { DemoData.AñoBase, DemoData.AñoBase - 1 });
}

/// <summary>
/// Clasificador sintético CC→Área (contrato <see cref="IClassifierProvider"/>):
/// 3 centros, 3 áreas — mismas reglas del clasificador real (REM-002 C1).
/// </summary>
public sealed class DemoClassifierProvider : IClassifierProvider
{
    private readonly List<Classifier> _clasificadores = new()
    {
        DemoData.ClasificadorAreas(),
        DemoData.ClasificadorSubgrupos(),   // REM-001/A1: el cruce Plan↔Real lo NECESITA
    };

    public Task<IReadOnlyList<Classifier>> GetClassifiersAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Classifier>>(_clasificadores);

    public Classifier? Find(string id) => _clasificadores.FirstOrDefault(c => c.Id == id);
}
