using DataExtractor.Platform.Domain;

namespace DataExtractor.Platform.Application;

/// <summary>
/// Casos de uso y contratos del núcleo de la plataforma.
/// Los puertos (interfaces) los implementará Infrastructure; los módulos solo ven esto.
/// </summary>

// ═══════════════════ Contratos: registro de módulos ═══════════════════

/// <summary>Registro funcional de módulos (estático por DI, sin plugins dinámicos: docs/implementacion/MODULAR_CORE_DESIGN_001.md §4.3).</summary>
public interface IModuleRegistry
{
    void Register(ModuleDefinition definition, Func<ModuleAvailability> availability);
    IReadOnlyList<ModuleDefinition> Modules { get; }
    ModuleAvailability AvailabilityOf(string moduleId);
}

/// <summary>Registro por defecto: lista en memoria con verificación perezosa de disponibilidad.</summary>
public sealed class ModuleRegistry : IModuleRegistry
{
    private sealed class Entry(ModuleDefinition def, Func<ModuleAvailability> avail)
    {
        public ModuleDefinition Def { get; } = def;
        public Func<ModuleAvailability> Avail { get; } = avail;
    }
    private readonly List<Entry> _entries = new();

    public void Register(ModuleDefinition definition, Func<ModuleAvailability> availability) =>
        _entries.Add(new Entry(definition, availability));

    public IReadOnlyList<ModuleDefinition> Modules => _entries.Select(e => e.Def).ToList();
    public ModuleAvailability AvailabilityOf(string moduleId) =>
        _entries.FirstOrDefault(e => e.Def.Id == moduleId)?.Avail() ?? ModuleAvailability.Unavailable;
}

// ═══════════════════ Contratos: fuentes de datos ═══════════════════

/// <summary>Proveedor de una fuente de datos del núcleo (Real contable, Plan, catálogos…).</summary>
public interface IDataSourceProvider
{
    string SourceId { get; }
    string DisplayName { get; }
    bool IsAvailable { get; }
}

/// <summary>Filtros de la consulta de Real (misma granularidad validada de la misión 002-005).</summary>
public sealed class RealQueryFilters
{
    public int? Año { get; set; }
    /// <summary>Meses 1..12; el 13 (cierre) NUNCA se mezcla: se consulta aparte (ExcluirCierre=true por defecto).</summary>
    public IReadOnlyCollection<int> Meses { get; set; } = Array.Empty<int>();
    public bool ExcluirCierre { get; set; } = true;
    public string? Partida { get; set; }
    public string? Area { get; set; }
    public string? CentroCosto { get; set; }
    public string? CodSubelemento { get; set; }
    public string? Subgrupo { get; set; }              // aplicado tras clasificar en memoria
    public int Pagina { get; set; } = 1;
    public int PorPagina { get; set; } = 500;
    public string Orden { get; set; } = "importe";      // whitelist en la implementación
    public bool OrdenDesc { get; set; }

    public IEnumerable<string> Describe() =>
        new[]
        {
            Año is { } a ? $"año={a}" : "año=(todos)",
            Meses.Count > 0 ? $"meses={string.Join(",", Meses.OrderBy(m => m))}" + (ExcluirCierre ? " (sin cierre)" : " (incl. cierre)") : "meses=(todos)",
            Partida is null ? "partida=(todas)" : $"partida={Partida}",
            Area is null ? "área=(todas)" : $"área={Area}",
            CentroCosto is null ? "cc=(todos)" : $"cc={CentroCosto}",
            CodSubelemento is null ? "subelem=(todos)" : $"subelem={CodSubelemento}",
        };
}

/// <summary>Fila de Real agregada por la clave de negocio validada (Cuenta, CC, Partida, CodSub, Moneda, Mes, Año).</summary>
public sealed class RealRow
{
    public required string Cuenta { get; init; }
    public required string CentroCosto { get; init; }     // "" si NULL en la vista
    public string? DescCentroCosto { get; init; }
    public required string Partida { get; init; }
    public required string CodSubelemento { get; init; }
    public string? DescSubelemento { get; init; }
    public required Moneda Moneda { get; init; }
    public required Periodo Periodo { get; init; }
    public required Money Importe { get; init; }         // SUM(Importe) del grupo; signo contable tal cual la vista
    public required long FilasOrigen { get; init; }
}

/// <summary>Fuente de Real contable (puerto; implementación: SQL Server sobre dbo.AsaldoCtacentro).</summary>
public interface IRealDataSource : IDataSourceProvider
{
    /// <summary>Devuelve la página pedida y el total de grupos que cumplen el filtro.</summary>
    Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters filtros, CancellationToken ct);

    /// <summary>Agregado POR MES de una combinación (para el caso dorado GD-1 y la tabla mensual del módulo).</summary>
    Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct);

    /// <summary>Agregado POR SUBELEMENTO (GD-2): NO filtra subelementos sin clasificar; el llamador decide presentación.</summary>
    Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct);

    /// <summary>Metadato del último refresco demostrable de la fuente (fecha de datos, no de la consulta).</summary>
    Task<(DateTime? minFecha, DateTime? maxFecha)> GetRangoFechasAsync(CancellationToken ct);
}

/// <summary>Real agregado por mes.</summary>
public sealed class RealMes
{
    public required Periodo Periodo { get; init; }
    public required Money Importe { get; init; }
    public required long FilasOrigen { get; init; }
}

/// <summary>Real agregado por subelemento (con stddev para GD-2, calculado en SQL con la misma definición del pivote).</summary>
public sealed class RealSubelemento
{
    public required string CodSubelemento { get; init; }
    public string? DescSubelemento { get; init; }
    public required Money Importe { get; init; }
    /// <summary>Desviación estándar de los importes del grupo (misma definición STDDEV_SPL/STDDEV del pivote); null si el motor no la provee.</summary>
    public double? StdDev { get; init; }
    public required long FilasOrigen { get; init; }
}

/// <summary>Fuente de Plan (puerto; implementación: hoja BDPlan del libro 02-GE.xlsm vía OpenXML).</summary>
public interface IPlanDataSource : IDataSourceProvider
{
    Task<IReadOnlyList<PlanRow>> GetPlanAsync(int año, CancellationToken ct);
    /// <summary>Devuelve los años con plan disponible (BDPlan: solo 2026 verificado).</summary>
    Task<IReadOnlyList<int>> GetAñosConPlanAsync(CancellationToken ct);
}

public sealed class PlanRow
{
    public required string Area { get; init; }            // "01-Estructura"…
    public required Periodo Periodo { get; init; }        // Año + Mes
    public required string Partida { get; init; }         // "10", "80"…
    public required string Subgrupo { get; init; }        // "Materias Primas"…
    public required Money Importe { get; init; }
    public required string Key { get; init; }              // Areas & Partida & Subgrupo (verificado 2.664/2.664)
}

/// <summary>Proveedor de clasificadores (puerto; implementación: hojas del libro + opcionalmente SQL).</summary>
public interface IClassifierProvider
{
    Task<IReadOnlyList<Classifier>> GetClassifiersAsync(CancellationToken ct);
    Classifier? Find(string id);
}

// ═══════════════════ Contratos: exportación y trazabilidad ═══════════════════

/// <summary>Exportador de resultados en flujo (puerto; implementación OpenXML/CSV en Infrastructure, patrón Exporters de Core).</summary>
public interface IReportExporter
{
    Task<long> ExportAsync<T>(string ruta, IReadOnlyList<string> cabeceras,
                              IEnumerable<T> filas, Func<T, string[]> filaATexto, CancellationToken ct);
}

/// <summary>Registro de ejecuciones de consultas (trazabilidad; implementación local en memoria + log).</summary>
public interface IQueryTrace
{
    void Registrar(QueryExecution ejecucion);
    IReadOnlyList<QueryExecution> Ultimos(int n);
}

public sealed class QueryTrace : IQueryTrace
{
    private readonly object _lock = new();
    private readonly List<QueryExecution> _items = new();
    public void Registrar(QueryExecution ejecucion)
    {
        lock (_lock) { _items.Add(ejecucion); if (_items.Count > 200) _items.RemoveAt(0); }
    }
    public IReadOnlyList<QueryExecution> Ultimos(int n) { lock (_lock) { return _items.TakeLast(n).ToList(); } }
}
